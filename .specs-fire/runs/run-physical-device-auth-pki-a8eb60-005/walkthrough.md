---
run: run-physical-device-auth-pki-a8eb60-005
work_item: sign-csr-page
intent: csr-certificate-issuance
generated: 2026-12-23T18:03:03Z
mode: confirm
---

# Implementation Walkthrough: Sign a CSR page

## Summary

`/certificates/sign-csr` reads a CSR, shows what is in it, and issues a certificate from the selected CA. Create Certificate now shares its usages, expiration and alternative names parts.

## Deviations from Plan

- `ValidityField` is a third shared component.
- The usage and validity rules moved into `CreateCertificateViewModel`, not core. They are the page's existing rules, moved unchanged; the checks that matter are in the service.

## UAT

1. Select a CA on the Certificates page and choose "Sign a CSR".
2. Upload a CSR made with OpenSSL. Check the names, then submit. The detail page says the key is held outside Notary, and the download dialog offers no PFX.
3. Paste some other text and choose "Read CSR": it is refused with a reason.
4. With a P-384 or stronger CA, use a P-256 CSR: the page says the key is too weak and Submit is disabled.
5. Create an ordinary certificate: it works as before.
