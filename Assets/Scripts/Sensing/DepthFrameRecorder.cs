// Lab tool for TC-R01-01 and for the Replay source (DEC-016).
// Records short bursts of Magic Leap 2 depth frames (short range, stream 1) to the headset's
// app storage, so they can be pulled to data/recordings/ with adb.
//
// Controls (Magic Leap 2 controller):
//   Bumper  -> next scene label (flat, hole, small_hole, hand_local_only, close, standing)
//   Trigger -> record one burst of FramesPerBurst frames with the current label
//
// Output per burst: <persistentDataPath>/recordings/<yyyy-MM-dd_HHmmss>_<label>/
//   frame_000.depth.f32  width*height float32, radial distance in metres (Depth32), row-major, not flipped
//   frame_000.conf.f32   width*height float32 confidence (if the sensor delivered it)
//   frames.csv           index, capture time (ns), sensor pose (position xyz, rotation xyzw)
//   meta.json            size, stream, intrinsics, label, format version
//
// Known limits (lab tool, not product code):
//   - The pose comes from GetSensorPose(), which uses the next predicted display time, not the
//     frame's capture time. Keep the head still during a burst.  // verify in the docs
//   - Allocates per frame (ToArray, File IO). That is fine here; never copy this into the Live source.
//   - Never stops the sensor when the controller is lost (Sensing rule).
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MagicLeap.OpenXR.Features.PixelSensors;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;

namespace Buckwheat.Sensing
{
    public sealed class DepthFrameRecorder : MonoBehaviour
    {
        private const string DepthCameraPermission = "com.magicleap.permission.DEPTH_CAMERA";
        private const int FormatVersion = 1;

        [Tooltip("0 = long range (~1-5 m, ~5 fps), 1 = short range (closer, faster). verify in the docs")]
        [SerializeField] private uint streamIndex = 1;
        [SerializeField] private int framesPerBurst = 30;
        [SerializeField] private string[] sceneLabels = { "flat", "hole", "small_hole", "hand_local_only", "close", "standing" };

        private MagicLeapPixelSensorFeature feature;
        private PixelSensorId sensorId;
        private bool sensorStarted;
        private long lastCaptureTime;

        private int labelIndex;
        private bool recording;
        private int framesRecorded;
        private string burstFolder;
        private StringBuilder framesCsv;
        private bool metaWritten;

        private bool triggerWasDown;
        private bool bumperWasDown;

        private TextMesh statusText;
        private string sensorState = "starting";
        private string lastFrameInfo = "";

        private IEnumerator Start()
        {
            CreateStatusText();

            if (!Application.isEditor && !UnityEngine.Android.Permission.HasUserAuthorizedPermission(DepthCameraPermission))
            {
                sensorState = "asking for depth permission";
                UnityEngine.Android.Permission.RequestUserPermission(DepthCameraPermission);
                float waitUntil = Time.time + 30f;
                while (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(DepthCameraPermission) && Time.time < waitUntil)
                {
                    yield return null;
                }
                if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(DepthCameraPermission))
                {
                    sensorState = "ERROR: depth permission denied";
                    yield break;
                }
            }

            feature = OpenXRSettings.Instance.GetFeature<MagicLeapPixelSensorFeature>();
            if (feature == null || !feature.enabled)
            {
                sensorState = "ERROR: Pixel Sensor feature is off (Project Settings > XR > OpenXR > Android)";
                yield break;
            }

