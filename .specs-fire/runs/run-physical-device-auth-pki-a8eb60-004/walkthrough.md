---
run: run-physical-device-auth-pki-a8eb60-004
work_item: csr-issuance-service
intent: csr-certificate-issuance
generated: 2026-12-23T17:16:01Z
mode: validate
---

# Implementation Walkthrough: Issue a certificate from a CSR

## Summary

`IssueFromCsrAsync` signs a certificate for the public key in a CSR, with no private key stored. All issuance now refuses a CA that is not in force, or that sits below one that is not.

## Where to look

| Code in `CertificateService` | What it does |
|------|------|
| `IssueFromCsrAsync` | The checks in order, then sign, compare keys, save |
| `CheckIssuerStatusAsync` | Walks from the issuer to its root |
| `ResolveCsrUsages` | Usages from the profile or the caller |
| `CheckKeyMayBeCertifiedAsync` | Refuses CA keys and compromised keys |
| `GetIssuerAsync`, `BuildCertificateAsync` | Shared by both ways of issuing |

## Deviations from Plan

- `IssuanceHarness.cs` was added so the two new test classes share their setup.

## UAT

1. Create an ordinary certificate, a self-signed certificate and a CA under an existing root: all work as before.
2. Optional: put a root on hold, then try to issue from a CA below it. It is refused with a message naming the root. Reinstate the root and it works again.
