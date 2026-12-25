---
run: run-physical-device-auth-pki-a8eb60-006
work_item: yubikey-attestation-verifier
intent: csr-certificate-issuance
---

# Code Review: Verify YubiKey attestation

Manual review. `dotnet format whitespace` reports no changes needed.

## Checked

- The device certificate must come directly from a bundled CA. The class comment says why this must not be relaxed.
- No key from the user's files is used before Yubico's signature on it is checked.
- The files and their contents are never logged.
- Nesting is limited before BouncyCastle parses anything, including the extensions it reads on its own.

## Known limits

- Devices certified by a CA that Yubico adds later are refused until the bundled files are updated.
- PIN policies and form factors that are not in the sources used are shown as unknown.
