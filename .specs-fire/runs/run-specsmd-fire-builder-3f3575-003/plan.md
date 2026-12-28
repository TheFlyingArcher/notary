---
run: run-specsmd-fire-builder-3f3575-003
work_item: idle-prompt-dialog
intent: idle-logout
mode: confirm
checkpoint: plan
approved_at: 2026-12-28
---

# Implementation Plan: Idle prompt dialog and browser activity tracking

## Approach

**The browser script keeps time; Blazor only draws the prompt.** The script uses the wall clock and shares state
through `localStorage`, so it still logs out when the circuit is disconnected or the computer has slept.

- **Activity:** pointer down, key down, wheel, scroll, touch and page load. Mouse movement is ignored.
- **Order of checks:** every event and timer tick first checks the deadline. Past it, log out. While the prompt is
  up, input is ignored, so only "Yes", "Log Out" or expiry ends it.
- **Across tabs:** the last activity and the session id are stored. "Yes" or activity in one tab clears the prompt in
  the others. A reload of the same session past the deadline logs out instead of counting as activity.
- **Reporting:** `POST /api/session/activity` at most every 30 s, including a trailing report, and at once on "Yes".
  A `401` logs out.
- **Logout:** every case goes to `/Authenticate/Logout`, which lands on the home page. Other tabs follow.
- **Times:** the idle period is `GetEffectiveIdleTimeout` with the session's ID token lifetime, plus the countdown.
- **Prompt:** a `MudOverlay` above other dialogs, not a `MudDialog`, which closes on navigation (Back button). It has
  a focus trap, and no backdrop or Escape handling.

## Files to Create

| File | Purpose |
|------|---------|
| `src/web/wwwroot/js/idle-core.js` | The timing decisions, with clock and storage passed in |
| `src/web/wwwroot/js/idle-monitor.js` | Browser events, reporting, navigation, calls into Blazor |
| `src/web/Shared/IdleMonitor.razor` | Starts the script for a signed-in user and draws the prompt |
| `src/test/js/idle-core.test.mjs` | Tests for the timing decisions |

## Files to Modify

| File | Changes |
|------|---------|
| `src/web/Shared/MainLayout.razor` | Add `IdleMonitor` inside the authorized view |
| `src/web/Controllers/AuthenticateController.cs` | Remove `[Authorize]` from Logout |
| `.github/workflows/ci.yml` | Run `node --test` |

## Tests

| Test File | Coverage |
|-----------|----------|
| `idle-core.test.mjs` | Prompt and expiry times, input ignored while prompting, wake past the deadline, "Yes" from another tab, reload of the same and of a new session, report throttling |

Node's built-in test runner is used, so no packages are added. `dotnet test` does not run these.

A temporary host in the scratchpad (not committed) will serve the real component and scripts to the built-in browser
with a made-up user, to check the prompt, its buttons, both tabs and expiry. A real Auth0 sign-in is left to UAT.

## Technical Details

- **Security change:** Logout currently requires a signed-in user, so a second tab logging out after the cookie is
  gone would be sent to Auth0's login page. Without `[Authorize]`, an anonymous call only signs out and goes home.
  Another site could already trigger a signed-in logout with this `GET`, so this opens no new exposure.
- A hidden tab's timers can run up to a minute late. It checks again when shown, and the server refuses it anyway.

---
*Plan approved at checkpoint. Execution follows.*
