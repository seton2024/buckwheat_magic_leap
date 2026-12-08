## Linked issue

Closes #[issue-number]

Branch `<nnn>-<type>/<short_name>` -> `development`

## Change

[What changed, and why?]

## Validation

- ACs covered: [F01-AC1, F01-AC2, ...] - tests: [F01_AC1_..., ...]
- NFR targets / rules checked: [NFR-01 #4, Rules, ...]
- EditMode tests (`run-tests.bat`): [Total x / Passed x / Failed 0]
- Tested on headset: [yes / no] - test cases run: [TC-Fxx-yy, ...]
- Measured values: [fps, alignment error in cm, update time, ...]
- Evidence: [screenshot / vault test report]
- Not checked / partial: [...]

## Done checks - before merge

- [ ] Acceptance criteria covered by this PR are verified.
- [ ] Every AC covered by this PR has a test (EditMode / replay / device) and it passes.
- [ ] EditMode tests pass (`run-tests.bat` or Test Runner); no test was weakened, skipped or deleted to get green.
- [ ] Device test run and logged in the vault (or not applicable, with reason).
- [ ] Unity version and package versions unchanged (or decided in the vault).
- [ ] Both team members checked the change together.
- [ ] README and vault notes are up to date.
