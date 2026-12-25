---
run: run-physical-device-auth-pki-a8eb60-004
work_item: csr-issuance-service
intent: csr-certificate-issuance
mode: validate
checkpoint: plan
approved_at: 2026-12-23T17:06:38Z
---

# Implementation Plan: Issue a certificate from a CSR

Follows the approved design, `csr-issuance-service-design.md`.

## Steps

1. **Show today's gap.** Write `IssuerStatusTest` against the current code and record which cases issue a certificate that should be refused.
2. **Add the issuer checks** to `IssueCertificateAsync`, before the usage and key checks. Walk from the issuing certificate up to its root and refuse if any is revoked, on hold, expired, not yet valid or not a CA certificate. The message names the CA and the reason.
3. **Extract the shared steps**: issuer checks and signing setup, and building the saved certificate. `GenerateCertificate` and `AddSubjectKeyIdentifier` take a public key. Run the full suite before going further.
4. **Add `PublicKeys.AreSame`**, comparing RSA modulus and exponent, or EC field, curve coefficients and point.
5. **Add `ReadCsr` and `IssueFromCsrAsync`** in the design's order of checks. After signing, compare the certificate's key with the CSR's before saving.
6. **Check with OpenSSL**: issue from an OpenSSL-made CSR in a throwaway test, then run `openssl verify` and compare the public keys.

## Details the design left open

| Question | Choice |
|----------|--------|
| A certificate in the chain names an issuer that is not in the database | Refuse: its status cannot be known |
| The chain loops because of bad data | Refuse |
| Which failures are results and which are exceptions | Every refusal above is a `Result`. An unknown issuer on the existing path keeps its exception |
| Key held by a compromised certificate that is later reinstated | Cannot happen: only certificates on hold can be reinstated |

## Files to Create

| File | Purpose |
|------|---------|
| `src/library/core/Contract/CsrIssueRequest.cs` | The request |
| `src/library/service/PublicKeys.cs` | Compare public keys by value |
| `src/test/IssuerStatusTest.cs` | Issuer checks on ordinary issuance and new CAs |
| `src/test/CsrIssuanceTest.cs` | Issuing from a CSR, and every refusal |

## Files to Modify

| File | Changes |
|------|---------|
| `src/library/core/Interface/Service/ICertificateService.cs` | `ReadCsr`, `IssueFromCsrAsync` |
| `src/library/service/CertificateService.cs` | Steps 2, 3 and 5; takes `IRevocationRepository` |
| `src/test/NotaryAuthorizationWiringTest.cs` | Both operations are denied without `CertificateCreate` |
| 8 test files that construct `CertificateService` | Extra argument in setup |

`IocRegistrations` needs no change: the revocation repository is already registered.

## Tests

- **Issued certificate**: the encoded public key equals the CSR's; no key is created and `KeySlug` is empty; AKI, SKI, CRL address, signature algorithm and start date match ordinary issuance; RSA and EC keys.
- **Issuer refused**: revoked, on hold, parent on hold, expired, not a CA, unknown, not allowed to issue. Each is tested for a CSR; all but the last also for ordinary issuance.
- **Usages**: from the profile for RSA and EC; supplied usages refused for a purpose CA; a Custom CA with none, with certificate signing, and with a valid set.
- **Keys**: weaker than the CA; one of Notary's CA keys, including one stored with explicit curve parameters; compromised; reused after another revocation reason and for renewal, both allowed.
- **Other refusals**: tampered CSR, bad UPN, validity beyond the CA's.
- **Every refusal** also checks that nothing was saved.

## UAT

No page uses this yet, so there is nothing new to see until sign-csr-page. Creating an ordinary certificate, a self-signed certificate and a CA should work as before.
