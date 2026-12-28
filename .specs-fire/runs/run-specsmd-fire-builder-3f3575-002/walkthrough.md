---
run: run-specsmd-fire-builder-3f3575-002
work_item: server-idle-enforcement
intent: idle-logout
---

# Walkthrough: Server-side idle enforcement

The server now stops honouring a sign-in that has been idle for the idle period, plus the countdown, plus 60 seconds.

## How it works

1. At sign-in the user gets a random session id and the ID token lifetime as claims
   (`SessionCookieEvents.OnTokenValidated`), and the cookie records the time.
2. The browser will report activity to `POST /api/session/activity` with header `X-Notary-Activity: 1`
   (`SessionController`). Nothing calls it yet.
3. Each request checks the cookie (`SessionCookieEvents`) against `SessionActivityRegistry`.
4. A refused page load signs out of Auth0 too (`SessionEnforcement.UseRejectedSessionLogout`).
5. Open pages lose access through `WebNotaryUserContext`, which reports no user.
6. Log Out ends the session for every tab holding it.

## Decisions

- The last activity is kept both in the cookie (survives a restart) and in memory (open pages can see it). This
  assumes one web instance.
- `SessionEnforcement.cs` was added beyond the plan, so that `Program.cs` and the temporary test host share one wiring.

## Verify

See "For UAT in Visual Studio" in `test-report.md`.

## Before release

Ship with the next work item (the dialog and activity reporting) in one pull request.
