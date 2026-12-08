# Core instructions

These instructions extend the [repository-root instructions](../../../AGENTS.md) and apply to C# code inside `Assets/Scripts/Core/` (assembly `Buckwheat.Core`) and to its tests in `Assets/Tests/EditMode/Core/`.

## C# code

- **Plain C# only:** Core receives plain data (depth frame as `float[]`, sensor pose, bucket pose) and returns plain data (height grid, contour levels, remaining depth, instruction, found state). No `MonoBehaviour`, `ScriptableObject`, `GameObject`, `Transform`, scene or prefab access, no `Time`, `Input` or `Debug.Log`.
- **No device code:** `Buckwheat.Core.asmdef` references no Magic Leap, OpenXR or XR assembly and no other Buckwheat assembly (DEC-010). Never add a reference to make something compile; move the code to `Sensing` or `Visuals` instead.
- **Inputs are injected:** time, random sources and configuration (grid size, contour interval, thresholds) come in as parameters or constructor arguments, never from static or global state.
- **Missing data:** a depth pixel without a value or with low confidence is "unknown", never 0. A grid cell that was not seen in a frame keeps its last known height. Make "no value" explicit in the types or with a documented sentinel.
- **Units:** metres and seconds throughout; put the unit in constant and parameter names (`ContourIntervalMetres`, `smoothingWindowSeconds`).

## Performance (NFR-01)

- **No allocations per depth frame:** preallocate every buffer in the constructor or an explicit `Resize` method; per-frame methods write into those buffers. No `new`, LINQ, `foreach` over interfaces, closures, boxing or string building in per-frame code.
- Plain `for` loops over arrays first. `Unity.Mathematics`, `Unity.Collections` and Burst Jobs only after the Profiler on the headset shows the need and the team agrees; they stay free of Magic Leap APIs.
- Hot loops do not throw and do not log; validate parameters once, outside the loop.

## Tests and checks

- **Every public method has tests** before it is written (DEC-026): normal, boundary, error and "no value" cases, in `Assets/Tests/EditMode/Core/<ClassName>Tests.cs`.
- Every per-frame method has an allocation test (`Is.Not.AllocatingGCMemory()`, verify in the docs) in category `NFR-01`.
- Keep line coverage of `Buckwheat.Core` at or above 80% (`run-tests.bat -Coverage`).
- Expected values come from the AC, a measurement or a hand calculation written in the test, never from calling the code under test.
