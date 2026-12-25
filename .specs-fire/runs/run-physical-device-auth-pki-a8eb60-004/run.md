---
id: run-physical-device-auth-pki-a8eb60-004
scope: single
work_items:
  - id: csr-issuance-service
    intent: csr-certificate-issuance
    mode: validate
    status: completed
    current_phase: review
    checkpoint_state: approved
    current_checkpoint: plan
current_item: null
status: completed
started: 2026-12-23T17:06:08.539Z
completed: 2026-12-23T17:16:02.290Z
---

# Run: run-physical-device-auth-pki-a8eb60-004

## Scope
single (1 work item)

## Work Items
1. **csr-issuance-service** (validate) — completed


## Current Item
(all completed)

## Files Created
- `src/library/core/Contract/CsrIssueRequest.cs`: The request
- `src/library/service/PublicKeys.cs`: Compare public keys by value
- `src/test/IssuanceHarness.cs`: Shared issuing setup for tests
- `src/test/IssuerStatusTest.cs`: Issuer checks on ordinary issuance and new CAs
- `src/test/CsrIssuanceTest.cs`: Issuing from a CSR and every refusal

## Files Modified
- `src/library/core/Interface/Service/ICertificateService.cs`: ReadCsr and IssueFromCsrAsync
- `src/library/service/CertificateService.cs`: Issuer checks, shared steps, CSR issuance
- `src/test/NotaryAuthorizationWiringTest.cs`: CSR operations need CertificateCreate
- `src/test (8 files)`: Extra constructor argument in setup

## Decisions
(none)


## Summary

- Work items completed: 1
- Files created: 5
- Files modified: 4
- Tests added: 47
- Coverage: 0%
- Completed: 2026-12-23T17:16:02.290Z
