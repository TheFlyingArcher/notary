---
id: sign-csr-page
title: Sign a CSR page
intent: csr-certificate-issuance
complexity: medium
mode: confirm
status: completed
depends_on:
  - csr-issuance-service
created: 2026-12-22T00:00:00Z
run_id: run-physical-device-auth-pki-a8eb60-005
completed_at: 2026-12-23T18:03:03.674Z
---

# Work Item: Sign a CSR page

## Description

Add a page, opened from a "Sign a CSR" button on the Certificates page, that takes a CSR for the selected CA, shows what is in it and issues the certificate.

## Acceptance Criteria

- [ ] The button sits beside the existing create buttons and is enabled only when a CA is selected
- [ ] A CSR can be uploaded as a file or pasted as text; errors are shown on the page
- [ ] The page shows the key type, security level and public key fingerprint as read-only
- [ ] Subject and alternative names are prefilled and editable; ignored parts of the CSR are listed
- [ ] A key weaker than the issuing CA is reported before the user submits
- [ ] Usages and validity behave as on Create Certificate
- [ ] After issuing, the user lands on the certificate's detail page, where it can be downloaded
- [ ] Restricted to NotaryAdmin and NotaryWriter; service calls use the loading tracker
- [ ] Verified in the running UI with an OpenSSL-made CSR

## Technical Notes

New `SignCsr.razor(.cs)` at `/certificates/sign-csr?ca={slug}`, following `CreateCertificate`. Reuse `CertificateFormRules`, `ValidityPolicy` and `SubjectAlternativeNameDialog`; share form parts rather than copying them where that stays simple. Set an explicit limit on `IBrowserFile.OpenReadStream`.

## Dependencies

- csr-issuance-service
