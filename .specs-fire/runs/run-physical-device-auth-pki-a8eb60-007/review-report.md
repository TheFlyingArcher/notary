---
run: run-physical-device-auth-pki-a8eb60-007
work_item: attestation-in-csr-issuance
intent: csr-certificate-issuance
---

# Code Review: Use attestation when signing a CSR

Manual review. `dotnet format whitespace` reports no changes needed.

## Checked

- The attestation is verified against the CSR read in the same call, before anything is created.
- Filling in only one box is refused, not ignored.
- The serial number and attestation extensions are not in the issued certificate.
- `CheckAttestation` needs the same permission as issuing.

## Known limits

- The two attestation certificates are not kept, so a stored result cannot be checked again.
- Pasting is the only way to supply them until https://github.com/TheFlyingArcher/notary/issues/104 is fixed.
