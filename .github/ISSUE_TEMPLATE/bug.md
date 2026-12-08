---
name: Bug
about: A failed check (test, device test or DoD check matrix row)
title: "BUG### <AC or rule ID> <short text>"
labels: [bug]
assignees: []
---

## Where

- Feature / requirement: [F01-AC2 / NFR-01 #3 / DoD rule]
- View: [kid view / expert view / both]
- Found by: [test name / TC-Fxx-yy / DoD check matrix row]
- Build or commit: [short SHA]

## Steps to reproduce

1. 

## Expected

[The AC's "Then", or the target value]

## Actual

[What happened; measured value; screenshot or headset capture without people]

## Severity

- [ ] High: blocks a demo feature or an NFR target
- [ ] Medium: wrong result with a workaround
- [ ] Low: cosmetic

## Definition of Done

- [ ] A test that reproduces the bug was added first and failed.
- [ ] The fix makes that test pass; all other tests still pass (`run-tests.bat`).
- [ ] The original check (device test / matrix row) was run again and passes.
- [ ] Both team members checked the fix; the pull request is merged into `development`.
