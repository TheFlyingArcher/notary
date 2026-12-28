---
run: run-specsmd-fire-builder-3f3575-001
work_item: idle-timeout-settings
intent: idle-logout
generated: 2026-12-27T22:42:07Z
mode: confirm
---

# Implementation Walkthrough: Idle timeout settings and startup validation

## Summary

Adds the two settings for idle logout (issue 107) and refuses to start when they are out of range. Nothing logs a user
out yet; work items 2 and 3 use these values.

## Structure Overview

`NotaryConfigurationBinder` fills `NotaryConfiguration.Session`, and `NotaryConfiguration.Validate()`, already
called by the web app at startup, checks it.

## Decisions Made

| Decision | Choice | Rationale |
|----------|--------|-----------|
| Countdown minimum | 31 seconds | Issue 107 says greater than 30 |
| Token shorter than 2 minutes | 2 minute floor wins | Issue 107 sets a minimum idle period |
| Text in a numeric setting | Fail startup | A typo must not silently fall back to the default |

## Deviations from Plan

None

## Dependencies Added

None in the application.

## How to Verify (in Visual Studio)

1. Start the app unchanged: it starts as before.
2. In user secrets for `Notary.Web`, set `NOTARY_IDLE_TIMEOUT_MINUTES` to `1` and start: it stops, naming the setting.
3. Set it to `2` and set `NOTARY_IDLE_PROMPT_SECONDS` to `30`: it stops, naming the countdown setting.
4. Set the countdown to `31`: it starts. Remove both secrets afterwards.

## Test Coverage

- 1025 tests pass. New settings class fully covered.

## Developer Notes

`GetEffectiveIdleTimeout` has no caller until work item 2, which must capture the ID token lifetime at sign-in.
