---
id: yubikey-enrollment-guide
title: YubiKey enrollment guide and UAT
intent: csr-certificate-issuance
complexity: low
mode: autopilot
status: pending
depends_on:
  - attestation-in-csr-issuance
created: 2026-12-22T00:00:00Z
---

# Work Item: YubiKey enrollment guide and UAT

## Description

Document enrolling a YubiKey with Notary and using it for an mTLS login, written so it doubles as the UAT checklist.

## Acceptance Criteria

- [ ] Explains what the PIN, PUK and management key do, and has the reader change the defaults first
- [ ] Covers creating a P-256 User login CA, generating a key in slot 9a, making the CSR, attesting, signing in Notary and importing the certificate
- [ ] Shows a standalone nginx test site with ssl_verify_client and the CRL, separate from Notary's own site
- [ ] Shows that revoking the certificate blocks the login once nginx has the new CRL
- [ ] Includes an OpenSSL-only path for readers without a YubiKey, and a note on USB passthrough in Parallels
- [ ] Linked from the README
- [ ] Commands checked against current Yubico documentation; steps needing hardware are marked for the user to run

## Technical Notes

New `docs/yubikey-enrollment.md`. Commands to confirm against the installed version: `ykman piv keys generate`, `piv certificates request`, `piv keys attest`, `piv certificates import`. nginx does not download CRLs, needs PEM, and with `ssl_crl` needs a CRL for every CA in the chain, so the guide must cover conversion, refresh and reload. Active Directory logon is mentioned but not covered.

## Dependencies

- attestation-in-csr-issuance
