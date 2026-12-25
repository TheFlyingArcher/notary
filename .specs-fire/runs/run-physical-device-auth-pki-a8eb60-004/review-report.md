---
run: run-physical-device-auth-pki-a8eb60-004
work_item: csr-issuance-service
intent: csr-certificate-issuance
---

# Code Review: Issue a certificate from a CSR

Manual review. `dotnet format whitespace` reports no changes needed.

## Checked

- Every check in `IssueFromCsrAsync` comes before the only save.
- The issued certificate's key is compared with the CSR's before saving.
- Refusals do not log the CSR.
- Cancelling before the save leaves nothing behind.

## Known limits

- The issuing CA dropdown hides a revoked CA, but not one that is expired or sits below a CA on hold. Choosing one now gives an error on submit.
- Each CSR reads every stored certificate, as accepted in the design.
- A CA revoked while a certificate is being signed can still issue that one certificate, as accepted in the design.
