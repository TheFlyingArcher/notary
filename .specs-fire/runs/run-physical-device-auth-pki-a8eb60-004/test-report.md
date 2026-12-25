---
run: run-physical-device-auth-pki-a8eb60-004
work_item: csr-issuance-service
intent: csr-certificate-issuance
generated: 2026-12-23T17:16:01Z
status: passed
---

# Test Report: Issue a certificate from a CSR

## Summary

871 passed, 0 failed, 0 skipped (full suite, 47 new cases; coverage was not measured). `Notary.Web` builds with no errors.

## The gap in the old code

`IssuerStatusTest` was run before the fix. 10 of 12 cases failed, 9 of them because a certificate or CA was issued: under a CA that was revoked, on hold, expired, not yet valid, below a CA on hold or expired, or whose chain was broken. The tenth, an issuer that is not a CA, was refused only because of its dates; the test now uses dates that fit.

## Acceptance Criteria Validation

- ✅ **Exactly the CSR's public key**: encoded keys compared for P-256, P-384 and RSA 3072
- ✅ **No key created; no KeySlug**
- ✅ **Missing, revoked, expired or non-CA issuer rejected**
- ✅ **Usages from the profile, or from the caller for a Custom CA**
- ✅ **Strength, validity, AKI, SKI, CRL address and signature algorithm match normal issuance**: extensions compared with an ordinary certificate from the same CA
- ✅ **CSR parsed and verified again on the server**
- ✅ **A CA's own key refused**, including one stored with explicit curve parameters
- ✅ **Needs CertificateCreate**: authorization wiring test
- ✅ **Every rejection happens before anything is saved**: each refusal test counts keys and certificates
- ✅ **Existing issuance tests pass**: only their constructor call changed in this run

## OpenSSL

EC and RSA CSRs made with OpenSSL 3.5 were issued by EC and RSA CAs. All four pass `openssl verify -x509_strict -purpose sslclient`, and each matches its CSR's private key. This was a throwaway check, not kept in the suite.

## Not tested

- A CSR from a real YubiKey
- The running app
