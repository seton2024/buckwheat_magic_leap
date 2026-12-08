---
name: Task / feature
about: A feature (F01-F11) or a technical task, with acceptance criteria and Definition of Done
title: "[Fxx] "
labels: []
assignees: []
---

## Goal

[Who needs which outcome, and why? Name the vault note, e.g. F01 Live contour lines.]

## Scope / dependencies

[Boundaries, required input (recordings, measurements) or blockers. Remove if unnecessary.]

## Acceptance criteria

- [ ] AC1: Given ..., when ..., then ...
- [ ] AC2: Given ..., when ..., then ...

## Test cases

- [ ] TC-Fxx-01 (editmode / replay / device)

## Ready check

- [ ] Goal and scope are clear.
- [ ] Acceptance criteria are verifiable; thresholds (cm, s, fps) are set. No code generation for an AC that is still TBD (DEC-026).
- [ ] Dependencies are clarified (headset/lab slot, recordings, risk tests done).
- [ ] The task fits into one Monday/Tuesday session or is split.

## Definition of Done

- [ ] All acceptance criteria are fulfilled.
- [ ] Tests were written from the ACs before the code; every AC has a test (`F<nn>_AC<n>_...` or device test).
- [ ] All EditMode tests pass (`run-tests.bat`).
- [ ] The feature was run on the Magic Leap 2; the result is logged as a test report in the vault.
- [ ] No Magic Leap API calls were added to `Assets/Scripts/Core/`.
- [ ] Unity 6000.3.28f1 and OpenXR <= 1.16 unchanged (or the change is a vault decision).
- [ ] Architecture or setup changes are documented (README / vault decision note).
- [ ] No credentials, SDK files, builds, photos or recordings of people are committed.
- [ ] The implementation was functionally verified by us (in the Editor or on the headset).
- [ ] Commits follow Conventional Commits and reference this issue.
- [ ] The pull request is merged into `development`.
