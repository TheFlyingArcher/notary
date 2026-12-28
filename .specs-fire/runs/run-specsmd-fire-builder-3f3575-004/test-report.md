---
run: run-specsmd-fire-builder-3f3575-004
work_item: idle-logout-docs-uat
intent: idle-logout
---

# Test Report: docs, deploy and launch settings

- `dotnet build src/Notary.sln`: 0 errors
- `dotnet test src/test/`: 1046 passed, 0 failed
- `node --test src/test/js/*.test.mjs`: 19 passed, 0 failed
- `docker compose config` with placeholder values: both settings resolve to their defaults
- Both `launchSettings.json` files parse
- No code changed, so no tests were added

Not run: the new launch profiles themselves.

## Acceptance Criteria

| Criterion | Result |
|-----------|--------|
| Docs describe both settings and their limits | Met |
| Deploy files pass the settings through | Met (compose config) |
| AppHost can be run with short values | Added; not launched |
| Auth0 lifetime, logout redirect and session settings documented | Met from Auth0's docs; tenant values not checked |
| UAT checklist covers issue 107 | Met |

## UAT so far

Reported by the user after item 3: login and logout, automatic logout and resuming a session work. The Auth0 logout
URL had been misconfigured and was corrected.
