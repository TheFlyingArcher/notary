---
run: run-physical-device-auth-pki-a8eb60-005
work_item: sign-csr-page
intent: csr-certificate-issuance
---

# Code Review: Sign a CSR page

Manual review. `dotnet format whitespace` reports no changes needed.

## Checked

- The page sends the original CSR bytes; the service parses them again.
- File size is checked before reading, and the read itself is limited.
- CSR text is shown through Razor, which encodes it.

## Known limits

- The usage lists show codes, such as `1.3.6.1.5.5.7.3.1`, for chosen values. The self-signed page, which this run did not change, does the same.
- An error message from an earlier attempt can stay on screen for a few seconds after a certificate is issued.
