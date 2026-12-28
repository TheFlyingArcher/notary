---
run: run-specsmd-fire-builder-3f3575-002
work_item: server-idle-enforcement
intent: idle-logout
---

# Test Report: Server-side idle enforcement

## Results

- `dotnet test src/test/`: 1046 passed, 0 failed, 0 skipped
- `dotnet build src/Notary.sln`: 0 errors
- Coverage (line / branch): `SessionPolicy` 100 / 100, `SessionActivityRegistry` 100 / 100,
  `NotarySessionClaims` 100 / 89
- The `web` changes have no coverage figure: the test project does not reference `web`

## Temporary web host (not committed)

A scratchpad host referenced `Notary.Web`, used the real Auth0 SDK registration (with a stand-in provider address)
and `AddSessionEnforcement`, and drove it over HTTP with a fake clock. 19 checks, 0 failures: endpoint 204, 400 and
401 with no redirect; cookie renewal; idle circuit denied; idle page load redirected to Auth0 logout with a return to
home; a cookie without session claims refused; Log Out ending a copied cookie and an open circuit.

It did not run the app's own `Program.cs`, a real Auth0 sign-in or a real Blazor circuit.

## Acceptance Criteria

| Criterion | Result |
|-----------|--------|
| A request with a stale cookie is treated as signed out | Met (host) |
| Reported activity renews the session | Met (tests, host) |
| The ID token lifetime is captured at sign-in and caps the idle period | Met (tests; capture through the SDK event, host) |
| The activity endpoint requires a signed-in user and is safe against cross-site requests | Met (host; header plus no CORS) |
| Unit tests cover fresh, stale and renewed sessions | Met |

## For UAT in Visual Studio

Run with `NOTARY_IDLE_TIMEOUT_MINUTES=2` and `NOTARY_IDLE_PROMPT_SECONDS=31` (stale after about 3.5 minutes).

1. Sign in. You will be asked to once even if you were already signed in.
2. Wait 4 minutes, then reload: you should pass through Auth0 logout and land on the home page, signed out.
3. Click Log In: Auth0 should ask for credentials again.
4. Sign in, leave a page open 4 minutes, then try an action without reloading: it should be refused.
5. Sign in in two tabs, Log Out in one, try an action in the other: it should be refused.
