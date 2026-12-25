---
run: run-physical-device-auth-pki-a8eb60-003
work_item: certificates-without-stored-key
intent: csr-certificate-issuance
generated: 2026-12-23T16:00:00Z
status: passed
---

# Test Report: Support certificates with no stored private key

## Summary

824 passed, 0 failed, 0 skipped (full suite, 25 new cases; coverage was not measured). `Notary.Web` builds with no errors.

## Acceptance Criteria Validation

- ⚠️ **The detail page opens and shows key type and size**: the reader is tested; the page is not
- ⚠️ **It states that the key is held outside Notary**: built, not seen running
- ✅ **No PFX offered**: catalog tested for every combination; the dialog has one source for its options and all four callers pass the value
- ✅ **Direct PKCS #12 request refused with a clear message**
- ✅ **A missing stored key is still reported as a problem**: tested for export; the page shows a warning (not seen running)
- ✅ **Listing, chain export, revocation and CRL work**
- ⚠️ **Existing certificates look and behave as before**: service tests pass; the pages need UAT

## Not tested

- The Razor pages. This repo has no component tests, and no page can create such a certificate until sign-csr-page
