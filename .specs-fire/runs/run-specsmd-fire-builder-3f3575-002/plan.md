---
run: run-specsmd-fire-builder-3f3575-002
work_item: server-idle-enforcement
intent: idle-logout
mode: validate
checkpoint: plan
approved_at: 2026-12-27
---

# Implementation Plan: Server-side idle enforcement

## Approach

Build the decisions in `core`, where they can be unit tested, and keep the web files to wiring.

1. **Core and tests.** `SessionPolicy` computes a session's allowed silence: effective idle period (item 1, capped by
   the ID token lifetime) + countdown + 60 s grace. `SessionActivityRegistry` keeps each session's latest activity and
   the sessions ended by Log Out. It takes the newer of the cookie's time and its own, never revives an ended session,
   and calls an unknown session stale.
2. **Sign-in.** `OnTokenValidated` (set through the SDK's `OpenIdConnectEvents`) adds a session id and the ID token
   lifetime as claims. The cookie's `OnSigningIn` stamps the first activity time.
3. **Every request.** After the SDK's own `OnValidatePrincipal`, check the session. Stale, ended or missing a session
   id: reject the principal and flag the request. Otherwise record the cookie's time in the registry, which also
   refills it after a restart.
4. **Stale page load.** Middleware after `UseAuthentication` and before `UseAuthorization`: a flagged `GET` that
   accepts `text/html` signs out of Auth0 and the cookie and lands on `/`. Other flagged requests are simply anonymous.
5. **Activity endpoint.** Check the header and the signed-in user by hand (no `[Authorize]`, which would redirect to
   Auth0), stamp the ticket, sign in again with fresh cookie dates, touch the registry.
6. **Circuits.** `WebNotaryUserContext` returns no user when the registry says the session is stale or ended.
7. **Log Out.** Mark the session ended before signing out.

## Files to Create

| File | Purpose |
|------|---------|
| `src/library/core/Session/SessionPolicy.cs` | Allowed silence and stale decision, on `TimeProvider` |
| `src/library/core/Session/SessionActivityRegistry.cs` | Thread-safe last activity and ended sessions |
| `src/library/core/Session/NotarySessionClaims.cs` | Claim types, ticket key, and reading them from a principal |
| `src/web/Services/SessionCookieEvents.cs` | Claims and first stamp at sign-in; check on each request |
| `src/web/Controllers/SessionController.cs` | `POST /api/session/activity` |
| `src/test/SessionPolicyTest.cs` | See Tests |
| `src/test/SessionActivityRegistryTest.cs` | See Tests |

## Files to Modify

| File | Changes |
|------|---------|
| `src/web/Program.cs` | Register policy and registry, chain the events, add the stale page-load middleware |
| `src/web/Services/WebNotaryUserContext.cs` | No user for a stale or ended session |
| `src/web/Controllers/AuthenticateController.cs` | End the session on Log Out |

## Tests

| Test File | Coverage |
|-----------|----------|
| `SessionPolicyTest.cs` | Fresh, stale, exactly at the deadline, token-lifetime cap, 2-minute floor |
| `SessionActivityRegistryTest.cs` | Renewed, newer of two times wins, ended stays ended, unknown is stale, refill after restart, pruning, claim reading |

The test project does not reference `web`. To check the web wiring without Auth0, a throwaway host in the scratchpad
(not committed) will reference the web project, sign in with a made-up user and drive the cookie check, the endpoint
(204, 400, 401, never a redirect) and the stale page load. The real Auth0 round trip is left to UAT.

## Technical Details

- Additions to the design: `NotarySessionClaims.cs`, and the registry drops entries older than the longest possible
  window (66 minutes) so it cannot grow without bound. Neither changes behaviour.
- The design's controller is kept, although the coding standards prefer Minimal APIs; the app already uses controllers.
- A stale tab that is already open gets "not authorized" on its next service call. The dialog that moves the user off
  the page is the next work item.
- Until that work item ships, nothing reports activity, so active users are logged out after about 7 minutes. Both
  belong in one pull request.

## Based on Design Doc

Reference: `.specs-fire/intents/idle-logout/work-items/server-idle-enforcement-design.md`

---
*Plan approved at checkpoint. Execution follows.*
