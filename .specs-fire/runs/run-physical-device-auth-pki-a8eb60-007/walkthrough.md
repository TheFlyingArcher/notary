---
run: run-physical-device-auth-pki-a8eb60-007
work_item: attestation-in-csr-issuance
intent: csr-certificate-issuance
generated: 2026-12-23T19:32:14Z
mode: confirm
---

# Implementation Walkthrough: Use attestation when signing a CSR

## Summary

Sign a CSR has an optional section for a YubiKey's attestation. If it is filled in, it must pass before a certificate is issued. The verified details are stored with the certificate and shown on its detail page.

## Deviations from Plan

- None.

## UAT

1. Sign a pasted CSR with both boxes empty: it works as before, and the detail page has no YubiKey card.
2. Paste random text into one box and submit: it is refused and nothing is issued.
3. Paste the real published pair from `YubiKeyAttestationVerifierTest.cs`: it is refused as being for a different key.
4. With a real YubiKey, once available: an attestation passes, and its details appear on the detail page.
