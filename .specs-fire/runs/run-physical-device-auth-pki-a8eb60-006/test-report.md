---
run: run-physical-device-auth-pki-a8eb60-006
work_item: yubikey-attestation-verifier
intent: csr-certificate-issuance
generated: 2026-12-23T18:58:59Z
status: passed
---

# Test Report: Verify YubiKey attestation

## Summary

The full suite passed: 976 tests, 0 failed. One registration test was added after that and passes, which makes 977; 73 are new. Coverage was not measured. `Notary.Web` builds with no errors. The existing CSR parser tests pass unchanged.

## Acceptance Criteria Validation

- ✅ **Chains through the device certificate and any intermediates to a bundled Yubico root**
- ✅ **The attested key must equal the CSR's key**
- ✅ **Returns serial number, firmware, slot, policies and form factor**
- ✅ **Untrusted root, broken chain, wrong key, missing extension and malformed input are refused with a reason and never throw**
- ✅ **Bundled certificates record their source and fingerprint; no network access is needed**
- ✅ **Tests use a generated stand-in, including one where only the root differs**

## Real YubiKey data

A certificate pair from a real YubiKey, published by go-piv, is accepted with the bundled certificates and gives firmware 5.4.3, slot 9a, PIN once, touch never, USB-C Nano. The serial number and firmware were also decoded separately from the raw bytes.

## Do the tests catch a weakened check?

Ten checks were removed one at a time in a throwaway copy: Yubico's signature, the attestation's signature, its issuer name, the CSR key, CA status, the RSA rule for older firmware, dates, critical extensions, SHA-1, and the slot list. Tests failed every time.

## Found while testing

- Changing any single byte of either certificate is refused, with one harmless exception: the byte that marks an extension critical, where every value except zero means yes.

## Not tested

- A real device on firmware 5.7.4 or later. No public sample was found, so that chain is covered only by generated certificates.
