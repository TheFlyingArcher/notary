---
run: run-physical-device-auth-pki-a8eb60-006
work_item: yubikey-attestation-verifier
intent: csr-certificate-issuance
mode: validate
checkpoint: plan
approved_at: 2026-12-23T18:52:40Z
---

# Implementation Plan: Verify YubiKey attestation

Follows the approved design, `yubikey-attestation-verifier-design.md`.

## Checked before planning

- The three Yubico files were downloaded from https://developers.yubico.com/PKI/ on 2026-12-23. Every certificate matches go-piv's copy (1, 1 and 15), and each verifies up to its root. They have not been added to the project yet.
- Four CAs may issue PIV device certificates: the older root itself, and "Yubico PIV Attestation" A 1, B 1 and B2 1 under the new root.
- go-piv's tests contain certificates from real YubiKeys. The pair under the older root (firmware 5.4.3) confirms the encoding of firmware, serial number, policies and form factor, and the slot name "9a".

## Changes to the design

| Design | Now | Why |
|--------|-----|-----|
| Decision 4: accept a device certificate with no basic constraints | Refuse it; it must say it is a CA | The only real example of this is a YubiKey 4 under the U2F root, which is out of scope anyway. The real device under the older root has them. The check becomes stricter and simpler |
| Tests use only generated certificates | Also one real pair from go-piv | It tests the older chain against real data. go-piv is Apache-2.0 and the pair is already public. Its source is noted beside it |

## Steps

1. **Move the shared code** out of `CsrParser` (nesting limit, PEM reading) into `UntrustedDer`. The existing CSR tests must pass unchanged.
2. **Bundle the certificates** as embedded resources, with a source note. Mark them as binary in `.gitattributes` if needed, so that Git does not change them.
3. **Add `YubicoTrust`**: load them once, check each up to its root, and expose the four PIV CAs.
4. **Add the result record, enums and verifier**, with the checks in the design's order.
5. **Tests**, then the full suite, web build and format check.

## Details the design left open

| Question | Choice |
|----------|--------|
| How item 7 gets the verifier | `IYubiKeyAttestationVerifier` in core, registered as a single instance. Item 7 calls it from `CertificateService`, which checks permissions |
| The bundle is damaged or missing | Every attestation is refused with "cannot be checked", and the error is logged. Issuing without attestation is unaffected |
| The two certificates are supplied the wrong way round | Refused with a message that says so |
| Clock | `TimeProvider`, so that expiry can be tested |

## Files to Create

| File | Purpose |
|------|---------|
| `src/library/core/Contract/YubiKeyAttestation.cs` | Result and enums |
| `src/library/core/Interface/Service/IYubiKeyAttestationVerifier.cs` | The interface |
| `src/library/service/YubiKeyAttestationVerifier.cs` | The checks |
| `src/library/service/YubicoTrust.cs` | Bundled CAs |
| `src/library/service/UntrustedDer.cs` | Shared reading of untrusted input |
| `src/library/service/Yubico/` | Three `.pem` files and `SOURCE.md` |
| `src/test/YubiKeyAttestationVerifierTest.cs` | Verifier tests |
| `src/test/YubicoTrustTest.cs` | Fingerprints, and each CA up to its root |

## Files to Modify

| File | Changes |
|------|---------|
| `src/library/service/CsrParser.cs` | Use `UntrustedDer` |
| `src/library/service/Notary.Service.csproj` | Embed the certificates |
| `src/library/service/IocRegistrations.cs` | Register the verifier |

## Tests

- **Accepted**: the real pair; a generated chain in each of the two shapes; PEM and DER; each slot; missing form factor; unknown policy values.
- **Chain refused**: only the root differs; the forged extra link; a device certificate from Yubico's FIDO CA; one that is not a CA; an elliptic curve device key under the older root; attestation signed by another device; certificates swapped; expired; SHA-1 signature.
- **Content refused**: another key than the CSR's; unknown slot; each required detail missing or malformed; an unrecognized critical extension.
- **Bad input**: empty, oversized, damaged, deeply nested, a private key, or a CSR instead of a certificate. Each gives a result and never throws.

## UAT

Nothing visible changes until item 7 adds attestation to the page. Signing a pasted CSR should work as before, because the CSR reading code moves.

Still unproven after this run: a real device on firmware 5.7.4 or later. No public sample was found, so item 7's UAT with your YubiKey is the first check if it has that firmware.
