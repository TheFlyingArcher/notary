---
id: run-specsmd-fire-builder-3f3575-003
scope: single
work_items:
  - id: idle-prompt-dialog
    intent: idle-logout
    mode: confirm
    status: completed
    current_phase: review
    checkpoint_state: approved
    current_checkpoint: plan
current_item: null
status: completed
started: 2026-12-28T20:13:58.539Z
completed: 2026-12-28T20:25:25.916Z
---

# Run: run-specsmd-fire-builder-3f3575-003

## Scope
single (1 work item)

## Work Items
1. **idle-prompt-dialog** (confirm) — completed


## Current Item
(all completed)

## Files Created
- `src/web/wwwroot/js/idle-core.js`: Idle timing decisions
- `src/web/wwwroot/js/idle-monitor.js`: Activity tracking, reporting and logout
- `src/web/Shared/IdleMonitor.razor`: Starts the script and draws the prompt
- `src/test/js/idle-core.test.mjs`: Timing tests

## Files Modified
- `src/web/Shared/MainLayout.razor`: Add IdleMonitor
- `src/web/Controllers/AuthenticateController.cs`: Logout open to anonymous callers
- `.github/workflows/ci.yml`: Run the script tests

## Decisions
(none)


## Summary

- Work items completed: 1
- Files created: 4
- Files modified: 3
- Tests added: 19
- Coverage: 100%
- Completed: 2026-12-28T20:25:25.916Z
