---
run: run-physical-device-auth-pki-a8eb60-003
work_item: certificates-without-stored-key
intent: csr-certificate-issuance
generated: 2026-12-23T16:05:00Z
mode: confirm
---

# Implementation Walkthrough: Support certificates with no stored private key

## Summary

An empty `KeySlug` now means the private key is held outside Notary. Such a certificate opens, downloads (without a PFX), lists, revokes and appears in the CRL. A certificate whose stored key has gone missing now opens with a warning instead of "not found".

## Decisions Made

| Decision | Choice | Rationale |
|----------|--------|-----------|
| Key details without a key record | Read from the certificate | Nothing extra to store |
| Dialog wording | "Notary does not hold this certificate's private key" | True for a key held elsewhere and for a missing one |

## Deviations from Plan

- `CertificateKeyReader` is in `core/Security`, beside `KeySpec`, not in the core root.
- The revocation test is in `CertificateRevokeServiceTest`, which already has the CRL setup.

## UAT

1. Open an existing certificate and a CA: no new message, and the key type and size show as before.
2. Download each: the certificate offers the PFX, the CA does not.
3. Download a certificate from the Certificates page and from a CA's issued list.

The messages for keys held elsewhere get their UAT with sign-csr-page.
