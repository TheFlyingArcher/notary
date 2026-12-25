---
id: run-physical-device-auth-pki-a8eb60-001
scope: single
work_items:
  - id: upn-san-encoding
    intent: csr-certificate-issuance
    mode: confirm
    status: completed
    current_phase: review
    checkpoint_state: approved
    current_checkpoint: plan
current_item: null
status: completed
started: 2026-12-23T00:39:41.808Z
completed: 2026-12-23T00:52:33.823Z
---

# Run: run-physical-device-auth-pki-a8eb60-001

## Scope
single (1 work item)

## Work Items
1. **upn-san-encoding** (confirm) — completed


## Current Item
(all completed)

## Files Created
- `src/library/core/UserPrincipalName.cs`: UPN OID and validation
- `src/test/SubjectAlternativeNameTest.cs`: SAN encoding and rejection tests

## Files Modified
- `src/library/service/CertificateService.cs`: Check UPNs before issuing and encode them as otherName

## Decisions
- **UPN validation**: One @, text on both sides, no whitespace or control characters (Catches mistakes without rejecting single-label or non-ASCII names)


## Summary

- Work items completed: 1
- Files created: 2
- Files modified: 1
- Tests added: 13
- Coverage: 78%
- Completed: 2026-12-23T00:52:33.823Z
