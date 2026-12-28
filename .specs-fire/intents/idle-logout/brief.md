---
id: idle-logout
title: Log out idle users
status: completed
created: 2026-12-27T22:38:22Z
completed_at: 2026-12-28T20:55:43.995Z
---

# Intent: Log out idle users

GitHub issue: https://github.com/TheFlyingArcher/notary/issues/107

## Goal

After a configurable idle period, ask the user whether they are still active and log them out if they say no or do not answer in time.

## Users

Signed-in Notary users, who may hold roles that can operate certificate authorities.

## Problem

A session left open is a security risk: the sign-in cookie can last for days.

## Success Criteria

- The user is prompted after the idle period to continue or log out
- "Yes" closes the dialog and resets the idle timer
- "Log Out" and countdown expiry log the user out and land on the home page
- The dialog can be dismissed only by "Yes", "Log Out" or countdown expiry
- The idle period and countdown are configurable; the application does not start when either is out of range
- A stale session is refused by the server, even if the browser never ran its timer

## Constraints

- Idle period: at least 2 minutes, at most 1 hour or the Auth0 ID token lifetime, whichever is shorter (default 5 minutes)
- Countdown: more than 30 seconds and at most 5 minutes (default 60 seconds)
- Activity is real input: clicks, key presses, scrolling, touch and page navigation. Bare mouse movement does not count
- Never log or expose tokens

## Notes

Decisions taken with the user while capturing:

- Activity is any real input, not only certificate and CA operations.
- The server also enforces the limit, not only the browser.
- The 1 hour cap is checked at startup; the ID token lifetime cap is applied after sign-in, because it is not known at startup.

Assumptions to confirm during design:

- Activity in any tab keeps every tab alive, since logging out clears the cookie for all of them.
- If the ID token lifetime is under 2 minutes, the 2 minute floor wins.
