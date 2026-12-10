// Lab tool for TC-R01-01 and for the Replay source (DEC-016).
// Records short bursts of Magic Leap 2 depth frames (short range, stream 1) to the headset's
// app storage, so they can be pulled to data/recordings/ with adb.
//
// Controls (Magic Leap 2 controller):
//   Bumper  -> next scene label (flat, hole, small_hole, hand_local_only, close, standing)
//   Trigger -> record one take of framesPerTake frames (default 100) with the current label
//
// Output per burst: <persistentDataPath>/recordings/<yyyy-MM-dd_HHmmss>_<label>/
//   frame_000.depth.f32  width*height float32, radial distance in metres (Depth32), row-major, not flipped
//   frame_000.conf.f32   width*height float32 confidence (if the sensor delivered it)
//   frames.csv           index, capture time (ns), sensor pose at capture time (position xyz, rotation xyzw), pose source
//   meta.json            size, stream, intrinsics, label, format version
//
// Known limits (lab tool, not product code):
//   - Capture-time pose: the SDK 2.6.0 public API only gives the sensor pose at the next predicted
//     display time. CapturePoseLocator reaches the SDK's internal xrLocateSpace wrapper by reflection
//     to locate the sensor space at the frame's capture time. If that fails (other SDK version,
//     stripping), it falls back to the predicted pose and writes "predicted" in frames.csv and on
//     the status text. Keep the head still during a take either way.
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
        [Tooltip("100 still frames are needed for the noise measurement (RE-00 FR-07)")]
        [SerializeField] private int framesPerBurst = 100;
        [SerializeField] private string[] sceneLabels = { "flat", "hole", "small_hole", "hand_local_only", "close", "standing" };

        private MagicLeapPixelSensorFeature feature;
        private PixelSensorId sensorId;
        private bool sensorStarted;
        private long lastCaptureTime;
        private CapturePoseLocator poseLocator;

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

            poseLocator = new CapturePoseLocator(feature, sensorId);
            sensorStarted = true;
            sensorState = poseLocator.IsAvailable ? "running (capture-time pose)" : "running (WARNING: predicted pose, not capture time)";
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
            framesCsv = new StringBuilder("index,capture_time_ns,pos_x,pos_y,pos_z,rot_x,rot_y,rot_z,rot_w,pose_source\n");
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

            string poseSource = "capture_time";
            if (!poseLocator.TryGetPoseAt(frame.CaptureTime, out Pose pose))
            {
                pose = feature.GetSensorPose(sensorId);
                poseSource = "predicted";
            }
            framesCsv.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4},{5},{6},{7},{8},{9}\n",
                framesRecorded, frame.CaptureTime,
                pose.position.x, pose.position.y, pose.position.z,
                pose.rotation.x, pose.rotation.y, pose.rotation.z, pose.rotation.w, poseSource);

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
            json.Append("  \"pose_note\": \"sensor pose in the OpenXR app space; see pose_source per frame in frames.csv (capture_time or predicted)\",\n");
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
    /// <summary>
    /// Locates the depth sensor's space at a frame's capture time. Magic Leap SDK 2.6.0 has no public
    /// API for this (GetSensorPose uses the next predicted display time), so this reads SDK internals
    /// by reflection: MagicLeapPixelSensorFeature.SpaceInfoNativeFunctions, .AppSpace, .connectedSensors,
    /// PixelSensor.sensorSpace, and calls SpacesNativeFunctions.GetUnityPose(space, baseSpace, time),
    /// which wraps xrLocateSpace. Lab tool only; re-check these names after any SDK update.
    /// </summary>
    internal sealed class CapturePoseLocator
    {
        private const System.Reflection.BindingFlags Any =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

        private readonly MagicLeapPixelSensorFeature feature;
        private readonly object spaceFunctions;
        private readonly System.Reflection.MethodInfo getUnityPose;
        private readonly System.Reflection.PropertyInfo appSpaceProperty;
        private readonly ulong sensorSpace;
        private readonly object[] args = new object[3];

        public bool IsAvailable { get; }

        public CapturePoseLocator(MagicLeapPixelSensorFeature feature, PixelSensorId sensorId)
        {
            this.feature = feature;
            try
            {
                // Creates the sensor space inside the SDK if it does not exist yet.
                feature.GetSensorPose(sensorId);

                spaceFunctions = FindField(feature.GetType(), "SpaceInfoNativeFunctions")?.GetValue(feature);
                getUnityPose = spaceFunctions?.GetType().GetMethod("GetUnityPose", Any, null,
                    new[] { typeof(ulong), typeof(ulong), typeof(long) }, null);
                appSpaceProperty = FindProperty(feature.GetType(), "AppSpace");

                var sensors = FindField(feature.GetType(), "connectedSensors")?.GetValue(feature) as System.Collections.IDictionary;
                object sensor = sensors != null && sensors.Contains(sensorId) ? sensors[sensorId] : null;
                object space = sensor != null ? FindField(sensor.GetType(), "sensorSpace")?.GetValue(sensor) : null;
                sensorSpace = ToHandle(space);

                IsAvailable = getUnityPose != null && appSpaceProperty != null && sensorSpace != 0;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("CapturePoseLocator: falling back to predicted pose. " + e.Message);
                IsAvailable = false;
            }
            if (!IsAvailable)
            {
                Debug.LogWarning("CapturePoseLocator: SDK internals not found, frames.csv will say 'predicted'.");
            }
        }

        public bool TryGetPoseAt(long captureTimeNs, out Pose pose)
        {
            pose = Pose.identity;
            if (!IsAvailable)
            {
                return false;
            }
            try
            {
                ulong appSpace = ToHandle(appSpaceProperty.GetValue(feature));
                if (appSpace == 0)
                {
                    return false;
                }
                args[0] = sensorSpace;
                args[1] = appSpace;
                args[2] = captureTimeNs;
                pose = (Pose)getUnityPose.Invoke(spaceFunctions, args);
                // GetUnityPose returns Pose.identity when xrLocateSpace fails (e.g. time too old).
                return pose != Pose.identity;
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        private static ulong ToHandle(object xrHandle)
        {
            if (xrHandle == null)
            {
                return 0;
            }
            if (xrHandle is ulong value)
            {
                return value;
            }
            object handle = FindField(xrHandle.GetType(), "handle")?.GetValue(xrHandle);
            return handle is ulong h ? h : 0;
        }

        private static System.Reflection.FieldInfo FindField(System.Type type, string name)
        {
            for (System.Type t = type; t != null; t = t.BaseType)
            {
                System.Reflection.FieldInfo field = t.GetField(name, Any);
                if (field != null)
                {
                    return field;
                }
            }
            return null;
        }

        private static System.Reflection.PropertyInfo FindProperty(System.Type type, string name)
        {
            for (System.Type t = type; t != null; t = t.BaseType)
            {
                System.Reflection.PropertyInfo property = t.GetProperty(name, Any);
                if (property != null)
                {
                    return property;
                }
            }
            return null;
        }
    }
}
