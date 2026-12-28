---
run: run-specsmd-fire-builder-3f3575-004
work_item: idle-logout-docs-uat
intent: idle-logout
---

# Walkthrough: docs, deploy and launch settings

Start at [docs/idle-logout.md](../../../docs/idle-logout.md). It has the settings, how the feature behaves, the Auth0
findings and the UAT checklist for issue 107.

- Deployment: both variables are optional and default to 5 minutes and 60 seconds.
- UAT: choose `https (short idle)` in `Notary.AppHost` or `src/web`.
