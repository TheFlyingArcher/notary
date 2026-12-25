---
run: run-physical-device-auth-pki-a8eb60-007
work_item: attestation-in-csr-issuance
intent: csr-certificate-issuance
generated: 2026-12-23T19:32:14Z
status: passed-pending-uat
---

# Test Report: Use attestation when signing a CSR

## Summary

The full suite passed: 998 tests, 0 failed. After that, two sentences on the pages were reworded and one test was added; the related tests pass, which makes 999 in all, 22 of them new. Coverage was not measured. The web application builds with no errors.

The pages were tried in headless Edge against a throwaway host outside the repository, with in-memory storage, a fake administrator and a generated YubiKey. That does not cover Auth0 or MongoDB.

## Acceptance Criteria Validation

- ✅ **Attestation is optional, and without it nothing claims the key is in hardware**: tests and browser
- ✅ **If one is supplied and fails, nothing is issued and the reason is shown**: tests and browser
- ✅ **The server verifies it again when issuing**
- ✅ **The verified details are stored and shown on the detail page**: storage is tested through the real mapping and BSON, not a running MongoDB
- ✅ **Certificates without attestation data load unchanged**

## Found and fixed while testing

- The detail page said the key "cannot be copied off" the YubiKey, above a warning that it could be extracted. It now says only where the key was generated.

## Not tested

- An attestation that passes, from a real YubiKey, in the real application
