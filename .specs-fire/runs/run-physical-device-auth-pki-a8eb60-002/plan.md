---
run: run-physical-device-auth-pki-a8eb60-002
work_item: csr-parsing
intent: csr-certificate-issuance
mode: confirm
checkpoint: plan
approved_at: 2026-12-23T01:06:17Z
---

# Implementation Plan: Parse and validate a CSR

## Approach

A static `CsrParser.Parse(byte[])` in the service library returns `Result<CsrDetails>`. It has no storage, logging or UI; the csr-issuance-service item exposes it to the page. Checks run in this order, and the first failure is returned as an Invalid Result:

1. **Size**: empty or over 64 KB is refused before any parsing.
2. **Format**: PEM labelled `CERTIFICATE REQUEST` or `NEW CERTIFICATE REQUEST`, otherwise DER. Any other PEM label is refused; a private key gets its own message telling the user not to share it.
3. **Key**: RSA from 2048 to 16384 bits with an odd exponent of at least 65537, or P-256, P-384 or P-521 by named-curve OID.
4. **Signature algorithm**: SHA-256, SHA-384 or SHA-512 with RSA (PKCS #1 or PSS) or ECDSA.
5. **Proof of possession**: the CSR's signature must verify against its own key.
6. **CA request**: basicConstraints with CA=true is refused.
7. **Names**: the subject and alternative names are mapped to Notary's own types.

BouncyCastle throws various exception types on malformed input, including NullReferenceException, so the parsing calls are wrapped once and every failure becomes "not a valid certificate signing request". The input is never logged or repeated in a message.

## What is returned

`CsrDetails(DistinguishedName Subject, IReadOnlyList<SubjectAlternativeName> SubjectAlternativeNames, KeySpec Key, byte[] PublicKey, string PublicKeyFingerprint, IReadOnlyList<string> Ignored)`

- `PublicKey` is the DER SubjectPublicKeyInfo; the fingerprint is its SHA-256 in hex.
- `Ignored` lists, in plain language, what will not carry over: a repeated or unsupported subject attribute (a second OU, an e-mail address), an unsupported name type, a name with control or invisible characters, a malformed UPN, and every requested extension other than the alternative names, because usages come from the CA's profile.
- An empty subject is returned empty for the form to fill in. The subject is not validated here, since the user can edit it.

## Findings from a trial with OpenSSL CSRs

| CSR | BouncyCastle on its own | Plan |
|---|---|---|
| secp256k1, brainpoolP256r1 | Accepted, 256-bit field | Refuse by curve OID |
| P-256 with explicit parameters | Accepted, no curve OID | Refuse |
| RSA 1024 | Accepted | Refuse |
| Signed with SHA-1 | Verifies | Refuse |
| RSA-PSS-only key | Read as an ordinary RSA key | Refuse; the restriction would be lost |
| Ed25519 | Accepted | Refuse; Notary has no such key type |
| ML-DSA | Throws | Refuse |
| Altered subject or signature | Verify returns false | Refuse |
| Trailing data, truncated, random, empty | Throws | Refuse |

## Change to existing code

`KeySpecs.FromKey` will identify a curve by its OID instead of its size. Stored CA keys are unaffected: `AsymmetricKeyService.ToNamedCurve` already converts old explicit-parameter keys to a named curve when loading, and existing tests cover that. Its messages also stop saying "issuing key", because it now describes subject keys too.

## Files to Create

| File | Purpose |
|------|---------|
| `src/library/core/Contract/CsrDetails.cs` | The parsed result |
| `src/library/service/CsrParser.cs` | Parsing and checks |
| `src/test/CsrParserTest.cs` | Tests |

## Files to Modify

| File | Changes |
|------|---------|
| `src/library/service/KeySpecs.cs` | Identify curves by OID |
| `src/test/LeafKeyStrengthTest.cs` | secp256k1 and explicit-parameter cases |

## Tests

Every row of the findings table, each accepted key type and size boundary, PEM and DER, all supported name types including IPv6 and UPN, each kind of ignored item, the CA request, the size limit, a private key, and one OpenSSL-made CSR embedded as text. The full suite runs afterwards.

## Not included

- A check for the 2017 ROCA flaw (CVE-2017-15361), which affects RSA keys generated on YubiKey 4 firmware 4.2.6 to 4.3.4. YubiKey 5 and all EC keys are unaffected.
- Any page or service method; nothing is visible in the app after this item.
