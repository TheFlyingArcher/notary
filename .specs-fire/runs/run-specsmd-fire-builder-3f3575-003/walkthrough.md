---
run: run-specsmd-fire-builder-3f3575-003
work_item: idle-prompt-dialog
intent: idle-logout
---

# Walkthrough: Idle prompt dialog and browser activity tracking

A signed-in user who does nothing for the idle period is asked whether they are still there, and logged out if they
say so or do not answer in time.

## How it works

1. `IdleMonitor.razor`, in the signed-in layout, works out this session's idle period and starts the script.
2. `idle-monitor.js` listens for real input, shares the last activity between tabs through `localStorage`, reports it
   to `/api/session/activity`, and asks the component to show or hide the prompt.
3. `idle-core.js` holds the timing decisions and has the tests.
4. Every logout goes to `/Authenticate/Logout`, which no longer requires a signed-in user.

## Decisions

- The browser keeps the time, so logout does not depend on the Blazor connection.
- The prompt is a `MudOverlay`: a `MudDialog` would close on navigation.
- The script tests use Node's built-in runner; `dotnet test` does not run them.

## Verify

See "For UAT in Visual Studio" in `test-report.md`.
