---
run: run-physical-device-auth-pki-a8eb60-003
work_item: certificates-without-stored-key
intent: csr-certificate-issuance
---

# Code Review: Support certificates with no stored private key

Manual review. `dotnet format whitespace` reports no changes needed.

## Fixed during the run

- The page renders while loading, so the "held outside Notary" note would have flashed on every certificate. The view model now assumes a stored key until the certificate is loaded.
- The missing-key warning said the certificate was still valid, which is wrong for an expired or revoked one.
- With a missing key, the detail page's download dialog no longer offers the PFX, which could only fail.

## Known limit

The certificate lists do not look up each key, so for a missing key their download dialog still offers the PFX, and choosing it fails as it does today.
