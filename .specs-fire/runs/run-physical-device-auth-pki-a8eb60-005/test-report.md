---
run: run-physical-device-auth-pki-a8eb60-005
work_item: sign-csr-page
intent: csr-certificate-issuance
generated: 2026-12-23T18:03:03Z
status: passed
---

# Test Report: Sign a CSR page

## Summary

904 passed, 0 failed, 0 skipped (full suite, 33 new cases; coverage was not measured). `Notary.Web` builds with no errors.

The pages were also used in a browser. A throwaway host outside the repository ran the real pages and services with in-memory storage and a fake administrator. It did not use Auth0, MongoDB or the authorization interceptor, so those still need UAT.

## Acceptance Criteria Validation

- ✅ **Button beside the create buttons, enabled only with a CA selected**: seen with a CA; the disabled state was not tried
- ✅ **Upload or paste; errors on the page**: tried a good, damaged, oversized and empty CSR
- ✅ **Key type, security level and fingerprint read-only**
- ✅ **Names prefilled and editable; ignored parts listed**
- ✅ **Weak key reported before submitting**: Submit is disabled
- ✅ **Usages and validity as on Create Certificate**: tried a purpose CA and a Custom CA
- ✅ **Lands on the detail page, where it can be downloaded**: the dialog offers no PFX
- ⚠️ **Restricted to administrators and writers**: on the page and in the services (wiring tests); not tried in the browser
- ✅ **Verified in a running UI with an OpenSSL-made CSR**: in the throwaway host

## Also tried

- An expired CA shows its reason on both forms.
- Create Certificate on a Custom CA: missing key usage reported, empty alternative name refused, certificate issued.

## Found and fixed while testing

- The usage list offered certificate and CRL signing, which a CSR is always refused. They are now left out on this page.
- An empty UPN had lost its specific message.

## Not tested

- A CSR from a real YubiKey

## After UAT: an upload that never arrived

UAT failed with an unhandled `TimeoutException` when a CSR file was chosen: the browser sent no data for a minute.

- Making a browser withhold the file reproduced the same exception in the build under test. The page did not handle it.
- The page now stops waiting after 15 seconds, logs a warning and asks for the file again. In the same browser test the page kept working and read the file afterwards.
- A browser that fails to read the file is handled the same way.
- The full suite passes again (904). It does not cover this path, which was only checked in the browser.
- Why the browser sent nothing during UAT is **not known**. Repeated uploads of the UAT file worked in headless Edge over HTTP and HTTPS, with WebSockets and with long polling.

UAT result (2026-12-23): **passed with a pasted CSR**. File upload in the UAT browser is still an open problem. The browser console showed only an `unload` permissions-policy notice. None of the scripts Notary loads that were checked (Blazor, MudBlazor, the Font Awesome kit) contain an `unload` handler. An upload with a script debugger attached also worked in headless Edge.

**Correction (later on 2026-12-23):** a stalled upload still ends the session. The page shows its message after 15 seconds, but Blazor's own limit raises an unhandled `TimeoutException` on the circuit at 60 seconds. The earlier test stopped too soon to see it; a longer one reproduced it. Uploads also fail in a private window in the UAT browser. Both problems are tracked in https://github.com/TheFlyingArcher/notary/issues/104.
