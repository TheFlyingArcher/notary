---
id: attestation-in-csr-issuance
title: Use attestation when signing a CSR
intent: csr-certificate-issuance
complexity: medium
mode: confirm
status: completed
depends_on:
  - sign-csr-page
  - yubikey-attestation-verifier
created: 2026-12-22T00:00:00Z
run_id: run-physical-device-auth-pki-a8eb60-007
completed_at: 2026-12-23T19:32:19.039Z
---

# Work Item: Use attestation when signing a CSR

## Description

Let the user add attestation certificates on the Sign a CSR page, and record the verified result with the certificate.

## Acceptance Criteria

- [ ] Attestation is optional; without it, issuance works and nothing claims the key is in hardware
- [ ] If one is supplied and fails verification, nothing is issued and the reason is shown
- [ ] The server verifies it again when issuing
- [ ] The verified serial, firmware, slot and policies are stored with the certificate and shown on its detail page
- [ ] Certificates without attestation data load unchanged

## Technical Notes

Accepts the slot attestation certificate and the device's f9 certificate. Add an optional sub-document to `CertificateModel` and its AutoMapper map; no migration. The device serial is not written into the issued certificate.

## Dependencies

- sign-csr-page
- yubikey-attestation-verifier
