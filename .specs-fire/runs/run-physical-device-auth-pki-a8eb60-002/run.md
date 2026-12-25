---
id: run-physical-device-auth-pki-a8eb60-002
scope: single
work_items:
  - id: csr-parsing
    intent: csr-certificate-issuance
    mode: confirm
    status: completed
    current_phase: review
    checkpoint_state: approved
    current_checkpoint: plan
current_item: null
status: completed
started: 2026-12-23T01:03:02.476Z
completed: 2026-12-23T01:09:58.662Z
---

# Run: run-physical-device-auth-pki-a8eb60-002

## Scope
single (1 work item)

## Work Items
1. **csr-parsing** (confirm) — completed


## Current Item
(all completed)

## Files Created
- `src/library/core/Contract/CsrDetails.cs`: The parsed request
- `src/library/service/CsrParser.cs`: Parsing and checks
- `src/test/CsrParserTest.cs`: Parser tests

## Files Modified
- `src/library/service/KeySpecs.cs`: Identify curves by OID instead of size
- `src/test/LeafKeyStrengthTest.cs`: secp256k1 is not taken for P-256

## Decisions
- **Nesting limit**: Refuse DER nested more than 32 levels before BouncyCastle parses it (A 64 KB file of nested sequences overflows the stack and ends the process)
- **ROCA check**: Not included (Skipped by the user; YubiKey 5 and EC keys are unaffected)


## Summary

- Work items completed: 1
- Files created: 3
- Files modified: 2
- Tests added: 40
- Coverage: 79%
- Completed: 2026-12-23T01:09:58.662Z
