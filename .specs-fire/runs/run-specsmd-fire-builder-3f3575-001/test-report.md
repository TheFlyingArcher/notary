---
run: run-specsmd-fire-builder-3f3575-001
work_item: idle-timeout-settings
intent: idle-logout
generated: 2026-12-27T22:42:07Z
status: passed
---

# Test Report: Idle timeout settings and startup validation

## Summary

- `dotnet build Notary.sln`: 0 errors (174 warnings in the solution's build output)
- `dotnet test test/`: 1025 passed, 0 failed, 0 skipped
- Coverage (line / branch): NotarySessionConfiguration 100% / 100%, NotaryConfigurationBinder 94% / 92%,
  NotaryConfiguration 72% / 94%

## Startup checks

The web app was run with a bad value and stopped as expected:

- `NOTARY_IDLE_TIMEOUT_MINUTES=1`: "NOTARY_IDLE_TIMEOUT_MINUTES is 1; it must be from 2 to 60."
- `NOTARY_IDLE_PROMPT_SECONDS=abc`: "NOTARY_IDLE_PROMPT_SECONDS is 'abc'; it must be a whole number."

## Acceptance Criteria Validation

- [x] Both settings are read from configuration, with defaults of 5 minutes and 60 seconds
- [x] Startup fails when the idle period is under 2 or over 60 minutes
- [x] Startup fails when the countdown is 30 seconds or less, or over 300 seconds
- [x] Startup fails when either value is not a whole number
- [x] Effective idle period is capped by the ID token lifetime, never under 2 minutes
- [x] Unit tests cover the boundaries
