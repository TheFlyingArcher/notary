---
run: run-specsmd-fire-builder-3f3575-003
work_item: idle-prompt-dialog
intent: idle-logout
---

# Code Review: Idle prompt dialog and browser activity tracking

## Auto-fixed

None.

## Checked

- The deadline is checked before any input counts, so the input that wakes a computer cannot renew a session.
- Logout is now anonymous. An anonymous call signs out and goes home; it exposes nothing a signed-in `GET` did not.
- The session id stored in `localStorage` is not a credential: it is useless without the cookie.
- The script stops with the component but keeps running when the circuit drops.
- A failed activity report is retried; a `401` logs out.

## Notes

- A hidden tab's timers can run late, up to about a minute. The server still refuses the session.
- `dotnet format` reports the same spacing issue in `AuthenticateController.Login` as before, on an unchanged line.

## Suggestions Requiring Approval

None.
