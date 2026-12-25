---
run: run-physical-device-auth-pki-a8eb60-001
work_item: upn-san-encoding
intent: csr-certificate-issuance
mode: confirm
checkpoint: plan
approved_at: 2026-12-23T00:39:41Z
---

# Implementation Plan: Encode UPN alternative names correctly

## Approach

1. Write a test that issues a certificate with a User Principal name and shows today's failure.
2. Add `UserPrincipalName` in core with the Microsoft UPN OID and a `Check` that requires `user@suffix`: exactly one `@`, text on both sides, and no whitespace or control characters.
3. In `IssueCertificateAsync`, reject a bad UPN with an Invalid Result before any issuer lookup or key generation.
4. In `AddSubjectAlternativeNames`, write a UPN as an otherName. Other kinds keep their code path.

The user approved this together with the intent ("Approve and start"); the plan stays within the work item's acceptance criteria.

## Files to Create

| File | Purpose |
|------|---------|
| `src/library/core/UserPrincipalName.cs` | UPN OID and validation |
| `src/test/SubjectAlternativeNameTest.cs` | Encoding and rejection tests on issued certificates |

## Files to Modify

| File | Changes |
|------|---------|
| `src/library/service/CertificateService.cs` | UPN check and otherName encoding |

---
*Plan approved at checkpoint. Execution follows.*
