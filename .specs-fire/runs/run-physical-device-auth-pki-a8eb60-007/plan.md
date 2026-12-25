---
run: run-physical-device-auth-pki-a8eb60-007
work_item: attestation-in-csr-issuance
intent: csr-certificate-issuance
mode: confirm
checkpoint: plan
approved_at: 2026-12-23T19:27:10Z
---

# Implementation Plan: Use attestation when signing a CSR

## What the user sees

**Sign a CSR page.** Once a CSR has been read, the review form has an optional "YubiKey attestation" section with two boxes: the attestation certificate and the YubiKey's own certificate (slot f9). "Check attestation" shows the verified details, or why it was refused.

- With both boxes empty, everything works as today and nothing claims the key is in hardware.
- With either box filled, the attestation must pass, whether or not "Check attestation" was used. Otherwise nothing is issued and the reason is shown.

**Certificate detail page.** A "YubiKey" card shows the serial number, firmware, slot, PIN policy, touch policy and form factor. Certificates without an attestation have no card and keep the present message about the key being held outside Notary.

## Choices to approve

| Question | Choice | Why |
|----------|--------|-----|
| Files or pasting | Pasting only, for now | A stalled file upload ends the session (https://github.com/TheFlyingArcher/notary/issues/104). File buttons can be added with that fix |
| What is stored | The verified details and when they were checked, not the two certificates | It is all the page shows. The cost is that a stored attestation cannot be checked again later |
| Elliptic curve key on firmware before 5.7 | Issue it, and show a warning on both pages | Someone who has the YubiKey, its PIN and special equipment could extract such a key (YSA-2024-03). The attestation is still genuine, so refusing seems too strict |
| Serial number in the certificate | Never | Everyone who sees the certificate could track the device |
| Who sees the details | Anyone who may view the certificate | The same as its other details |

## Steps

1. **Service.** Add an optional attestation to `CsrIssueRequest`, and `CheckAttestation` for the page's preview. `IssueFromCsrAsync` verifies the attestation itself, against the CSR it has just read, before anything is created.
2. **Storage.** Add an optional sub-document to `CertificateModel` with its mapping. No migration: older certificates load with none.
3. **Pages.** The section on Sign a CSR, and the card on the detail page. Changing either box after a check clears the shown result.
4. **Tests**, then try the pages in the throwaway host, using a generated YubiKey stand-in.

## Files to Create

| File | Purpose |
|------|---------|
| `src/library/core/Contract/YubiKeyAttestationFiles.cs` | The two certificates as supplied |
| `src/library/core/Contract/CertificateAttestation.cs` | The stored details and when they were checked |
| `src/library/data/Model/CertificateAttestationModel.cs` | Stored form |
| `src/web/Shared/YubiKeyAttestationFields.razor(.cs)` | The section on the page |
| `src/web/Shared/YubiKeyDetails.razor(.cs)` | The details and warning, used by both pages |
| `src/test/CsrAttestationTest.cs` | Issuing with an attestation, and every refusal |
| `src/test/CertificateAttestationPersistenceTest.cs` | Saving and loading, with and without one |
| `src/test/YubiKeyStandIn.cs` | The generated devices, moved from the verifier tests to share |

## Files to Modify

| File | Changes |
|------|---------|
| `src/library/core/Contract/Certificate.cs`, `CsrIssueRequest.cs` | Optional attestation |
| `src/library/core/Interface/Service/ICertificateService.cs`, `src/library/service/CertificateService.cs` | Step 1; the service takes the verifier |
| `src/library/data/Model/CertificateModel.cs`, `src/library/data/ModelMapProfile.cs` | Step 2 |
| `src/web/Pages/SignCsr.razor(.cs)`, `CertificateDetail.razor(.cs)`, `src/web/ViewModels/CertificateViewModel.cs` | Step 3 |
| `src/test/NotaryAuthorizationWiringTest.cs` | `CheckAttestation` is denied without `CertificateCreate` |
| Test files that construct `CertificateService` | Extra argument in setup |

## Tests

- **Issued**: with an attestation the details are saved; without one the certificate has none; neither the serial number nor any attestation extension is in the issued certificate.
- **Refused, with nothing saved**: only one of the two certificates; an attestation for another key; an untrusted device; damaged input.
- **Issuing does not rely on the preview**: a request that was never checked, or was changed after the check, is verified.
- **Storage**: details survive saving and loading, including unknown policies and no form factor; an older document without them loads.
- **Warning**: shown for an elliptic curve key on firmware 5.6, but not for RSA, nor on 5.7.
- **Other certificates**: ordinary, self-signed and CA certificates never have an attestation.

## UAT

Without a YubiKey:
1. Sign a pasted CSR with both boxes empty. It works as before.
2. Paste random text into one box. It is refused, and nothing is issued.
3. Paste the real published pair that is in the verifier tests. It is refused because it is for a different key, which shows that it was recognized as genuine first.

A successful attestation needs the real YubiKey. Until then it is tested only with generated devices, so that part of UAT stays open.
