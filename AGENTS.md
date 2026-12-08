# Project instructions

Project: Buckwheat AR Sandbox, a Magic Leap 2 prototype of a children's playground that imitates an archaeological excavation (Immersive Analytics, Universität Passau). Adapted from the team's Nurse Management repository rules (`AGENTS.md`, `docs/testing.md`) for Unity and C#.

## Instruction scope

- These instructions apply to the entire repository. `.claude/CLAUDE.md` imports this file; maintain the import instead of duplicating rules.
- Before changing files in a folder that has its own `AGENTS.md` (e.g. `Assets/Scripts/Core/`), also read and follow it.
  - [`Assets/Scripts/Core/AGENTS.md`](Assets/Scripts/Core/AGENTS.md): plain C#, no Unity scene or device code, every public method tested, no per-frame allocations.
  - [`Assets/Scripts/Sensing/AGENTS.md`](Assets/Scripts/Sensing/AGENTS.md): the three depth sources, capture-time head pose, never stop the sensor when the controller is lost.
  - [`Assets/Scripts/Visuals/AGENTS.md`](Assets/Scripts/Visuals/AGENTS.md): Shader Graph + one HLSL file, bright colours only, kid-view rules, check both eyes on the headset.
- Follow the established repository configuration and the decisions in the vault (`DEC-xxx`); do not invent architectural or tooling decisions.
- Requirements (features `F01`-`F12` with acceptance criteria, `NFR-01` Efficiency, `NFR-02` Understandability) and decisions live in the team's Obsidian vault (IA-notes), not in this repository. If you need a feature note and don't have it, ask for it instead of guessing.

## Scope and domain

- Implement the ticket's acceptance criteria; keep unrelated changes separate.
- Respect the layer boundaries `Sensing` -> `Core` -> `Visuals` (see README, Architecture). Proposal notes do not authorise redesigns.
- Before starting, check the ready check: clear goal and scope, verifiable criteria with concrete values (cm, ms, fps), dependencies (recordings, measurements, headset slot), manageable size. **No code for an AC that still has a TBD value.**
- Use confirmed measurements, thresholds and decisions. Never invent requirements. **Never treat a missing measurement as zero:** a depth pixel without a value is "unknown", not height 0; a grid cell nobody has seen keeps its last known height.
- **Language:** the kid view shows no text and no numbers (NFR-02, DEC-020). The expert view, developer-facing logs, diagnostics, code identifiers, comments, commit messages and documentation are English.
- **Recordings and people:** never commit photos, video or depth recordings that show people. Tests use synthetic depth frames or recordings of the bucket only.

## Code

- Prefer loosely coupled components with clear responsibilities and replaceable implementations (e.g. the three depth sources behind one interface, DEC-016). Keep designs proportional to current requirements.
- **Object-oriented design:** clear responsibilities, encapsulation, composition over inheritance. Do not introduce classes where a simple static method is enough. Plain C# classes in `Core`; `MonoBehaviour` only where Unity needs a component.
- **Naming:** descriptive, unambiguous names. Name methods by action and subject (`CalculateRemainingDepth`, not `RemainingDepth`), following the C# conventions: PascalCase for types, methods and properties, camelCase for locals and parameters, `_camelCase` for private fields. Names must reflect actual behaviour (conversion vs aggregation).
- **Constants:** named constants with the unit in the name for thresholds and conversion factors (`const float ContourIntervalMetres = 0.02f;`). No magic numbers.
- **Readability:** meaningful variable names, straightforward control flow, one statement per line, no condensed expressions.
- **Comments:** prefer clear names over comments that restate the code. Comment non-obvious reasoning, sensor constraints and workarounds. XML doc comments (`///`) on every public type and member: purpose, parameters, return value, exceptions.
- **Error handling:** validate parameters early with guard clauses. Handle sensor, file and I/O failures with specific exceptions or explicit "no data" results. Never silently swallow unexpected errors. No exceptions and no logging inside per-frame hot loops.
- **Performance (NFR-01):** no managed allocations per frame (no `new` arrays or lists, LINQ, string concatenation, boxing in `Update` or per-depth-frame code); preallocate. Plain loops first; Burst + Jobs only when the Profiler shows the need.
- Avoid premature abstraction and overengineering. Don't invent Unity or Magic Leap API names; if unsure, write `// verify in the docs` and say so.
- The team is new to Unity: when adding a script, say which GameObject it goes on, which component settings it needs, and any package or project setting.

## Testing

Tests are written from the acceptance criteria **before** the code (DEC-026).

1. **Write the tests first:** at least one test per AC, plus tests for the NFR targets and rules the change touches. Show them for review before writing the code.
2. **Write the code**, then run the tests (Unity Editor closed): `powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-tests.ps1 [Category]`. Exit code 0 = passed, 1 = failed, 2 = could not run. Repeat until everything passes.
3. **Never change a test to make it pass:** no `[Ignore]`, no wider tolerances, no deleted asserts, no changed expected values. If a test looks wrong, say why and wait for a decision. Fix or report flaky tests; never skip them silently.

### Put each behaviour at the lowest useful layer

