---
run: run-physical-device-auth-pki-a8eb60-001
work_item: upn-san-encoding
intent: csr-certificate-issuance
generated: 2026-12-23T01:00:00Z
status: passed
---

# Test Report: Encode UPN alternative names correctly

## Summary

752 passed, 0 failed, 0 skipped (full suite). Line coverage: `UserPrincipalName` 100%, `CertificateService` 96%, overall 78%. `Notary.Web` builds with no errors.

## Before the fix

Issuing with any User Principal name threw `ArgumentException: badly formated directory string`, wrapped in a `LoggedException`. This happened after the key had been saved.

## Acceptance Criteria Validation

- ✅ **UPN is an otherName with the Microsoft OID and an explicitly tagged UTF8String**: checked in ASN.1 and read back with .NET's `X509NameType.UpnName`
- ✅ **A blank or malformed UPN is Invalid before a key is generated**: nine cases, each asserting that no key or certificate is stored
- ✅ **Test shows the failure, then checks the issued certificate**: the tests failed before the fix
- ✅ **DNS, e-mail, IP address and URI encoded as before**: their code is unchanged and one test checks all four types and values

## Tests Written

- `src/test/SubjectAlternativeNameTest.cs`: 13 test cases

## Not tested

- Windows smart card logon itself, which needs a domain and a device

## UAT

Confirmed by the user on 2026-12-22.
