---
run: run-physical-device-auth-pki-a8eb60-002
work_item: csr-parsing
intent: csr-certificate-issuance
generated: 2026-12-23T02:05:00Z
mode: confirm
---

# Implementation Walkthrough: Parse and validate a CSR

## Summary

`CsrParser.Parse` turns an untrusted CSR into `CsrDetails`, or an Invalid result with a reason the user can act on. Nothing calls it yet; csr-issuance-service is next to use it.

## Files Changed

| File | Changes |
|------|---------|
| `src/library/core/Contract/CsrDetails.cs` | New: the parsed request |
| `src/library/service/CsrParser.cs` | New: parsing and checks |
| `src/library/service/KeySpecs.cs` | Identifies curves by OID, not size |
| `src/test/CsrParserTest.cs` | New: parser tests |
| `src/test/LeafKeyStrengthTest.cs` | secp256k1 case |

## Decisions Made

| Decision | Choice | Rationale |
|----------|--------|-----------|
| Nesting limit | 32 levels, checked before BouncyCastle parses | Nested sequences overflow its stack, which no `catch` can stop |
| ROCA check | Not included | Skipped by the user |

## Deviations from Plan

The nesting check was added. The problem was found by a trial at the start of the run: 16,000 nested sequences in a 64 KB file ended the process.

## How to Verify

`dotnet test src/test --filter "FullyQualifiedName~CsrParserTest"`. There is nothing to see in the app yet.
