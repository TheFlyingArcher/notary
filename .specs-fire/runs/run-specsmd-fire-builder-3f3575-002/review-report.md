---
run: run-specsmd-fire-builder-3f3575-002
work_item: server-idle-enforcement
intent: idle-logout
---

# Code Review: Server-side idle enforcement

## Auto-fixed

- `SessionActivityRegistry`: replaced fully qualified `Interlocked` calls with a `using`.

## Checked

- Signing in again from the activity endpoint replaces any sliding renewal of the same response.
- An activity report that races Log Out can re-issue a cookie, but the ended session is still refused.
- Forgetting old registry entries changes no answer: they are stale under every configuration.
- The SDK's own cookie handlers still run first.
- No session ids or tokens are logged.

## Notes

- A refused page that is already open shows errors until it is reloaded; the next work item handles the browser side.
- Do not release without the next work item: active users would be logged out after about 7 minutes.
- `dotnet format` reports one spacing issue in `AuthenticateController.Login`, on a line this work did not change.

## Suggestions Requiring Approval

None.
