---
id: run-physical-device-auth-pki-a8eb60-005
scope: single
work_items:
  - id: sign-csr-page
    intent: csr-certificate-issuance
    mode: confirm
    status: completed
    current_phase: review
    checkpoint_state: approved
    current_checkpoint: plan
current_item: null
status: completed
started: 2026-12-23T17:26:11.878Z
completed: 2026-12-23T18:03:03.674Z
---

# Run: run-physical-device-auth-pki-a8eb60-005

## Scope
single (1 work item)

## Work Items
1. **sign-csr-page** (confirm) — completed


## Current Item
(all completed)

## Files Created
- `src/web/Pages/SignCsr.razor(.cs)`: The page
- `src/web/Shared/AlternativeNameList.razor(.cs)`: Alternative names, shared
- `src/web/Shared/LeafUsageFields.razor(.cs)`: Usages, shared
- `src/web/Shared/ValidityField.razor(.cs)`: Expiration, shared
- `src/library/core/AlternativeNames.cs`: Checks on alternative names
- `src/test/AlternativeNamesTest.cs`: Their tests

## Files Modified
- `src/library/core/Interface/Service/ICertificateService.cs`: CheckIssuerAsync
- `src/library/service/CertificateService.cs`: CheckIssuerAsync; check every alternative name
- `src/web/ViewModels/CreateCertificateViewModel.cs`: Usage and validity rules moved here from the page
- `src/web/Pages/CreateCertificate.razor(.cs)`: Shared components; says why a CA cannot issue
- `src/web/Pages/Certificates.razor(.cs)`: Sign a CSR button
- `src/test/IssuerStatusTest.cs`: CheckIssuerAsync
- `src/test/CsrIssuanceTest.cs`: Invalid IP address
- `src/test/NotaryAuthorizationWiringTest.cs`: CheckIssuerAsync

## Decisions
(none)


## Summary

- Work items completed: 1
- Files created: 6
- Files modified: 8
- Tests added: 33
- Coverage: 0%
- Completed: 2026-12-23T18:03:03.674Z
