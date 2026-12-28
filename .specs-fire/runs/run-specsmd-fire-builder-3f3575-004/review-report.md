---
run: run-specsmd-fire-builder-3f3575-004
work_item: idle-logout-docs-uat
intent: idle-logout
---

# Code Review: docs, deploy and launch settings

## Auto-fixed

- Removed an irrelevant sentence about passwords from `docs/idle-logout.md`.

## Notes

- `src/web/Properties/launchSettings.json` also holds `NOTARY_IDLE_*` values in the everyday `https` profile, added
  outside this run. They were left as they are; with them, that profile no longer behaves like the defaults.

## Suggestions Requiring Approval

None.
