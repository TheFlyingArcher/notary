---
id: csr-issuance-service
title: Issue a certificate from a CSR
intent: csr-certificate-issuance
complexity: high
mode: validate
status: completed
depends_on:
  - csr-parsing
  - certificates-without-stored-key
created: 2026-12-22T00:00:00Z
run_id: run-physical-device-auth-pki-a8eb60-004
completed_at: 2026-12-23T17:16:02.290Z
---

# Work Item: Issue a certificate from a CSR

## Description

Add a service operation that signs a leaf certificate for the public key in a CSR, sharing the checks and certificate building of the existing issuance path.

## Acceptance Criteria

- [ ] The issued certificate contains exactly the public key from the CSR, checked by a test that compares the encoded keys
- [ ] No AsymmetricKey is created and the certificate is saved with no KeySlug
- [ ] An issuing CA is required: a missing, revoked, expired or non-CA issuer is rejected
- [ ] Usages come from the issuing CA's profile; for a Custom CA they come from the caller and are checked as they are today
- [ ] The key strength rule, validity limits, AKI, SKI, CRL distribution point and issuer-based signature algorithm match normal issuance
- [ ] The CSR is parsed and verified again on the server; nothing the page derived from it is trusted
- [ ] A public key that belongs to one of Notary's own CAs is refused
- [ ] The caller needs the CertificateCreate operation, covered by the authorization wiring tests
- [ ] Every rejection happens before anything is saved
- [ ] Existing issuance tests pass unchanged

## Technical Notes

Needs a design doc (validate mode). Proposed: `IssueFromCsrAsync(CsrIssueRequest, CancellationToken)` on `ICertificateService`, with the shared steps of `IssueCertificateAsync` extracted and `GenerateCertificate` and `AddSubjectKeyIdentifier` taking a public key instead of a key pair. Decide in the design: whether a repeated CSR key is allowed (proposed: allowed, for renewal), and how RSA-only key usages are chosen for EC keys (`GetLeafKeyUsages`). Issuer revocation and CA checks may be stricter than today's path; if so, record whether to apply them to both.

## Dependencies

- csr-parsing
- certificates-without-stored-key
