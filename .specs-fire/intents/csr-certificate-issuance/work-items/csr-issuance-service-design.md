---
work_item: csr-issuance-service
intent: csr-certificate-issuance
created: 2026-12-23T00:00:00Z
mode: validate
checkpoint_1: approved
---

# Design: Issue a certificate from a CSR

## Summary

`ICertificateService` gets an operation that signs a leaf certificate for the public key in a CSR. The CSR proves who holds the private key and supplies the public key. Everything else in the certificate comes from the person issuing it and the CA's profile. The existing issuance path and the new one share their issuer checks and certificate building.

## Scope

**In Scope:**
- `ReadCsr` (preview for the page) and `IssueFromCsrAsync`
- Stricter issuer checks, applied to all issuance
- Refusing CA keys and compromised keys

**Out of Scope:**
- The page (sign-csr-page) and attestation (yubikey-attestation-verifier)
- CA certificates from a CSR
- Changing the signing algorithm, serial numbers or validity choices

## Key Decisions

| Decision | Choice | Rationale |
|----------|--------|-----------|
| 1. Same key certified again | Allowed | Renewal on a YubiKey normally keeps the key. Refusing would force a new key each time |
| 2. Key from a certificate revoked as "key compromised" | Refused, permanently | Otherwise decision 1 would let a stolen key be certified again. Other revocation reasons do not condemn the key |
| 3. Issuer checks | Refuse if the issuer, or any CA above it, is revoked, on hold or expired | Putting a CA on hold does not mark the CAs below it, so checking only the issuer would miss it |
| 4. Where the issuer checks apply | All issuance: CSR, ordinary certificates and CAs | See "Today's gap" |
| 5. How the CA is named | By its CA record, which must be allowed to issue | The profile is always known. Ordinary issuance still accepts a CA certificate with no CA record, as today |
| 6. Usages for a purpose CA | Taken from the profile for the CSR's key type; a request that supplies its own is refused | Refusing is clearer than ignoring them. EC keys get no encipherment usages, as `GetLeafKeyUsages` already does |
| 7. Usages for a Custom CA | From the caller, with today's checks, plus: at least one key usage, and no certificate or CRL signing | A leaf that may sign certificates contradicts itself (RFC 5280) |
| 8. Names | From the caller, not the CSR | The CSR only prefills the form. The issuer decides which names to certify |
| 9. Start of validity | Set by the server to now | The certificate already starts at signing time whatever the caller sends |

### Today's gap

`IssueCertificateAsync` does not check whether the issuing CA is revoked, or whether the issuer is a CA at all. It limits a new certificate to the issuer's dates but does not compare the issuer's expiry with today. The page's CA list hides a revoked CA, so this is reachable only from a page left open or a CA whose parent is on hold. Found by reading the code, not by reproducing it; the first tests written will confirm it.

## Data Models Affected

### Creates
- **CsrIssueRequest** (record, not stored): `Csr`, `CaSlug`, `Name`, `Subject`, `SubjectAlternativeNames`, `NotAfter`, `KeyUsages`, `ExtendedKeyUsages`, `RequestedBySlug`

No stored model changes and no migration. The certificate is saved with no `KeySlug`.

## Technical Approach

### Service operations

```csharp
Result<CsrDetails> ReadCsr(byte[] csr);
Task<Result<Certificate>> IssueFromCsrAsync(CsrIssueRequest request, CancellationToken cancellationToken = default);
```

Both need `CertificateCreate`. `ReadCsr` changes nothing.

### Order of checks

Nothing is saved until every check has passed.

```
CSR bytes -> CsrParser: format, supported key, signature proves possession
          -> names: subject, UPNs
          -> CA record: exists, may issue; its certificate is a CA
          -> CA and every CA above it: not revoked, on hold or expired
          -> validity within the CA's
          -> usages: from the profile, or checked for a Custom CA
          -> key: not weaker than the CA's
          -> key: not one of Notary's CA keys, not compromised
          -> sign -> check the certificate holds the CSR's key -> save
```

The CSR is parsed again when issuing. The request has no field for the key type or fingerprint, so the page cannot supply a wrong one.

### Finding a key already in use

The two key checks read Notary's certificates once and compare public keys. Keys are compared by value (RSA modulus and exponent, EC point and curve), because old CA certificates may write the same curve differently.

This reads every certificate for each CSR. That suits Notary's size; storing an indexed key fingerprint would be faster but needs a migration for existing certificates. A stored certificate that cannot be parsed is logged and skipped, except a CA's, which stops the issue.

### Shared code

- The issuer checks and signing setup move out of `IssueCertificateAsync` into private methods that both paths call.
- `GenerateCertificate` and `AddSubjectKeyIdentifier` take a public key instead of a key pair.
- `CertificateService` gets `IRevocationRepository`, to read why a certificate was revoked. It uses the repository because `CertificateRevokeService` already depends on `CertificateService`.

## Affected Files

| File | Action | Purpose |
|------|--------|---------|
| `src/library/core/Contract/CsrIssueRequest.cs` | Create | The request |
| `src/library/core/Interface/Service/ICertificateService.cs` | Modify | Two operations |
| `src/library/service/CertificateService.cs` | Modify | New path, shared steps, issuer checks |
| `src/library/service/PublicKeys.cs` | Create | Compare public keys by value |
| `src/test/CsrIssuanceTest.cs` | Create | Issuing and every refusal |
| `src/test/IssuerStatusTest.cs` | Create | Issuer checks on the existing path |
| `src/test/NotaryAuthorizationWiringTest.cs` | Modify | Both operations need `CertificateCreate` |
| 8 test files that construct `CertificateService` | Modify | Extra constructor argument in setup only |

## Security Considerations

- **Someone else's public key**: the CSR's signature must verify, so the requester holds the private key.
- **Names the requester is not entitled to**: Notary cannot judge this. The person issuing sees and edits the names.
- **Key on hardware**: a CSR does not prove it. That is what the attestation items add.
- **Hostile input**: the parser's size and nesting limits apply on both operations.
- **Logging**: refusals are not logged with the CSR's contents.

## Risks & Mitigations

| Risk | Impact | Mitigation |
|------|--------|------------|
| Refactoring changes ordinary issuance | Wrong certificates | Existing test cases and assertions stay as they are; only setup changes |
| Stricter checks refuse something that works today | An ordinary certificate or CA cannot be issued | Only for a revoked, on hold, expired or non-CA issuer; the message names the CA and the reason |
| A CA is revoked while a certificate is being signed | One certificate issued by a revoked CA | Accepted: the window is under a second and the same race exists today |

## Implementation Checklist

- [ ] Tests that show today's gap, then the issuer checks
- [ ] Extract the shared steps; full suite passes
- [ ] `ReadCsr` and `IssueFromCsrAsync`
- [ ] Key comparison, CA key and compromised key checks
- [ ] Authorization wiring tests
- [ ] Check an issued certificate with OpenSSL, using an OpenSSL-made CSR

---
*FIRE Flow | Checkpoint 1 approved: 2026-12-23T17:05:52Z*
