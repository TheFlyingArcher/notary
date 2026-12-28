---
run: run-specsmd-fire-builder-3f3575-003
work_item: idle-prompt-dialog
intent: idle-logout
---

# Test Report: Idle prompt dialog and browser activity tracking

## Results

- `dotnet test src/test/`: 1046 passed, 0 failed
- `node --test src/test/js/*.test.mjs`: 19 passed, 0 failed; `idle-core.js` 100% line and branch coverage
- `dotnet build src/Notary.sln`: 0 errors
- `idle-monitor.js` and `IdleMonitor.razor` have no automated tests

## Built-in browser, temporary host (not committed)

A scratchpad host served the app's real layout, scripts and controllers with a made-up user and a stand-in for Auth0,
with a 1 minute idle period (below the real minimum) and a 31 second countdown. Seen working:

- The prompt appears after the idle period, with mouse movement in between, and counts down
- Escape and a backdrop click leave it open
- "Yes" closes it in both of two tabs
- Expiry logs both tabs out to the home page
- "Log Out" on the prompt logs out; "Log Out" in the menu takes the other tab with it
- Activity reports return 204

Not tried: a real Auth0 sign-in, a sleeping computer, a dropped Blazor connection, a prompt over another open dialog,
touch input.

## Acceptance Criteria

| Criterion | Result |
|-----------|--------|
| Dialog appears after the idle period with no real input in any tab | Met (tests, browser) |
| "Yes" closes it and resets the timer in every tab | Met (tests, browser) |
| "Log Out" and expiry log out and land on the home page | Met (browser) |
| Backdrop click and Escape do not close it | Met (browser) |
| A tab that wakes from sleep past the deadline logs out at once | Met in the timing logic (tests); not tried with real sleep |
| Bare mouse movement does not reset the timer | Met (browser) |

## For UAT in Visual Studio

Run with `NOTARY_IDLE_TIMEOUT_MINUTES=2` and `NOTARY_IDLE_PROMPT_SECONDS=31`.

1. Sign in, then leave the mouse and keyboard alone for 2 minutes: the prompt appears.
2. Press Escape and click outside it: it stays. Click "Yes": it closes.
3. Keep working for 5 minutes: you stay signed in.
4. With two tabs, wait for the prompt and click "Yes" in one: both close.
5. Let it run out: you pass through Auth0 logout to the home page, and "Log In" asks for credentials.
6. Open a dialog (for example Download), wait for the prompt: it sits above and its buttons work.
7. Put the computer to sleep for 5 minutes: on waking you are logged out.
8. Stop the app while signed in and wait: the tab still logs out on time (the page cannot load until it restarts).
