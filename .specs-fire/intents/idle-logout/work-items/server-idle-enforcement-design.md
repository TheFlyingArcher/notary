---
work_item: server-idle-enforcement
intent: idle-logout
created: 2026-12-27T22:50:00Z
mode: validate
checkpoint_1: approved
---

# Design: Server-side idle enforcement

## Summary

The server records when each signed-in session was last active and stops honouring it after the idle period plus the
countdown, whether or not the browser ran its timer.

## What the code does today

Checked against Auth0.AspNetCore.Authentication 1.7.1 with this app's registration:

- The sign-in cookie lasts 14 days and slides. SameSite is Lax.
- The SDK already sets the cookie's `OnValidatePrincipal`, so ours must call it, not replace it.
- `iat` and `exp` are removed from the user's claims, so the ID token lifetime must be read at sign-in.
- A Blazor circuit keeps the user it started with. Rejecting the cookie later does not sign an open page out.

## Scope

**In scope:** recording activity, rejecting stale sessions on requests and in open circuits, ending the Auth0 session
when a stale one is rejected, and the endpoint the browser reports activity to.

**Out of scope:** the browser tracking and dialog (next work item), and signing out of a social provider behind Auth0.

## Key Decisions

| # | Decision | Choice | Rationale |
|---|----------|--------|-----------|
| 1 | Where last activity lives | In the encrypted auth cookie, mirrored in an in-memory registry | The cookie survives restarts. An open circuit cannot see a renewed cookie, so it needs the registry |
| 2 | What counts as activity to the server | Only sign-in and the activity endpoint | A circuit reconnecting by itself must not keep a session alive |
| 3 | Stale deadline | last activity + idle period + countdown + 60 s grace | The browser reports at most every 30 s, so the server can lag it. The browser enforces the exact time |
| 4 | Rejecting a stale page load | Sign out of the cookie **and Auth0**, land on the home page | Otherwise "Log In" silently signs the user back in from Auth0's own session |
| 5 | Open circuits | A stale or logged-out session has no user in `WebNotaryUserContext`, so every service operation is denied | Protects CA operations even if the browser script never runs |
| 6 | Cross-site protection on the endpoint | Require the header `X-Notary-Activity` | SameSite is not enough: other `*.unionsquared.lan` hosts count as same-site. A custom header needs a CORS preflight, and no CORS is allowed |
| 7 | Sessions from before this release | Treated as stale | Fails closed; everyone signs in once more |
| 8 | Session the registry does not know, asked from a circuit | Treated as stale | Fails closed |

## Domain Model

- **Session**: a random id and the ID token lifetime, added as claims at sign-in; last activity, kept in the cookie
  ticket's properties and in the registry; ended flag, set by Log Out.

## Technical Approach

```text
 Browser ── POST /api/session/activity ──> SessionController ──> renews cookie + registry.Touch
    │
    ├── any request ──> cookie OnValidatePrincipal ──> SessionPolicy.IsStale? ──> reject principal
    │                                                                         └─> page load: Auth0 logout
    └── SignalR circuit ──> service call ──> WebNotaryUserContext ──> registry: stale? ──> no user (denied)
```

### API

- `POST /api/session/activity`, header `X-Notary-Activity: 1`
  - `204`: activity recorded
  - `400`: header missing
  - `401`: not signed in, or stale (never a redirect to Auth0)

`GET /Authenticate/Logout` additionally marks the session ended, so other open tabs lose access too.

## Affected Files

| File | Action | Purpose |
|------|--------|---------|
| `src/library/core/Session/SessionPolicy.cs` | Create | Deadline and stale decision, on `TimeProvider` |
| `src/library/core/Session/SessionActivityRegistry.cs` | Create | Thread-safe last activity and ended sessions |
| `src/web/Services/SessionCookieEvents.cs` | Create | Claims and first stamp at sign-in; check on each request |
| `src/web/Controllers/SessionController.cs` | Create | The activity endpoint |
| `src/web/Program.cs` | Modify | Registration, cookie events, stale page-load logout |
| `src/web/Services/WebNotaryUserContext.cs` | Modify | No user for a stale session |
| `src/web/Controllers/AuthenticateController.cs` | Modify | End the session on logout |
| `src/test/SessionPolicyTest.cs`, `SessionActivityRegistryTest.cs` | Create | Fresh, stale, renewed, ended, unknown, restart |

The decisions that can be tested live in `core`; the test project does not reference the web project, so the web
files stay thin and are checked by UAT.

## Security Considerations

- **Stolen cookie:** its holder can keep it alive by calling the endpoint. This limits idle sessions, not theft.
- **Logging:** session ids and tokens are not logged.

## Risks & Mitigations

| Risk | Impact | Mitigation |
|------|--------|------------|
| This item alone logs active users out after about 7 minutes, since nothing reports activity yet | High | Release it in the same pull request as the dialog work item |
| Replacing the SDK's cookie or OpenID events | High | Call the existing handlers; set OpenID events through the SDK's own option |
| A restart empties the registry, forgetting ended sessions | Low | A restart also drops every circuit, and Log Out deletes the cookie |
| Registry assumes one web instance | Low | True of the Pi deployment; a second instance would need a shared store |

## Implementation Checklist

- [ ] `SessionPolicy` and `SessionActivityRegistry` with tests
- [ ] Capture the ID token lifetime and session id at sign-in
- [ ] Reject stale cookies, keeping the SDK's handler
- [ ] Log out of Auth0 on a stale page load
- [ ] Activity endpoint
- [ ] Deny service operations for stale or ended sessions
- [ ] End the session on Log Out

---
*Generated by specs.md - fabriqa.ai FIRE Flow | Checkpoint 1: approved*
