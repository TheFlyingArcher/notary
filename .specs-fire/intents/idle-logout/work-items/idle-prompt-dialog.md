---
id: idle-prompt-dialog
title: Idle prompt dialog and browser activity tracking
intent: idle-logout
complexity: medium
mode: confirm
status: completed
depends_on:
  - idle-timeout-settings
  - server-idle-enforcement
created: 2026-12-27T22:38:22Z
run_id: run-specsmd-fire-builder-3f3575-003
completed_at: 2026-12-28T20:25:25.916Z
---

# Work Item: Idle prompt dialog and browser activity tracking

## Description

Track real input in the browser, share last activity across tabs, show the countdown dialog, and log out.

## Acceptance Criteria

- [ ] The dialog appears after the effective idle period with no real input in any tab
- [ ] "Yes" closes it and resets the timer in every tab
- [ ] "Log Out" and countdown expiry log out and land on the home page
- [ ] Backdrop click and Escape do not close it
- [ ] A tab that wakes from sleep past the deadline logs out at once
- [ ] Bare mouse movement does not reset the timer

## Technical Notes

(none)

## Dependencies

- idle-timeout-settings
- server-idle-enforcement
