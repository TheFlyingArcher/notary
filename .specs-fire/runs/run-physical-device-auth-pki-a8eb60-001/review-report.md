---
run: run-physical-device-auth-pki-a8eb60-001
work_item: upn-san-encoding
intent: csr-certificate-issuance
---

# Code Review: Encode UPN alternative names correctly

Manual review. Auto-fixed: none. Suggestions: none. `dotnet format whitespace` reports no changes needed for the three files.

- The check runs before the issuer lookup and key generation, so a rejected request leaves nothing behind.
- Only the UPN case changed; the other kinds keep their code path.
- The error message does not repeat the submitted value.
