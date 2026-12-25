---
run: run-physical-device-auth-pki-a8eb60-006
work_item: yubikey-attestation-verifier
intent: csr-certificate-issuance
generated: 2026-12-23T18:58:59Z
mode: validate
---

# Implementation Walkthrough: Verify YubiKey attestation

## Summary

`IYubiKeyAttestationVerifier.Verify` takes the attestation certificate, the YubiKey's own certificate and a public key. It returns the device details, or the reason for refusing. Nothing calls it yet; attestation-in-csr-issuance will.

## Deviations from Plan

- None in behavior. The plan first gave the real sample's firmware as 4.3.5. That was a misreading of its bytes; it is 5.4.3.

## UAT

Nothing new is visible. Sign a pasted CSR, and check that pasting other text is still refused, because the code that reads CSRs moved.
