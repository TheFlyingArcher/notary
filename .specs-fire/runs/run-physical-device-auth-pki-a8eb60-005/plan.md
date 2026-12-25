---
run: run-physical-device-auth-pki-a8eb60-005
work_item: sign-csr-page
intent: csr-certificate-issuance
mode: confirm
checkpoint: plan
approved_at: 2026-12-23T17:27:24Z
---

# Implementation Plan: Sign a CSR page

## The page

`/certificates/sign-csr?ca={slug}`, opened by a "Sign a CSR" button beside "Create Certificate". Admins and writers only.

**Step 1: provide the CSR.** Upload a file or paste the text, then choose "Read CSR". A CSR Notary refuses shows the reason on the page, and another can be tried.

**Step 2: review and issue.**

| Part | Behavior |
|------|----------|
| Key type, security level, fingerprint | Read-only, from the CSR |
| Key weaker than the CA | An error is shown and Submit is disabled |
| Parts of the CSR that will not carry over | Listed |
| Common name, organization and so on | Filled from the CSR, all editable. Fields the CSR leaves out stay empty |
| Alternative names | Filled from the CSR; can be added and removed |
| Display name in Notary | Starts as the common name |
| Usages and expiration | As on Create Certificate |
| "Use a different CSR" | Returns to step 1 |

After issuing, the new certificate's detail page opens. This is where the "held outside Notary" messages from the earlier item first appear.

## Decisions

| Question | Choice | Why |
|----------|--------|-----|
| Organization fields | From the CSR, not the CA | Create Certificate copies them from the CA and locks them. Here you asked to edit what the CSR says |
| Size limits | 64 KB for a file, 16,000 characters for pasted text | The parser's limit is 64 KB. Blazor drops the connection for a message over 32 KB, so pasted text needs a lower one. An RSA 8192 CSR is about 3,000 characters |
| Shared form parts | Move the alternative names list and the usages section out of Create Certificate into components both pages use | Avoids two copies of the rules. Create Certificate should look and work the same |
| Where logic lives | Decisions that can be wrong go in core, where they are tested | The test project does not reference the web app |

## Two additions beyond the work item

1. **A CA that cannot issue.** I suggested hiding expired CAs, and CAs below one on hold, from the CA list. That list also chooses which certificates the Certificates page shows, so hiding a CA would hide its certificates too. Instead, Create Certificate and Sign a CSR check the CA when they open and show the reason in place of the form.
2. **Invalid alternative names.** Tried against today's code: an IP address that is not one throws an error after a private key has been saved, and an empty DNS name is issued. A CSR or a typo could bring either in. The service will refuse empty names, invalid IP addresses, and DNS, e-mail and URI names with non-ASCII characters, before anything is saved. This applies to all issuance.

## Files to Create

| File | Purpose |
|------|---------|
| `src/web/Pages/SignCsr.razor(.cs)` | The page |
| `src/web/Shared/AlternativeNameList.razor(.cs)` | Alternative names list with add and remove |
| `src/web/Shared/LeafUsageFields.razor(.cs)` | Usages, fixed by the CA or chosen |
| `src/library/core/AlternativeNames.cs` | Checks on alternative names |
| `src/test/AlternativeNamesTest.cs` | Its tests |

## Files to Modify

| File | Changes |
|------|---------|
| `src/library/core/Interface/Service/ICertificateService.cs`, `src/library/service/CertificateService.cs` | `CheckIssuerAsync(certificateSlug)`, which uses the existing chain check; check alternative names |
| `src/web/Pages/Certificates.razor(.cs)` | The button |
| `src/web/Pages/CreateCertificate.razor(.cs)` | Use the shared components; show why a CA cannot issue |
| `src/test/IssuerStatusTest.cs`, `src/test/NotaryAuthorizationWiringTest.cs` | The new operation |

## Tests

- Alternative names: each kind valid and invalid; refused before a key is made; the same for a CSR.
- `CheckIssuerAsync`: healthy, revoked, on hold above, expired; who may call it.
- Full suite, web build and format check.
- The pages have no component tests in this repo. I cannot sign in to the running app, so the page itself is checked by your UAT.

## UAT

I will supply commands that make an OpenSSL CSR, and steps covering a good CSR, a weak key, a damaged CSR, a file that is not a CSR, and Create Certificate as before.
