---
run: run-physical-device-auth-pki-a8eb60-001
work_item: upn-san-encoding
intent: csr-certificate-issuance
generated: 2026-12-23T01:05:00Z
mode: confirm
---

# Implementation Walkthrough: Encode UPN alternative names correctly

## Summary

A **User Principal** alternative name now works. Before, adding one made issuance fail with an error after a key had been saved. It is now written the way Windows smart card logon reads it, and a malformed one is rejected with a message.

## Files Changed

| File | Changes |
|------|---------|
| `src/library/core/UserPrincipalName.cs` | New: the UPN OID and the `user@suffix` check |
| `src/library/service/CertificateService.cs` | Checks UPNs before issuing; encodes them as otherName |
| `src/test/SubjectAlternativeNameTest.cs` | New: 13 test cases |

## Decisions Made

| Decision | Choice | Rationale |
|----------|--------|-----------|
| UPN validation | One `@`, text on both sides, no whitespace or control characters | Catches mistakes without rejecting single-label or non-ASCII names |
| Where the OID lives | Public constant in core | The csr-parsing work item reads the same OID |

## Deviations from Plan

None.

## UAT

1. Create a certificate from a User login CA with a User Principal name such as `alice@example.com`. It is issued.
2. Download the `.cer` and open it in Windows. Details, Subject Alternative Name shows `Other Name: Principal Name=alice@example.com`.
3. Repeat with `alice`. An error is shown and no certificate is created.
