---
id: server-idle-enforcement
title: Server-side idle enforcement
intent: idle-logout
complexity: high
mode: validate
status: completed
depends_on:
  - idle-timeout-settings
created: 2026-12-27T22:38:22Z
run_id: run-specsmd-fire-builder-3f3575-002
completed_at: 2026-12-28T02:21:06.649Z
---

# Work Item: Server-side idle enforcement

## Description

Record last activity with the sign-in session and reject a cookie that has been idle longer than the idle period plus countdown. The browser reports activity over HTTP, because Blazor Server activity travels over SignalR and does not renew the cookie.

## Acceptance Criteria

- [ ] A request with a stale cookie is treated as signed out
- [ ] Reported activity renews the session
- [ ] The ID token lifetime is captured at sign-in and caps the idle period
- [ ] The activity endpoint requires a signed-in user and is safe against cross-site requests
- [ ] Unit tests cover fresh, stale and renewed sessions

## Technical Notes

Needs a design document before the plan.

## Dependencies

- idle-timeout-settings
