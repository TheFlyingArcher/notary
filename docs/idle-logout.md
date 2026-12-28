# Idle logout

Notary can operate certificate authorities, so a signed-in session is not left open. After a period without activity
the user is asked whether they are still there, and is logged out if they say so or do not answer in time.

## Settings

| Variable | Default | Allowed | Meaning |
| --- | --- | --- | --- |
| `NOTARY_IDLE_TIMEOUT_MINUTES` | 5 | 2 to 60 | Minutes without activity before the prompt |
| `NOTARY_IDLE_PROMPT_SECONDS` | 60 | 31 to 300 | Seconds to answer the prompt |

Notary does not start when a value is outside its range or is not a whole number.

The idle period is also never longer than the lifetime of the Auth0 ID token. That is only known at sign-in, so it is
applied to each session then, and it never takes the period below 2 minutes.

## Behaviour

- **Activity** is a click, key press, scroll, touch or page load, in any tab. Moving the mouse does not count.
- **The prompt** closes only on "Yes", "Log Out" or when the countdown ends. Input behind it is ignored.
- **All tabs** share one timer. "Yes" closes the prompt in each, and logging out takes them all.
- **Sleep:** a computer woken after the deadline logs out at once.
- **The server** enforces the limit too. A session quiet for the idle period, the countdown and 60 more seconds is
  refused, whether or not the browser ran its timer. The extra minute allows for activity being reported at most every
  30 seconds. Reloading a refused session also signs out of Auth0.

## Notes for operators

- Everyone who is signed in when this is first deployed has to sign in again.
- Ended sessions are held in memory, which assumes a single web instance (true of the Pi).
- Session ids and tokens are not logged.

## How it works

| Part | Does |
| --- | --- |
| `wwwroot/js/idle-core.js` | Decides when to prompt and when time is up |
| `wwwroot/js/idle-monitor.js`, `Shared/IdleMonitor.razor` | Watches input, reports it, shows the prompt, logs out |
| `POST /api/session/activity` | Records activity. Needs a signed-in user and the header `X-Notary-Activity: 1` |
| `Services/SessionCookieEvents.cs`, `Session/` in `core` | Refuses idle or logged-out sessions |

Tests: `dotnet test src/test/` and `node --test src/test/js/*.test.mjs`.

## Auth0 research

Read from Auth0's documentation on 2026-12-28. Your tenants' actual values have not been checked.

- **ID token lifetime.** The default is 36000 seconds (10 hours), set per application under *ID Token Expiration*
  (Applications, your application, ID Token section). At the default, Notary's 60-minute maximum is what applies.
  ([Update ID token lifetime](https://auth0.com/docs/secure/tokens/id-tokens/update-id-token-lifetime))
- **Logout redirect.** Notary returns to the home page, and Auth0 allows that only if the address is in the
  application's *Allowed Logout URLs*, for example `https://localhost:17244/` (development) or
  `https://notary.unionsquared.lan/` (production). See [Auth0 tenants](ci-cd.md#auth0-tenants).
  ([Redirect users after logout](https://auth0.com/docs/authenticate/login/logout/redirect-users-after-logout))
- **Auth0's own automatic logout.** Tenant Settings, Advanced, *Session Expiration* holds idle and maximum session
  lifetimes. Self-service plans cap the idle lifetime at 3 days and the maximum at 30 days; the documentation pages
  read do not state the defaults. The idle timer is reset only by contact with Auth0, not by use of Notary, and we
  infer that its expiry does not clear Notary's cookie. It cannot prompt the user. It therefore does not replace
  this feature, and no tenant change is needed for it.
  ([Configure session lifetime](https://auth0.com/docs/manage-users/sessions/configure-session-lifetime-settings))

## UAT checklist (issue #107)

Use the `https (short idle)` launch profile, in `Notary.AppHost` or `src/web`: 2 minutes idle, 31 seconds to answer.

**Prompt and buttons**

- [ ] Leave the app alone for 2 minutes: the prompt appears and counts down (requirement 3).
- [ ] Moving only the mouse does not stop it appearing.
- [ ] Press Escape and click outside the prompt: it stays (requirement 12).
- [ ] "Yes" closes it, and it returns 2 minutes later (requirement 4).
- [ ] "Log Out" lands on the home page, signed out (requirement 5).
- [ ] Letting the countdown end does the same (requirement 6).
- [ ] After logging out, "Log In" asks for credentials.
- [ ] Open a dialog such as Download and wait: the prompt sits above it and its buttons work.

**What counts as activity (requirement 7)**

- [ ] Keep working for 5 minutes, navigating, downloading a certificate, and creating or revoking one: no prompt.
- [ ] Typing, scrolling and, on a touch device, tapping each keep the session alive.

**Tabs, sleep and the server**

- [ ] With two tabs, "Yes" in one closes both prompts.
- [ ] "Log Out" from the menu in one tab logs the other out.
- [ ] Sleep the computer for 5 minutes: it is logged out on waking.
- [ ] Sign in, close the browser for 5 minutes, reopen the page: you are signed out.

**Configuration (requirements 1, 2, 8 to 11)**

- [ ] `NOTARY_IDLE_TIMEOUT_MINUTES` of `1`, `61` and `abc` each stop startup, naming the setting.
- [ ] `NOTARY_IDLE_PROMPT_SECONDS` of `30` and `301` each stop startup.
- [ ] Without either variable, the prompt appears after 5 minutes with 60 seconds to answer.
- [ ] In the development tenant set *ID Token Expiration* to 180, run with `NOTARY_IDLE_TIMEOUT_MINUTES=5`, sign in
      again: the prompt appears after 3 minutes. Restore the old value.

**Deployment**

- [ ] `docker compose config` on the Pi shows both variables.
- [ ] After deploying, sign-in, the prompt and logout work at `https://notary.unionsquared.lan`.
