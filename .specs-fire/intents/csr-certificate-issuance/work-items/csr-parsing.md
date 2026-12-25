---
id: csr-parsing
title: Parse and validate a CSR
intent: csr-certificate-issuance
complexity: medium
mode: confirm
status: completed
depends_on:
  - upn-san-encoding
created: 2026-12-22T00:00:00Z
run_id: run-physical-device-auth-pki-a8eb60-002
completed_at: 2026-12-23T01:09:58.662Z
---

# Work Item: Parse and validate a CSR

## Description

Read an uploaded PKCS #10 request, check that it is safe to use, and return its public key details and requested names. Issues nothing.

## Acceptance Criteria

- [ ] Accepts PEM ("CERTIFICATE REQUEST" and "NEW CERTIFICATE REQUEST") and DER, up to 64 KB
- [ ] A CSR whose signature does not verify against its own public key is rejected
- [ ] Accepts RSA of 2048 bits and above and P-256, P-384 and P-521; the curve is identified by its named-curve OID, so secp256k1, brainpool and explicit parameters are rejected
- [ ] A CSR requesting basicConstraints CA=true is rejected with a message saying only leaf certificates are issued
- [ ] Returns the subject, the supported alternative names including UPN, the KeySpec and the SHA-256 fingerprint of the public key
- [ ] Names or extensions Notary cannot represent are listed as ignored rather than dropped silently
- [ ] Empty, truncated, oversized, random and private-key input returns an Invalid Result and never throws; the submitted content is not logged
- [ ] Tests generate their CSRs in-test, plus one OpenSSL-made CSR as a fixture (no private key committed)

## Technical Notes

BouncyCastle `Pkcs10CertificationRequest`. Return a positional record such as `CsrDetails` in core; keep the parser in the service library. Fix the curve check in `KeySpecs.FromKey` itself so every caller benefits; confirm existing CA keys, including any stored with explicit parameters before the named-curve-ec-keys work, still load as issuers. A CSR with no subject is valid: the form supplies one.

## Dependencies

- upn-san-encoding
