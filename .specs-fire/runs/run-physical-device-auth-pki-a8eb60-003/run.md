---
id: run-physical-device-auth-pki-a8eb60-003
scope: single
work_items:
  - id: certificates-without-stored-key
    intent: csr-certificate-issuance
    mode: confirm
    status: completed
    current_phase: review
    checkpoint_state: approved
    current_checkpoint: plan
current_item: null
status: completed
started: 2026-12-23T16:55:20.281Z
completed: 2026-12-23T16:58:52.533Z
---

# Run: run-physical-device-auth-pki-a8eb60-003

## Scope
single (1 work item)

## Work Items
1. **certificates-without-stored-key** (confirm) — completed


## Current Item
(all completed)

## Files Created
- `src/library/core/Security/CertificateKeyReader.cs`: Key type and size from a certificate
- `src/test/CertificateKeyReaderTest.cs`: Reader tests
- `src/test/CertificateWithoutStoredKeyTest.cs`: Export, listing and storage tests

## Files Modified
- `src/library/core/Contract/Certificate.cs`: HasStoredKey; KeySlug may be null
- `src/library/core/Download/CertificateDownloadCatalog.cs`: No PFX without a stored key
- `src/library/service/CertificateService.cs`: Refuse PKCS #12 without a stored key
- `src/web/Pages/CertificateDetail.razor(.cs)`: Open without a key record; messages
- `src/web/Pages/Certificates.razor(.cs)`: Pass HasStoredKey to the dialog
- `src/web/Pages/CertificateAuthorities.razor.cs`: Pass HasStoredKey to the dialog
- `src/web/Shared/DownloadCertificateDialog.razor(.cs)`: HasStoredKey parameter and explanation
- `src/web/ViewModels`: Carry HasStoredKey
- `src/test/CertificateDownloadCatalogTest.cs`: CA and stored key combinations
- `src/test/CertificateRevokeServiceTest.cs`: Revoke without a stored key

## Decisions
(none)


## Summary

- Work items completed: 1
- Files created: 3
- Files modified: 10
- Tests added: 25
- Coverage: 0%
- Completed: 2026-12-23T16:58:52.533Z