            bool found = false;
            foreach (PixelSensorId id in feature.GetSupportedSensors())
            {
                if (id.SensorName.Contains("Depth"))
                {
                    sensorId = id;
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                sensorState = "ERROR: no depth sensor found";
                yield break;
            }

            if (!feature.CreatePixelSensor(sensorId))
            {
                sensorState = "ERROR: could not create " + sensorId.SensorName;
                yield break;
            }

            sensorState = "configuring stream " + streamIndex;
            PixelSensorAsyncOperationResult configure = feature.ConfigureSensorWithDefaultCapabilities(sensorId, streamIndex);
            yield return configure;
            if (!configure.DidOperationSucceed)
            {
                sensorState = "ERROR: configure failed for stream " + streamIndex;
                yield break;
            }

            var metaDataTypes = new Dictionary<uint, PixelSensorMetaDataType[]>
            {
                { streamIndex, new[] { PixelSensorMetaDataType.DepthConfidenceBuffer, PixelSensorMetaDataType.PinholeCameraModel } }
            };
            sensorState = "starting stream " + streamIndex;
            PixelSensorAsyncOperationResult start = feature.StartSensor(sensorId, new[] { streamIndex }, metaDataTypes);
            yield return start;
            if (!start.DidOperationSucceed)
            {
                sensorState = "ERROR: start failed for stream " + streamIndex;
                yield break;
            }

            sensorStarted = true;
            sensorState = "running";
        }

        private void Update()
        {
            HandleController();

            if (sensorStarted
                && feature.GetSensorData(sensorId, streamIndex, out PixelSensorFrame frame, out PixelSensorMetaData[] metaData, Allocator.Temp, 0, false)
                && frame.IsValid
                && frame.CaptureTime != lastCaptureTime)
            {
                lastCaptureTime = frame.CaptureTime;
                HandleFrame(frame, metaData);
            }

            UpdateStatusText();
        }

        private void HandleController()
        {
            InputDevice controller = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (!controller.isValid)
            {
                return;
            }

            controller.TryGetFeatureValue(CommonUsages.triggerButton, out bool triggerDown);
            controller.TryGetFeatureValue(CommonUsages.gripButton, out bool bumperDown);

            if (triggerDown && !triggerWasDown && sensorStarted && !recording)
            {
                BeginBurst();
            }
            if (bumperDown && !bumperWasDown && !recording)
            {
                labelIndex = (labelIndex + 1) % sceneLabels.Length;
            }

            triggerWasDown = triggerDown;
            bumperWasDown = bumperDown;
        }

        private void BeginBurst()
        {
            string stamp = System.DateTime.Now.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
            burstFolder = Path.Combine(Application.persistentDataPath, "recordings", stamp + "_" + sceneLabels[labelIndex]);
            Directory.CreateDirectory(burstFolder);
            framesCsv = new StringBuilder("index,capture_time_ns,pos_x,pos_y,pos_z,rot_x,rot_y,rot_z,rot_w\n");
            framesRecorded = 0;
            metaWritten = false;
            recording = true;
        }

        private void HandleFrame(PixelSensorFrame frame, PixelSensorMetaData[] metaData)
        {
            PixelSensorPlane plane = frame.Planes[0];
            int width = (int)plane.Width;
            int height = (int)plane.Height;
            byte[] depth = CompactRows(plane);

            int valid = 0;
            for (int i = 0; i < width * height; i++)
            {
                if (System.BitConverter.ToSingle(depth, i * 4) > 0f)
                {
                    valid++;
                }
            }
            float center = System.BitConverter.ToSingle(depth, ((height / 2) * width + width / 2) * 4);
            lastFrameInfo = string.Format(CultureInfo.InvariantCulture, "{0}x{1}  valid {2:0}%  centre {3:0.000} m",
                width, height, 100f * valid / (width * height), center);

            if (!recording)
            {
                return;
            }

            string prefix = Path.Combine(burstFolder, "frame_" + framesRecorded.ToString("000"));
            File.WriteAllBytes(prefix + ".depth.f32", depth);

            PixelSensorPinholeIntrinsics intrinsics = null;
            foreach (PixelSensorMetaData data in metaData)
            {
                if (data is PixelSensorDepthConfidenceBuffer confidence && confidence.Frame.IsValid)
                {
                    File.WriteAllBytes(prefix + ".conf.f32", CompactRows(confidence.Frame.Planes[0]));
                }
                else if (data is PixelSensorPinholeIntrinsics pinhole)
                {
                    intrinsics = pinhole;
                }
            }

            Pose pose = feature.GetSensorPose(sensorId);
            framesCsv.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7},{8}\n",
                framesRecorded, frame.CaptureTime,
                pose.position.x, pose.position.y, pose.position.z,
                pose.rotation.x, pose.rotation.y, pose.rotation.z, pose.rotation.w);

