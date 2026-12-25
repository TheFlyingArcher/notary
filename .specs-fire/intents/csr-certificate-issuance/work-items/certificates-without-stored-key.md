---
id: certificates-without-stored-key
title: Support certificates with no stored private key
intent: csr-certificate-issuance
complexity: medium
mode: confirm
status: completed
depends_on: []
created: 2026-12-22T00:00:00Z
run_id: run-physical-device-auth-pki-a8eb60-003
completed_at: 2026-12-23T16:58:52.533Z
---

# Work Item: Support certificates with no stored private key

## Description

Allow a certificate record with no KeySlug everywhere it is read, shown or downloaded.

## Acceptance Criteria

- [ ] The detail page opens for a certificate with no KeySlug and shows its key type and size
- [ ] It states that the private key is held outside Notary
- [ ] The download dialog does not offer the PFX for such a certificate, from any page that opens it
- [ ] A direct PKCS #12 request for one is refused with a clear message
- [ ] A certificate that has a KeySlug whose key is missing is still reported as a problem, not as externally held
- [ ] Listing, chain export, revocation and the CRL work for such a certificate
- [ ] Existing certificates look and behave as before

## Technical Notes

Derive "has a private key" from an empty KeySlug, and read key type and size from the certificate, so no schema change or migration is needed. Touches `CertificateDetail.razor(.cs)`, `CertificateDownloadCatalog.ForCertificate`, `DownloadCertificateDialog` and its four callers, and `CertificateService.ExportPkcs12Async`. Check that the non-unique KeySlug index accepts many empty values.

## Dependencies

(none)
