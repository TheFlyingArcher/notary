---
run: run-physical-device-auth-pki-a8eb60-002
work_item: csr-parsing
intent: csr-certificate-issuance
generated: 2026-12-23T02:00:00Z
status: passed
---

# Test Report: Parse and validate a CSR

## Summary

792 passed, 0 failed, 0 skipped (full suite, 40 new cases). Line coverage: `CsrParser` 90%, `KeySpecs` 100%, overall 79%. `Notary.Web` builds with no errors.

## Acceptance Criteria Validation

- ✅ **PEM (both labels) and DER, up to 64 KB**: also with surrounding text and UTF-8 or UTF-16 byte order marks
- ✅ **A signature that does not verify is rejected**: changed subject, and another person's public key
- ✅ **RSA from 2048 bits, P-256/384/521 by curve OID**: secp256k1, brainpoolP256r1, explicit parameters, RSA 1024 and 2047, exponent 3, PSS-only and Ed25519 are refused
- ✅ **CA=true is refused** with a message about end-entity certificates
- ✅ **Returns subject, names including UPN, key details and fingerprint**
- ✅ **What cannot carry over is listed**
- ✅ **Bad input is Invalid and never throws**: every truncation of a request, a change to each byte, random data, private keys, and nested ASN.1. The parser has no logger
- ✅ **CSRs made in-test plus one OpenSSL fixture**: no private key committed

## Not tested

- The upper RSA limit of 16384 bits
- A CSR made by a real YubiKey (part of the enrollment guide's UAT)