            if (!metaWritten)
            {
                WriteMeta(width, height, intrinsics);
                metaWritten = true;
            }

            framesRecorded++;
            if (framesRecorded >= framesPerBurst)
            {
                File.WriteAllText(Path.Combine(burstFolder, "frames.csv"), framesCsv.ToString());
                recording = false;
            }
        }

        private static byte[] CompactRows(PixelSensorPlane plane)
        {
            int rowBytes = (int)(plane.Width * plane.BytesPerPixel);
            int stride = (int)plane.Stride;
            var result = new byte[rowBytes * plane.Height];
            byte[] source = plane.ByteData.ToArray();
            for (int row = 0; row < plane.Height; row++)
            {
                System.Buffer.BlockCopy(source, row * stride, result, row * rowBytes, rowBytes);
            }
            return result;
        }

        private void WriteMeta(int width, int height, PixelSensorPinholeIntrinsics intrinsics)
        {
            var ci = CultureInfo.InvariantCulture;
            var json = new StringBuilder();
            json.Append("{\n");
            json.AppendFormat(ci, "  \"format_version\": {0},\n", FormatVersion);
            json.AppendFormat(ci, "  \"test_case\": \"TC-R01-01\",\n");
            json.AppendFormat(ci, "  \"label\": \"{0}\",\n", sceneLabels[labelIndex]);
            json.AppendFormat(ci, "  \"date\": \"{0}\",\n", System.DateTime.Now.ToString("s", ci));
            json.AppendFormat(ci, "  \"sensor\": \"{0}\",\n", sensorId.SensorName);
            json.AppendFormat(ci, "  \"stream\": {0},\n", streamIndex);
            json.AppendFormat(ci, "  \"width\": {0},\n  \"height\": {1},\n", width, height);
            json.Append("  \"depth_unit\": \"metres, radial distance from the depth camera (Depth32), float32 little-endian, row-major, not flipped\",\n");
            json.Append("  \"pose_note\": \"sensor pose at predicted display time, not capture time\",\n");
            if (intrinsics != null)
            {
                json.AppendFormat(ci, "  \"focal_length\": [{0}, {1}],\n", intrinsics.FocalLength.x, intrinsics.FocalLength.y);
                json.AppendFormat(ci, "  \"principal_point\": [{0}, {1}],\n", intrinsics.PrincipalPoint.x, intrinsics.PrincipalPoint.y);
                json.AppendFormat(ci, "  \"fov\": [{0}, {1}],\n", intrinsics.FOV.x, intrinsics.FOV.y);
            }
            json.Append("  \"headset_distance_m\": null,\n");
            json.Append("  \"notes\": \"\"\n}\n");
            File.WriteAllText(Path.Combine(burstFolder, "meta.json"), json.ToString());
        }

        private void CreateStatusText()
        {
            Camera cam = Camera.main;
            var go = new GameObject("RecorderStatus");
            if (cam != null)
            {
                go.transform.SetParent(cam.transform, false);
            }
            go.transform.localPosition = new Vector3(0f, -0.15f, 1.2f);
            statusText = go.AddComponent<TextMesh>();
            statusText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = statusText.font.material;
            statusText.fontSize = 48;
            statusText.characterSize = 0.006f;
            statusText.anchor = TextAnchor.MiddleCenter;
            statusText.color = Color.white;
        }

        private void UpdateStatusText()
        {
            if (statusText == null)
            {
                return;
            }
            string rec = recording ? "RECORDING " + framesRecorded + "/" + framesPerBurst : "Trigger = record   Bumper = next label";
            statusText.text = "Depth: " + sensorState + "\n" + lastFrameInfo + "\nLabel: " + sceneLabels[labelIndex] + "\n" + rec;
        }

        private void OnDestroy()
        {
            if (feature != null && sensorStarted)
            {
                feature.StopSensor(sensorId, new[] { streamIndex });
                feature.DestroyPixelSensor(sensorId);
            }
        }
    }
}
