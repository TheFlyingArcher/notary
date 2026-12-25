---
work_item: yubikey-attestation-verifier
intent: csr-certificate-issuance
created: 2026-12-23T00:00:00Z
mode: validate
checkpoint_1: approved
---

# Design: Verify YubiKey attestation

## Summary

A YubiKey can sign a statement, called an attestation, that a PIV key was generated inside it. Notary checks that statement against Yubico certificates bundled with the application, checks that it is about the key in the CSR, and reads the device details from it.

## Scope

**In Scope:**
- A verifier in the service library, and the bundled Yubico certificates
- Tests with a generated stand-in for Yubico's CA

**Out of Scope:**
- The page, storing the result, and showing it (attestation-in-csr-issuance)
- YubiKey NEO, preview devices, and YubiKey 4 devices certified under Yubico's U2F root
- FIPS and CSPN certification marks
- Smart cards from other makers

## Background

The user supplies two certificates:

| Certificate | Made by | Says |
|---|---|---|
| Attestation | The YubiKey, on request, signed with its slot f9 key | "This public key was generated in slot 9a of this device" |
| Device (slot f9) | Yubico, at the factory | "This f9 key belongs to a real YubiKey" |

Yubico changed its root in 2025:

| Firmware | Chain above the device certificate |
|---|---|
| Before 5.7.4 | Yubico PIV Root CA Serial 263751 |
| 5.7.4 and later | A PIV attestation CA, an intermediate CA, then Yubico Attestation Root 1 |

## Key Decisions

| Decision | Choice | Rationale |
|----------|--------|-----------|
| 1. What the user may supply | Exactly the two certificates. All CAs come from the bundle | See "The forgery to prevent" |
| 2. Who may issue the device certificate | Only a bundled Yubico CA that issues PIV device certificates | Yubico's file also holds CAs for FIDO, OpenPGP and YubiHSM, which say nothing about a PIV key |
| 3. Path checking | Our own short, fixed check, not the .NET chain builder | Some YubiKey 4 device certificates have no basic constraints, which standard validation refuses. The .NET builder can also depend on the operating system's settings |
| 4. Missing basic constraints on the device certificate | Accepted. Explicitly "not a CA" is refused | Safe only because of decisions 1 and 2 |
| 5. Order of checks | From the top down: the device certificate against the bundle first, then the attestation | A key supplied by the user is not used until Yubico's signature on it has been checked |
| 6. Elliptic curve device keys under the older root | Refused | YSA-2024-03: keys of this type can be extracted before firmware 5.7, so an attestation could be forged. Yubico says factory attestation keys are RSA |
| 7. Validity dates | Checked against the current time for both supplied certificates | Yubico's certificates run for decades, so this costs nothing |
| 8. Unknown PIN or touch policy, or form factor | Accepted and reported as unknown | New models add values: the YubiKey Bio added two PIN policies. Refusing would block a genuine device |
| 9. Missing details | Firmware, serial number and policies are required; form factor is optional | Some YubiKeys leave the form factor out |
| 10. Revocation | Not checked | It would need network access, and the pages read describe no revocation service |

### The forgery to prevent

A key in slot 9a can sign anything its owner likes, including a fake attestation. That key also has a genuine attestation certificate that leads back to Yubico:

```
Yubico root -> device f9 -> genuine attestation for slot 9a -> forged attestation
```

A verifier that builds a chain from whatever certificates it is given could accept this. Notary requires the device certificate to be issued directly by a bundled CA, so the forged chain has nowhere to put its extra link. A test covers exactly this case.

## Data Models Affected

### Creates
- **YubiKeyAttestation** (record): Serial, Firmware, Slot, PinPolicy, TouchPolicy, FormFactor (optional). What item 7 stores and shows
- **PivPinPolicy**, **PivTouchPolicy**, **YubiKeyFormFactor** (enums), each with an Unknown value

No database changes in this item.

## Technical Approach

```
CSR public key ----------------------------+
attestation cert --+                       |
device cert -------+--> YubiKeyAttestationVerifier --> Result<YubiKeyAttestation>
                              |
                        YubicoTrust (bundled roots and CAs)
```

`Verify(byte[] attestation, byte[] device, byte[] publicKey)` does the following, stopping at the first failure:

1. Read each certificate (PEM or DER, at most 16 KB, nesting limited as for a CSR). Refuse a file that contains a private key.
2. Find the bundled CA whose name matches the device certificate's issuer, and check its signature, the dates and decisions 4 and 6.
3. Check that the device certificate issued the attestation: names, signature and dates.
4. Check that the subject is "YubiKey PIV Attestation" followed by slot 9a, 9c, 9d, 9e or 82 to 95.
5. Check that the attested key is the CSR's key, using the existing `PublicKeys.AreSame`.
6. Read the details.

