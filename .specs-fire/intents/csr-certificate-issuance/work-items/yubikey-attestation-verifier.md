---
id: yubikey-attestation-verifier
title: Verify YubiKey attestation
intent: csr-certificate-issuance
complexity: high
mode: validate
status: completed
depends_on:
  - csr-parsing
created: 2026-12-22T00:00:00Z
run_id: run-physical-device-auth-pki-a8eb60-006
completed_at: 2026-12-23T18:59:00.396Z
---

# Work Item: Verify YubiKey attestation

## Description

Check a YubiKey PIV attestation to prove that the key in a CSR was generated on a genuine YubiKey.

## Acceptance Criteria

- [ ] The attestation chains through the device's slot f9 certificate, and any Yubico intermediates, to a Yubico root bundled with Notary
- [ ] The attested public key must equal the CSR's public key
- [ ] Returns the serial number, firmware version, slot, PIN policy, touch policy and form factor
- [ ] An untrusted root, broken chain, wrong key, missing extension or malformed input is rejected with a specific reason and never throws
- [ ] Bundled Yubico certificates record their source URL and fingerprint, and no network access is needed at run time
- [ ] Tests use a generated stand-in root and device chain, including one where only the root differs

## Technical Notes

Needs a design doc (validate mode). Extension OIDs under 1.3.6.1.4.1.41482.3: .3 firmware, .7 serial, .8 PIN and touch policy, .9 form factor. References: https://developers.yubico.com/PIV/Introduction/PIV_attestation.html and https://docs.yubico.com/hardware/oid/oid-piv-arc.html. To settle in the design: which roots and intermediates are current for each firmware generation (not confirmed during planning), and whether strict RFC 5280 path validation accepts the f9 certificate as an issuer. Make trusted roots injectable for tests only. The user downloads or approves the Yubico certificates that get bundled.

## Dependencies

- csr-parsing
