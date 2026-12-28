---
run: run-specsmd-fire-builder-3f3575-001
work_item: idle-timeout-settings
intent: idle-logout
mode: confirm
checkpoint: plan
approved_at: 2026-12-27T22:39:31Z
---

# Implementation Plan: Idle timeout settings and startup validation

## Approach

Add a `Session` section to `NotaryConfiguration` that holds the two settings, checks their ranges and computes the
effective idle period. `Program.cs` already calls `config.Validate()` before building the host, so a bad value stops
startup with no change there. Nothing behaves differently at runtime until work items 2 and 3 use the settings.

| Setting | Default | Accepted |
|---------|---------|----------|
| `NOTARY_IDLE_TIMEOUT_MINUTES` | 5 | 2 to 60 |
| `NOTARY_IDLE_PROMPT_SECONDS` | 60 | 31 to 300 |

## Files to Create

| File | Purpose |
|------|---------|
| `src/library/core/Configuration/NotarySessionConfiguration.cs` | The two settings, their limits, `Validate()` and `GetEffectiveIdleTimeout(tokenLifetime)` |
| `src/test/NotarySessionConfigurationTest.cs` | Boundary and effective-period tests |

## Files to Modify

| File | Changes |
|------|---------|
| `src/library/core/Configuration/NotaryConfiguration.cs` | Add the `Session` property, copy it, validate it |
| `src/library/core/Configuration/NotaryConfigurationBinder.cs` | Bind the new section; parse whole numbers and fail, naming the setting, on anything else |
| `src/test/NotaryConfigurationBinderTest.cs` | Tests for binding the numbers and rejecting bad ones |

## Tests

| Test File | Coverage |
|-----------|----------|
| `src/test/NotarySessionConfigurationTest.cs` | Defaults; 1/2/60/61 minutes; 30/31/300/301 seconds; token lifetime longer, shorter, under 2 minutes, unknown |
| `src/test/NotaryConfigurationBinderTest.cs` | Valid numbers bind; missing or empty keeps the default; non-numeric and fractional values throw |

## Technical Details

- Effective idle period: `max(2 min, min(configured, ID token lifetime))`; an unknown or non-positive lifetime
  leaves the configured value. The 2 minute floor wins over a shorter token lifetime.
- "Greater than thirty seconds" in issue 107 is read as 31 seconds at minimum.
- Settings are validated even when Auth0 is not configured.

---
*Plan approved at checkpoint. Execution follows.*