Only SHA-256, SHA-384 and SHA-512 signatures are accepted. An unrecognized critical extension is refused. Nothing throws; every failure is an Invalid result with its own message, and the input is never logged.

### Extensions

All are under 1.3.6.1.4.1.41482.3 in the attestation certificate:

| OID | Content |
|---|---|
| .3 | Firmware: three raw bytes (05 07 04 is 5.7.4) |
| .7 | Serial number: a DER integer |
| .8 | Two raw bytes. PIN: 1 never, 2 once, 3 always, 4 match once, 5 match always. Touch: 1 never, 2 always, 3 cached |
| .9 | Form factor: one raw byte; FIPS models add 0x80 |

Yubico's pages do not say how the values are wrapped, nor list PIN policies 4 and 5. Those details come from the open-source go-piv library.

### Bundled certificates

| File | Contains |
|---|---|
| yubico-piv-ca-1.pem | The older root |
| yubico-ca-1.pem | Yubico Attestation Root 1 |
| yubico-intermediate.pem | The CAs below the new root |

They come from https://developers.yubico.com/PKI/ and are embedded in the service library unchanged. A note beside them records each source URL, date and SHA-256 fingerprint. On first use, each CA is checked against its root. Only the PIV CAs in the file may issue device certificates.

Trusted certificates are passed to an internal constructor, so tests can use a stand-in. The application always gets the bundle, with no setting to change it.

## Affected Files

| File | Action | Purpose |
|------|--------|---------|
| `src/library/core/Contract/YubiKeyAttestation.cs` | Create | The result and its enums |
| `src/library/service/YubiKeyAttestationVerifier.cs` | Create | The checks |
| `src/library/service/YubicoTrust.cs` | Create | Loads the bundled certificates |
| `src/library/service/Yubico/` | Create | The certificates and their source note |
| `src/library/service/UntrustedDer.cs` | Create | The nesting limit and PEM reading, moved from `CsrParser` to share |
| `src/library/service/CsrParser.cs` | Modify | Use the shared code; no change in behavior |
| `src/test/YubiKeyAttestationVerifierTest.cs`, `YubicoTrustTest.cs` | Create | Tests |

## Security Considerations

- **What a pass means**: the key was generated on a genuine YubiKey and cannot be exported. It does not say who holds the YubiKey.
- **Copied attestations**: an attestation is not secret and can be copied. That is harmless, because it must match the CSR's key and the CSR proves possession of that key.
- **Replaced slot f9**: a user can overwrite the factory key and certificate, permanently. Such a device no longer leads back to Yubico and is refused.
- **Older firmware**: YSA-2024-03 also affects elliptic curve keys on firmware before 5.7. A pass is still genuine; the firmware version is returned so that item 7 can show it. The ROCA check stays out, as decided earlier.

## Risks & Mitigations

| Risk | Impact | Mitigation |
|------|--------|------------|
| Nothing has been checked against a real YubiKey | High | UAT with your YubiKey, on whichever firmware it has. The other chain is covered only by generated certificates |
| Yubico does not document which CA issues which device certificates | Medium | Choose the PIV CAs by name, and fail with "not issued by a known Yubico CA" rather than guess |
| Yubico adds a CA later | Medium | Genuine newer devices are refused until the bundle is updated. The source note says how |
| A tampered download is bundled | High | Compare with the copies in go-piv, a separate project, and record fingerprints in a test |
| Moving code out of `CsrParser` changes it | Low | Its existing tests must pass unchanged |

## Implementation Checklist

- [ ] Download the three files, inspect them, and compare them with go-piv's copies
- [ ] Record the CA names, dates, key types and constraints, and stop if they contradict this design
- [ ] Move the shared DER and PEM code; existing CSR tests pass
- [ ] Trust loading and its tests
- [ ] Verifier and result record
- [ ] Tests: both chains, forged extra link, only the root differs, wrong key, wrong product CA, elliptic curve device key, expired, each missing or malformed extension, damaged and oversized input
- [ ] Full suite, web build and format check

## Sources

- https://developers.yubico.com/PIV/Introduction/PIV_attestation.html
- https://docs.yubico.com/hardware/oid/oid-piv-arc.html
- https://www.yubico.com/support/security-advisories/ysa-2024-03/
- https://github.com/go-piv/piv-go (v2/piv/key.go)

---
*FIRE Flow | Checkpoint 1 approved: 2026-12-23T18:51:17Z*
