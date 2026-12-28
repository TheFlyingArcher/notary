---
id: run-specsmd-fire-builder-3f3575-002
scope: single
work_items:
  - id: server-idle-enforcement
    intent: idle-logout
    mode: validate
    status: completed
    current_phase: review
    checkpoint_state: approved
    current_checkpoint: plan
current_item: null
status: completed
started: 2026-12-28T02:13:03.539Z
completed: 2026-12-28T02:21:06.649Z
---

# Run: run-specsmd-fire-builder-3f3575-002

## Scope
single (1 work item)

## Work Items
1. **server-idle-enforcement** (validate) — completed


## Current Item
(all completed)

## Files Created
- `src/library/core/Session/SessionPolicy.cs`: Stale session decision
- `src/library/core/Session/SessionActivityRegistry.cs`: Last activity and ended sessions
- `src/library/core/Session/NotarySessionClaims.cs`: Session claims and ticket time
- `src/web/Services/SessionCookieEvents.cs`: Sign-in stamping and cookie validation
- `src/web/Services/SessionEnforcement.cs`: Registration and stale page-load logout
- `src/web/Controllers/SessionController.cs`: Activity endpoint
- `src/test/SessionPolicyTest.cs`: Policy tests
- `src/test/SessionActivityRegistryTest.cs`: Registry and claim tests

## Files Modified
- `src/web/Program.cs`: Register enforcement and middleware
- `src/web/Services/WebNotaryUserContext.cs`: No user for an idle or ended session
- `src/web/Controllers/AuthenticateController.cs`: End the session on logout

## Decisions
(none)


## Summary

- Work items completed: 1
- Files created: 8
- Files modified: 3
- Tests added: 21
- Coverage: 100%
- Completed: 2026-12-28T02:21:06.649Z
