---
id: run-physical-device-auth-pki-a8eb60-006
scope: single
work_items:
  - id: yubikey-attestation-verifier
    intent: csr-certificate-issuance
    mode: validate
    status: completed
    current_phase: review
    checkpoint_state: approved
    current_checkpoint: plan
current_item: null
status: completed
started: 2026-12-23T18:50:43.841Z
completed: 2026-12-23T18:59:00.396Z
---

# Run: run-physical-device-auth-pki-a8eb60-006

## Scope
single (1 work item)

## Work Items
1. **yubikey-attestation-verifier** (validate) — completed


## Current Item
(all completed)

## Files Created
- `src/library/core/Contract/YubiKeyAttestation.cs`: Result and enums
- `src/library/core/Interface/Service/IYubiKeyAttestationVerifier.cs`: The interface
- `src/library/service/YubiKeyAttestationVerifier.cs`: The checks
- `src/library/service/YubicoTrust.cs`: Bundled CAs
- `src/library/service/UntrustedDer.cs`: Shared reading of untrusted input
- `src/library/service/Yubico/`: Yubico certificates and their source
- `src/test/YubiKeyAttestationVerifierTest.cs`: Verifier tests
- `src/test/YubicoTrustTest.cs`: Bundled certificate tests

## Files Modified
- `src/library/service/CsrParser.cs`: Uses UntrustedDer
- `src/library/service/Notary.Service.csproj`: Embeds the certificates
- `src/library/service/IocRegistrations.cs`: Registers the verifier
- `src/test/NotaryAuthorizationWiringTest.cs`: The verifier resolves

## Decisions
(none)


## Summary

- Work items completed: 1
- Files created: 8
- Files modified: 4
- Tests added: 73
- Coverage: 0%
- Completed: 2026-12-23T18:59:00.396Z
