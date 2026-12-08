# Sensing instructions

These instructions extend the [repository-root instructions](../../../AGENTS.md) and apply to C# code inside `Assets/Scripts/Sensing/` (assembly `Buckwheat.Sensing`): depth sources and bucket alignment.

## Depth sources

- **One interface, three sources (DEC-016):** Live (Magic Leap 2 Pixel Sensor), Replay (`data/recordings/`) and Synthetic (generated bucket with a hole) implement the same depth-source interface and deliver the same "depth frame + sensor pose at capture time" to `Core`. A new source must not need any change in `Core` or `Visuals`.
- **Thin layer:** Sensing reads the device and converts its data into plain Core types. Calculations (height map, smoothing, contours, dig state) belong in `Core`, where they can be unit-tested.
- **Magic Leap and OpenXR APIs live only here.** Do not invent API names; follow the official Magic Leap 2 docs and the SDK's `PixelSensorExample.cs`, and mark anything not checked with `// verify in the docs`.

## Sensor rules

- **Capture-time pose:** transform every depth frame with the sensor pose at the frame's capture timestamp, never with the current camera or render pose. Otherwise the height map shifts when the head moves.
- **Never stop the depth sensor when the controller is lost.** The SDK sample stops depth when controller tracking is lost; we must not copy that check. The controller is only used for rim-dot calibration (DEC-018); digging is by hand.
- **Depth is radial distance in metres** from the depth camera (`Depth32`), not height. Pass the confidence data on so that `Core` can mark low-confidence pixels as "no value".
- **Process each depth frame once,** when a new frame arrives (about 30 fps), not every render frame. Reuse the same buffers for every frame (NFR-01).
- **Fail visibly:** sensor permission denied, sensor not available or not started is reported as an explicit state (shown in the expert view and in developer logs), never as an empty or all-zero frame.
- Start, configure and stop the sensor with the app lifecycle (pause, resume, quit), and release it on quit.

## Recordings and tests

- Recordings in `data/recordings/` show the bucket only, never people (root rules). Record the format version and sensor mode with each recording.
- Replay and Synthetic sources are tested in EditMode (`Assets/Tests/EditMode/Sensing/`); the Live source is checked with device tests `TC-Fxx-yy` / `TC-Rxx-yy` from the vault. Report device checks that could not be run.
