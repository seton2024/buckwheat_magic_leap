# Buckwheat AR Sandbox

An immersive analytics prototype for Magic Leap 2: a bucket of buckwheat with a cube hidden inside. While the user digs, the headset draws live depth contour lines and a height colour map on the buckwheat, shows where the cube is, and tells the user how much depth is left until they find it.

Course project for Immersive Analytics (Challenge 1, "Data in the Wild"), Universität Passau, WS 2026/27. Inspired by NVIDIA's [Augmented Reality Sandbox](https://developer.nvidia.com/blog/augmented-reality-sandbox/), with the visuals in the headset instead of a projector.

## Current status

- Laptop setup guide done (23 Nov 2026), see [Laptop setup](#laptop-setup).
- Repository files prepared (30 Nov 2026); Unity project created on Seton's laptop (8 Dec 2026, Unity 6000.3.28f1, URP), not yet configured for Magic Leap.
- Depth sensor go/no-go test (TC-R01-01): not run yet.

## Deadlines

| Date | Deliverable |
|---|---|
| 14 Dec 2026 | Midterm demo (must-have features F01-F05) |
| 25 Jan 2027 | Final demo |
| 1 Feb 2027 | Slides |

## Where things live

| What | Where |
|---|---|
| Code, Unity project, depth recordings | this repository (`C:\Dev\buckwheat_magic_leap` on both laptops) |
| Decisions, features F01-F11, risks, test cases, test reports, meeting protocols, measurements, setup notes | the team's Obsidian vault (IA-notes) |
| Tasks | GitHub issues (template `.github/ISSUE_TEMPLATE/task.md`) |

## Directory structure

The repository root **is** the Unity project root (as in the Unity `.gitignore` template).

```
C:\Dev\
├── buckwheat_magic_leap/        this repository = Unity 6000.3.28f1 project
│   ├── Assets/
│   │   ├── Scenes/
│   │   ├── Scripts/Core/          plain C#, no Magic Leap APIs, unit-testable
│   │   ├── Scripts/Sensing/       ML2 depth capture, marker tracking
│   │   ├── Scripts/Visuals/       contour/colour shader, distance graph, highlight
│   │   └── Tests/EditMode/        Unity Test Framework tests for Core
│   ├── Packages/                  manifest.json (Magic Leap SDK from the .tgz)
│   ├── ProjectSettings/
│   ├── data/recordings/           depth frames recorded on the headset (Git LFS)
│   ├── .github/                   issue and pull request templates
│   ├── tools/                     run-tests.ps1, git-hooks/pre-push
│   ├── .claude/                   CLAUDE.md (imports AGENTS.md), settings.json
│   ├── run-tests.bat  AGENTS.md   run the tests; rules for coding agents and us
│   ├── .gitignore  .gitattributes  README.md
│   └── (Library/, Temp/, Logs/, UserSettings/ are generated and not versioned)
├── magicleap_sdk/v2.6.0/        com.magicleap.unitysdk.tgz (not in Git; manifest.json points here)
├── MagicLeap_Examples_63/       copy of the Examples project (not in Git)
└── Builds/                      .apk files (not in Git)
```

| Directory | Content |
|---|---|
| `Assets/Scripts/Core/` | Logic on plain data: depth array -> height map, contour levels, remaining depth, instruction ("deeper", "almost there", "careful"), found state. **No Magic Leap or scene code here.** |
| `Assets/Scripts/Sensing/` | Everything that talks to the Magic Leap 2: depth camera, marker tracking, headset pose. |
| `Assets/Scripts/Visuals/` | Shaders, materials, the distance graph UI and the highlight. |
| `Assets/Tests/EditMode/` | Unit tests for `Core`, run in the Unity Test Runner without the headset. |
| `data/recordings/` | Depth frames for replay tests, one folder per session. |

## Architecture

```
Magic Leap 2 depth camera ──> Sensing ──> depth frame (float[])
                                              │
rim marker ──> Sensing ──> bucket pose ──────>│
                                              v
                                   Core: height map -> contour levels,
                                         remaining depth -> instruction, found state
                                              │
                                              v
                    Visuals: contour + colour shader, distance graph, highlight
```

`Core` only receives plain data, so the same code runs on the headset, in EditMode unit tests and in replay tests with recorded frames. `Core`, `Sensing`, `Visuals` and `Tests/EditMode` each have their own Assembly Definition (`.asmdef`).

## Testing

| Layer | What | Where | When |
|---|---|---|---|
| Unit tests | `Core` logic, one or more tests per acceptance criterion, NFR targets, rule checks | `Assets/Tests/EditMode/`, Unity Test Runner or `run-tests.bat` | After every change, before every push |
| Replay tests | Recorded depth frames through `Core` (e.g. a hole of known depth is measured within tolerance) | `Assets/Tests/EditMode/`, data from `data/recordings/` | When `Core` or the filtering changes |
| Device tests | Test cases `TC-Fxx-yy` / `TC-Rxx-yy` on the headset (frame time, latency, silent tests) | Test cases and reports in the vault | Per feature; full run on 8 Dec before the midterm |

Tests are written from the acceptance criteria **before** the code (DEC-026); Claude follows `AGENTS.md`. There is no CI (DEC-007), so we run the tests ourselves:

- **In Unity:** Window -> General -> Test Runner -> EditMode -> Run All.
- **Coverage:** `run-tests.bat -Coverage` also writes an HTML coverage report of `Buckwheat.Core` to `TestResults/coverage/` (target: at least 80% line coverage). Needs the Code Coverage package (`com.unity.testtools.codecoverage`, install it from the Package Manager).
- **Without opening Unity:** close the Unity Editor, then double-click `run-tests.bat` in the repository root. It runs all EditMode tests in the background (1-3 min) and prints `Total / Passed / Failed` plus every failed test. `run-tests.bat F01` runs only the tests of one feature. Results: `TestResults/editmode-results.xml` (not committed).
- **Optional Git hook** (runs the tests before every `git push` and stops the push if one fails): once per laptop, `git config core.hooksPath tools/git-hooks`. Skip once with `git push --no-verify`.
- If Unity is not installed in the Unity Hub default folder, set the environment variable `UNITY_EXE` to the full path of `Unity.exe`.

The full guide is in the vault: *03 Tests/How to run the tests*.

## Workflow

Adapted from the team's Nurse Management repository. The rules for coding agents (and for us) are in `AGENTS.md`; `.claude/CLAUDE.md` imports it.

- **Issues:** every task is a GitHub issue from `.github/ISSUE_TEMPLATE/task.md` (goal, ACs, test cases, ready check, Definition of Done). Failed checks become issues from `bug.md`, titled `BUG### <AC or rule ID> <short text>`, with a severity.
- **Branches:** `main` holds tested demo versions only; `development` collects finished work. Work branches are `<issue number, 3 digits>-<type>/<short_name>`, type `feature`, `task` or `bug`, e.g. `012-feature/f01_contour_lines`. Branch from `development`, open the pull request into `development`.
- **Commits:** one commit per complete change (code + tests + docs), Conventional Commits: `feat:`, `fix:`, `refactor:`, `test:`, `docs:`, `chore:`, with the issue number, e.g. `feat: draw contour lines from the height map (#12)`. Review the staged diff before committing; commit `.meta` files with their assets.
- **Tests first:** tests are written from the ACs before the code (see Testing).
- **Pull requests:** link the issue, list "ACs covered", the test summary line and the device tests run. Both team members check every change together before merging.
- **Releases to `main`:** before a demo (midterm 14 Dec, final 25 Jan), merge `development` into `main` after the full device test run and the DoD check matrix in the vault.
- **Formatting:** `.editorconfig` sets indentation, line endings and C# naming for VS Code / Visual Studio.

## Laptop setup

### Rules we both follow

1. **Same Unity version on both laptops: `6000.3.28f1` (Unity 6.3 LTS).** The course slides mention 6000.3.25f1; both are 6.3 LTS, what matters is that we match. Different versions make Unity upgrade the project and Git gets messy.
2. **Build route:** Magic Leap 2 as an Android app (`.apk`) through OpenXR (confirmed by the TA).
3. **OpenXR Plugin package at 1.16 or lower.** Unity removes Magic Leap support in 1.17: never click "Update" on it. (1.16.1 is fine.)
4. **Unity projects live outside OneDrive, in `C:\Dev`** (short paths, no OneDrive locks). The project is `C:\Dev\buckwheat_magic_leap` on both laptops, and the Magic Leap SDK file is in `C:\Dev\magicleap_sdk\v2.6.0\` on both laptops.
5. **No Unity 6.5 or later:** they have no Magic Leap support.

### Steps (about 1.5-2 h, ~20 GB download, no headset needed until 7.5)

| Step | What | Time |
|---|---|---|
| 0 | Windows checks + accounts | 15 min |
| 1 | Unity Hub + free Personal license | 10 min |
| 2 | Unity 6000.3.28f1 + Android modules | 30-60 min |
| 3 | Code editor | 10 min |
| 4 | Magic Leap Hub 3 + Magic Leap packages | 15 min |
| 5 | Test project + first script | 20 min |
| 6 | One ADB for Unity and ML Hub | 2 min |
| 7 | Magic Leap Examples project (7.4 before building, 7.5 in the lab) | 30 min |

**0. Before you start**
- Smart App Control (Start -> Windows Security -> App & browser control): if **On**, Unity cannot compile (unsigned DLLs are blocked, empty projects open with "Enter Safe Mode?"). There is no per-app exception: turn it off (your decision; Defender keeps running) or do the Unity work on another computer.
- System type x64 (Intel/AMD) or Arm64 (Snapdragon); at least 25 GB free.
- Accounts: Unity ID (personal email), Magic Leap developer account (any email), GitHub (personal).

**1. Unity Hub** - install from unity.com/download (Windows x64), sign in. Cancel the automatic Unity 6.6 install (uninstall it if it finished). Preferences -> Licenses -> Add -> free Personal license. Check: Licenses shows *Personal*.

**2. Unity 6000.3.28f1** - Installs -> Install Editor -> 6000.3.28f1 (or via unity.com/releases/editor/archive). Modules: **Android Build Support + OpenJDK + Android SDK & NDK Tools**; untick Visual Studio (unless you want it) and all other platforms. Accept the Android SDK license. Check: the card shows Android and Windows badges.

**3. Code editor** - VS Code + the *Unity* extension by Microsoft (pulls in C# Dev Kit and C#; accept the .NET SDK prompt), or Visual Studio Community with "Game development with Unity".

**4. Magic Leap Hub 3** - ml2-developer.magicleap.com/downloads -> `ml-hub-win32.exe` (the normal Windows installer). Packages: install **Unity Package 2.6.0** and **Unity Examples 2.6.0** only. Check:
- `C:\Users\<you>\MagicLeap\tools\unity\v2.6.0\com.magicleap.unitysdk.tgz`
- `C:\Users\<you>\MagicLeap\tools\unity\v2.6.0\MagicLeap_Examples\`

**5. Test project** - Hub -> New project (filter *All*) -> 6000.3.28f1, template **Universal 3D (URP)**, *Create new local project*, location `C:\Dev`. Link the editor: Edit -> Preferences -> External Tools -> External Script Editor -> Regenerate project files. Create a `Spin` MonoBehaviour that rotates a cube. Done when: code suggestions work, the cube spins, the Console has no red errors. Throw the project away afterwards.

**6. One ADB** - ML Hub 3 -> Settings -> Developer -> *Use custom ADB* ->
`C:\Program Files\Unity\Hub\Editor\6000.3.28f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe` -> Restart Now. (Fixes "Multiple ADB server instances found".)

**7. Magic Leap Examples** (quickest depth test, no code)
- 7.1 Copy `MagicLeap_Examples` to `C:\Dev` and rename the copy to `MagicLeap_Examples_63` **before** opening. Never open the original (it is the backup; opening upgrades it from Unity 6.0).
- 7.2 Hub -> Add project from disk -> open with 6000.3.28f1 (do not install 6000.0.23f1 or 6000.3.29f1). Dialogs: URP Material upgrade -> OK; API Update Required -> *I Made a Backup. Go Ahead!*; package updates -> don't update; *Enter Safe Mode?* -> Quit and check the errors together.
- 7.3 Console 0 red errors (XR Keyboard errors during first import disappear; else remove that package). Build Profiles: Android active, scenes include PixelSensors and MarkerTracking. XR Plug-in Management -> Android: OpenXR + Magic Leap feature group. Player -> Android -> Other Settings: Package Name `com.unipassau.ia.mlexamples`, Target Architectures x86_64 only, Scripting Backend IL2CPP, Graphics APIs Vulkan only, Minimum API Level 29, Color Space Linear.
- 7.4 **Before the first build:** close Unity, move `Packages\com.magicleap.unitysdk` to `C:\Dev\backup_embedded_sdk` (don't delete), and in `Packages\manifest.json` point `com.magicleap.unitysdk` to the `.tgz`. Then Package Manager shows Magic Leap SDK 2.6.0, not embedded. (Otherwise the build fails: "Script updater for ...MagicLeap.SDK.dll failed with exitcode 130".) First build dialogs: URP Compatibility Mode -> *Keep Compatibility Mode*; Android SDK missing API 29, 30 -> *Update Android SDK*; Save Scene "Untitled" -> *Don't Save*. **Confirmed 30.11.2026:** the build succeeded (`ml_examples.apk`, 65 MB) and runs on the lab headset.
- 7.5 **In the lab:** look first (Settings -> About, installed apps), ask the TA before changing anything, never install OS updates. Developer mode (tap Build number 7x), USB-C into the Compute Pack, MTP, allow USB debugging -> headset appears in ML Hub 3 -> Device. Build And Run -> `C:\Dev\Builds\ml_examples.apk`. Open Pixel Sensors, allow depth permission, test on the buckwheat (see test case TC-R01-01).
- 7.6 **What we saw on the first run (30.11.2026)** - the app installs as `com.unipassau.ia.mlexamples` and starts by itself.
  - **Control is by the controller, not by hands:** point the ray at a menu item and pull the trigger. The Examples' menu has no hand rays.
  - **The scene menu only works once** (common with Unity drop-downs in XR). Workaround: Build Profiles -> Scene List -> untick everything except `Scenes/PixelSensors` -> Build And Run again; the app opens straight in the depth sample.
  - **Depth resets to "Select pixel sensor type" after ~3 s:** `PixelSensorExample.cs` line 71 stops all sensors when the headset loses sight of the controller (also when you look down at the box). Fix: comment out lines 71-75 (`//` in front of each), save, 0 errors, Build And Run. Our own code will not have this check.
  - **Near objects are black, far ones coloured:** the sample uses stream 0 = long range (~1-5 m, 5 fps). Closer than that = no value = black = see-through on ML2.
  - **Short range** (stream 1): in `PixelSensorExample.cs` line 311 `ConfiguredStream = 0;` -> `ConfiguredStream = 1;`, and line 377 `Visualizer.Initialize(0, PixelSensorFeature, SensorId);` -> `Visualizer.Initialize(ConfiguredStream, PixelSensorFeature, SensorId);` (the visualizer takes its colour range from the stream it is given). Built 30.11.2026. Careful when pasting: a leftover old line gives `error CS1002: ; expected`.
  - **Screenshots / video:** on the headset the Capture app (real world + overlay); on the laptop ML Hub 3 -> Device Stream (live view, can record). Button names not checked yet.

### Problems we hit

| Problem | Cause | Fix |
|---|---|---|
| Empty project: "Enter Safe Mode? ... compilation errors" | Smart App Control blocks unsigned Unity DLLs (0x800711C7) | Quit, turn Smart App Control off, reopen |
| Hub installs Unity 6.6 by itself | Hub installs the newest version on first start | Cancel / uninstall; use 6000.3.28f1 |
| "Visual Studio Community 2026 - installation failed" | Hub ticks VS by default | Harmless with VS Code; don't retry |
| CMake download hangs in Hub | CMake 3.22.1 download stalled | Ignore for now; add via Android SDK manager if a build needs it |
| Only game templates in New project | Filter set to "Learn" | Switch filter to All |
| Project name offers Unity Cloud | Unity Cloud is optional | Create new local project |
| Build fails: "Script updater for ...MagicLeap.SDK.dll failed with exitcode 130" | API updater crashes on the embedded SDK | Step 7.4 |
| Build asks about URP Compatibility Mode | Examples use the old URP render path | Keep Compatibility Mode |
| "Android SDK is missing API 29, 30" | Hub installs only the newest platform | Update Android SDK |
| "Multiple ADB server instances found" | Unity and ML Hub each run an ADB | Step 6 |
| "XR Plug-in Management: Timeout ... after 30s" | Unity still importing | Harmless |
| XRBaseInteractable errors in ML XR Keyboard | First import | Disappear after import; else remove the package |
| Scene drop-down works only once on the headset | Unity drop-downs in XR | Build with only `Scenes/PixelSensors` ticked (7.6) |
| Depth stops after ~3 s / when looking down | Sample stops sensors when the controller is not tracked (line 71) | Comment out lines 71-75 (7.6) |
| Near objects black in the depth view | Sample uses long-range stream 0 (~1-5 m) | Switch to stream 1 (lines 311, 377) or step back 1.5-2 m |

## Creating the project (once, then the other one clones)

1. Copy `com.magicleap.unitysdk.tgz` from `C:\Users\<you>\MagicLeap\tools\unity\v2.6.0\` to `C:\Dev\magicleap_sdk\v2.6.0\` (on **both** laptops).
2. Hub -> New project -> 6000.3.28f1, **Universal 3D (URP)**, *Create new local project*, name `buckwheat_magic_leap`, location `C:\Dev`. (Unity Hub needs a new or empty folder, so the repository files are copied in afterwards.)
3. Close Unity, copy the repository's files (`README.md`, `AGENTS.md`, `.claude/`, `.editorconfig`, `run-tests.bat`, `.gitignore`, `.gitattributes`, `.github/`, `tools/`, `data/`) into `C:\Dev\buckwheat_magic_leap`.
4. Close Unity. Open `Packages/manifest.json` in a text editor and add this line as the first line inside `"dependencies": {` (copy it exactly; the path points to the SDK file, which is in the same place on both laptops):
   ```json
   "com.magicleap.unitysdk": "file:C:/Dev/magicleap_sdk/v2.6.0/com.magicleap.unitysdk.tgz",
   ```
   The same line already works in `MagicLeap_Examples_63` (step 7.4). Done on Seton's laptop 08.12.
5. Open the project. Configure for Magic Leap 2 (settings as in step 7.3): Android build profile, XR Plug-in Management -> OpenXR + Magic Leap feature group, x86_64, IL2CPP, Vulkan, Minimum API 29, Linear, Package Name **`com.unipassau.ia.buckwheat`**. Keep OpenXR at 1.16 or lower.
6. Edit -> Project Settings -> Editor: Asset Serialization **Force Text**, Version Control **Visible Meta Files**.
7. Create the folders and Assembly Definitions:

   | Folder | Assembly Definition | References |
   |---|---|---|
   | `Assets/Scripts/Core` | `Buckwheat.Core` | none |
   | `Assets/Scripts/Sensing` | `Buckwheat.Sensing` | `Buckwheat.Core`, Magic Leap / OpenXR assemblies |
   | `Assets/Scripts/Visuals` | `Buckwheat.Visuals` | `Buckwheat.Core` |
   | `Assets/Tests/EditMode` | `Buckwheat.Tests.EditMode` | `Buckwheat.Core` (test assembly, Editor only) |

8. Push (below). The other person: install steps 0-6, put the `.tgz` in `C:\Dev\magicleap_sdk\v2.6.0\`, then `git clone` into `C:\Dev` and open with 6000.3.28f1.

## Push to GitHub

In `C:\Dev\buckwheat_magic_leap`:

```bash
git init -b main
git lfs install
git remote add origin https://github.com/seton2024/buckwheat_magic_leap.git
git add .
git commit -m "Create Unity project and repository structure"
git push -u origin main
git switch -c development
git push -u origin development
```

Then on GitHub: Settings -> Branches -> protect `main` and `development` (changes only through pull requests). Once per laptop: `git config core.hooksPath tools/git-hooks` (optional test hook).

Then, once (repo owner): Settings -> Advanced Security -> enable **Secret Protection** and **Push protection**. Free while the repo is public; GitHub then blocks any push that contains a key or token. Steps and reasons: vault note "07 Setup/GitHub secret scanning".

## Rules

- Unity 6000.3.28f1 only; OpenXR <= 1.16; projects in `C:\Dev`, never in OneDrive; Magic Leap SDK in `C:\Dev\magicleap_sdk\v2.6.0\` on both laptops.
- Never commit the Magic Leap SDK `.tgz`, builds, photos or recordings of people, or credentials.
- C# classes and assets: PascalCase, one class per file, file name = class name. Other files and folders: lowercase with `_`.
- Language: English for documentation, code, identifiers and comments.

## Glossary

| Term | Meaning |
|---|---|
| ML2 | Magic Leap 2 headset |
| ML Hub 3 | Magic Leap desktop app: downloads the SDK, shows the connected headset |
| ADB | Android Debug Bridge, talks to the headset over USB |
| OpenXR | Standard XR API; Unity's route to the ML2 |
| URP | Universal Render Pipeline, the render pipeline Magic Leap recommends |
| Depth frame | One image from the depth camera: distance from the sensor per pixel |
| Height map | Grid of surface heights in the bucket's coordinate frame |
| Contour line (iso-line) | Line connecting points of equal height |
| Rim marker | Tracked marker on the bucket rim that defines the bucket frame |
| Remaining depth | Surface height above the cube top at the cube's position |
| EditMode test | Unity unit test that runs in the editor without Play mode |
| Replay test | Test that feeds recorded depth frames into `Core` |
| asmdef | Assembly Definition: makes a folder its own compiled unit; needed for tests |
| LFS | Git Large File Storage, for binary files |

## Sources

- [Magic Leap 2 developer docs](https://developer-docs.magicleap.cloud/): Install the Tools (Unity OpenXR), Magic Leap Hub 3: Get Started
- Unity: Magic Leap support in Unity 6.3 and removal in 6.5
- Microsoft: Smart App Control FAQ
- [NVIDIA Augmented Reality Sandbox](https://developer.nvidia.com/blog/augmented-reality-sandbox/)
