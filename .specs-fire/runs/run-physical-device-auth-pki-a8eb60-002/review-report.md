---
run: run-physical-device-auth-pki-a8eb60-002
work_item: csr-parsing
intent: csr-certificate-issuance
---

# Code Review: Parse and validate a CSR

Manual review. Auto-fixed: none. `dotnet format whitespace` reports no changes needed.

## Checked

- Every value BouncyCastle parses passes the depth check first: the request, the RSA key inside its bit string, the ECDSA signature, and the two extensions that are read.
- The broad `catch` is limited to parsing untrusted input, where BouncyCastle throws many exception types, and returns one fixed message.
- Names in `Ignored` are free of control and invisible characters. The page must still encode them, which Blazor does by default.

## Outside this work item

- `CertificateService.ToX509Name` fails for a subject value that starts with `#`, because BouncyCastle reads it as hexadecimal. Confirmed with the library directly. It affects normal issuance today, after the key is saved. `DistinguishedNameEncodingTest` misses it because it tests the text form, which issuance does not use. Not changed here.
