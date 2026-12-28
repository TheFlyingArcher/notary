---
id: idle-logout-docs-uat
title: Idle logout docs, deploy settings and UAT checklist
intent: idle-logout
complexity: low
mode: autopilot
status: completed
depends_on:
  - idle-prompt-dialog
created: 2026-12-27T22:38:22Z
run_id: run-specsmd-fire-builder-3f3575-004
completed_at: 2026-12-28T20:55:43.969Z
---

# Work Item: Idle logout docs, deploy settings and UAT checklist

## Description

Document the settings, add them to the deploy files and launch profiles, record the Auth0 session research, and write the UAT checklist.

## Acceptance Criteria

- [ ] docs describe both settings and their limits
- [ ] deploy/.env.example and docker-compose.yml pass the settings through
- [ ] The Aspire AppHost can be run with short values for UAT
- [ ] Auth0 ID token lifetime, logout redirect and session expiry settings are documented
- [ ] A UAT checklist covers every acceptance criterion of issue 107

## Technical Notes

(none)

## Dependencies

- idle-prompt-dialog
