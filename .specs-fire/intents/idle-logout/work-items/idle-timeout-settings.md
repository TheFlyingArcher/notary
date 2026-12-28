---
id: idle-timeout-settings
title: Idle timeout settings and startup validation
intent: idle-logout
complexity: medium
mode: confirm
status: completed
depends_on: []
created: 2026-12-27T22:38:22Z
run_id: run-specsmd-fire-builder-3f3575-001
completed_at: 2026-12-27T22:42:07.559Z
---

# Work Item: Idle timeout settings and startup validation

## Description

Add the idle period and countdown length to NotaryConfiguration, validate them at startup, and provide the effective idle period once the ID token lifetime is known.

## Acceptance Criteria

- [ ] NOTARY_IDLE_TIMEOUT_MINUTES (default 5) and NOTARY_IDLE_PROMPT_SECONDS (default 60) are read from configuration
- [ ] Startup fails, naming the setting, when the idle period is under 2 or over 60 minutes
- [ ] Startup fails when the countdown is 30 seconds or less, or over 300 seconds
- [ ] Startup fails when either value is not a whole number
- [ ] The effective idle period is the shorter of the configured period and the ID token lifetime, never under 2 minutes
- [ ] Unit tests cover every boundary

## Technical Notes

NotaryConfigurationBinder only assigns strings today.

## Dependencies

(none)
