---
id: run-physical-device-auth-pki-a8eb60-007
scope: single
work_items:
  - id: attestation-in-csr-issuance
    intent: csr-certificate-issuance
    mode: confirm
    status: completed
    current_phase: review
    checkpoint_state: approved
    current_checkpoint: plan
current_item: null
status: completed
started: 2026-12-23T19:25:53.104Z
completed: 2026-12-23T19:32:19.039Z
---

# Run: run-physical-device-auth-pki-a8eb60-007

## Scope
single (1 work item)

## Work Items
1. **attestation-in-csr-issuance** (confirm) — completed


## Current Item
(all completed)

## Files Created
- `src/library/core/Contract/YubiKeyAttestationFiles.cs`: The certificates as supplied
- `src/library/core/Contract/CertificateAttestation.cs`: The stored result
- `src/library/data/Model/CertificateAttestationModel.cs`: Stored form
- `src/web/Shared/YubiKeyAttestationFields.razor(.cs)`: Section on Sign a CSR
- `src/web/Shared/YubiKeyDetails.razor(.cs)`: Details and warning
- `src/test/CsrAttestationTest.cs`: Issuing with an attestation
- `src/test/CertificateAttestationPersistenceTest.cs`: Storage
- `src/test/YubiKeyStandIn.cs`: Generated devices

## Files Modified
- `src/library/core/Contract/Certificate.cs`: Optional attestation
- `src/library/core/Contract/CsrIssueRequest.cs`: Optional attestation
- `src/library/core/Contract/YubiKeyAttestation.cs`: IsKeyAtRisk
- `src/library/core/Interface/Service/ICertificateService.cs`: CheckAttestation
- `src/library/service/CertificateService.cs`: Verifies and records the attestation
- `src/library/data/Model/CertificateModel.cs`: Optional sub-document
- `src/library/data/ModelMapProfile.cs`: Its mapping
- `src/web/Pages/SignCsr.razor(.cs)`: The attestation section
- `src/web/Pages/CertificateDetail.razor(.cs)`: The YubiKey card
- `src/web/ViewModels/CertificateViewModel.cs`: Attestation
- `src/test/`: Constructor argument, wiring and shared stand-in

## Decisions
(none)


## Summary

- Work items completed: 1
- Files created: 8
- Files modified: 11
- Tests added: 22
- Coverage: 0%
- Completed: 2026-12-23T19:32:19.039Z