| Behaviour | Layer and tools | Essential examples |
|---|---|---|
| Calculations: depth -> height, contour levels, remaining depth, instruction, found state, smoothing | EditMode unit test on `Core` (NUnit, Unity Test Framework) | Normal, boundary and error cases; "no value" stays distinct from 0 |
| Sensor logic on real data | Replay test: recorded frames from `data/recordings/` through `Core` | Hole of known depth measured within tolerance; noisy flat surface gives no false contours |
| Prefabs, kid-view rules, components wired | EditMode test that loads the prefab | Kid view has no text component, max 3 visual elements; every state has picture + colour + sound |
| Performance budgets that can run on a laptop | EditMode test | `Is.Not.AllocatingGCMemory()` around the per-frame update (verify in the docs) |
| Frame time, latency, alignment, overheating, understandability | Device test `TC-Fxx-yy` in the vault | Profiler on the headset, filmed latency, silent test with adults |

### Test authoring rules

- **Where:** `Assets/Tests/EditMode/`, mirroring the code: `Assets/Scripts/Core/HeightMap.cs` -> `Assets/Tests/EditMode/Core/HeightMapTests.cs`.
- **Names:** `<RequirementId>_<Behaviour>_When<Condition>_Then<ExpectedResult>`, e.g. `F04_AC3_Instruction_WhenRemainingDepthBelowCarefulThreshold_ThenCareful`, `NFR01_T4_HeightMapUpdate_WhenFrameProcessed_ThenNoAllocation`, `Rule_CoreAssembly_WhenReferencesRead_ThenNoMagicLeapReference`.
- **Categories:** `[Category("F04")]`, `[Category("NFR-01")]`, `[Category("Rules")]`, plus `[Category("Replay")]` for recorded data.
- **Structure:** Arrange-Act-Assert with explicit `// Arrange`, `// Act`, `// Assert` comments in every test. Small, readable, deterministic, one behaviour per test.
- **Independence:** define expected values independently (from the AC, a measurement or a hand calculation); never reproduce the implementation's calculation or mock the unit under test. Each test must fail for a plausible defect in the behaviour it names.
- **Coverage:** include normal, boundary, edge and error cases ("no value" pixels, empty grid, sensor not started). Line coverage of `Buckwheat.Core` stays at or above **80%** (`run-tests.bat -Coverage`). Prioritise realistic failures over test counts.
- **Determinism:** no wall-clock time, randomness without a seed, or dependence on test order or developer settings. Inject time and random sources where a feature needs them.
- **Data:** synthetic, minimal fixtures; recordings of the bucket only.
- Do not add empty suites or skipped placeholder tests.
- Tolerances are named constants with units (`const float ToleranceMetres = 0.01f;`).

### Hard rules and how they are checked

| Rule | Source | Check |
|---|---|---|
| No Magic Leap / OpenXR code in `Assets/Scripts/Core/` | DEC-010 | `Buckwheat.Core.asmdef` references no Magic Leap assembly (won't compile); rule test reads the asmdef |
| No managed allocations per frame | NFR-01 #4 | `Is.Not.AllocatingGCMemory()` test |
| At most 5 ms per depth frame, 150 ms latency, no overheating | NFR-01 #2, #3, #5 | Device tests; laptop timing test only catches big slowdowns |
| Unity 6000.3.28f1, OpenXR package 1.16 or lower | DEC-012 | Rule test reads `ProjectSettings/ProjectVersion.txt` and `Packages/manifest.json` |
| Kid view: no text or numbers, max 3 visual elements | NFR-02 #1, #4 | Prefab test |
| Every kid-view state has picture + colour + sound | NFR-02 #3 | Prefab / data test |
| Shader Graph with the contour maths in one `.hlsl` Custom Function; bright-only colours | DEC-019 | Review + device test |
| Use the head pose from the depth frame's capture time | Architecture | Replay / device test |

## Delivery

- Follow the Git workflow in the README, the branch rules and the issue / pull request templates.
- **Branches:** `<issue number, 3 digits>-<type>/<short_name>`, type `feature`, `task` or `bug`, e.g. `012-feature/f01_contour_lines`. Branch from `development`; pull requests target `development`; `main` only receives tested demo versions.
- **Atomic commits:** one commit per cohesive, complete change, including its tests and documentation. No micro-commits, no unrelated changes in one commit.
- **Commit messages:** Conventional Commits with concise imperative subjects: `feat:`, `fix:`, `refactor:`, `test:`, `docs:`, `chore:`. Reference the issue, e.g. `feat: draw contour lines from the height map (#12)`.
- **Commit hygiene:** stage only related changes and review the staged diff before committing. Preserve history unless told otherwise. Unity `.meta` files are committed together with their asset.
- `.github/ISSUE_TEMPLATE/task.md` is the source of truth for the Definition of Done.
- Before handoff, verify the relevant ACs, run the tests, and review affected documentation. If a check cannot run (no Unity project yet, no headset), report that; never invent successful results.
- Report implemented changes, validation results (the test summary line), limitations, device-only checks still open, and unresolved issues.
- Never claim tests, builds, reviews, merges or device runs succeeded without verification.
- Do not push, merge, or change GitHub (issues, pull requests, settings) unless explicitly authorised. Don't change `ProjectSettings/ProjectVersion.txt` or package versions without an explicit OK.

## Security

- Never read, modify, print or expose secrets, `.env` files or credentials.
- Never commit credentials, tokens, private keys, the Magic Leap SDK `.tgz`, or builds (`.apk`).
