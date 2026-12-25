---
run: run-physical-device-auth-pki-a8eb60-003
work_item: certificates-without-stored-key
intent: csr-certificate-issuance
mode: confirm
checkpoint: plan
approved_at: 2026-12-23T16:56:48Z
---

# Implementation Plan: Support certificates with no stored private key

## Approach

An empty `KeySlug` means the private key is held outside Notary. `Certificate` gets a read-only `HasStoredKey` property for this, so each caller does not repeat the test.

### Detail page

| Certificate | Today | After |
|---|---|---|
| Has a stored key | Opens; key details from the key record | Unchanged |
| No `KeySlug` | "Not found" | Opens; key type and size read from the certificate; an information message says the private key is held outside Notary |
| Has a `KeySlug`, but that key is missing | "Not found" | Opens; key details from the certificate; a warning says the key is missing from Notary's storage |

The third row goes slightly beyond the work item. "Not found" is misleading there, because the certificate exists and only its key is missing.

`CertificateKeyReader.Read(pem)` in core returns a `Result<KeySpec>` using .NET's certificate classes. If the key cannot be read, for example from an old certificate with explicit curve parameters, the page still opens without the key details.

### Download

- `CertificateDownloadCatalog.ForCertificate(isCaCertificate, hasStoredKey)` leaves out the PFX when either rule excludes it.
- `DownloadCertificateDialog` gets a required `HasStoredKey` parameter and a line explaining why there is no private key bundle. All four places that open it pass the value.
- `ExportPkcs12Async` refuses a certificate with no `KeySlug` with its own message. It stays an `InvalidOperationException`, as the CA refusal beside it does, because the dialog never offers the option.

### Storage

No schema change or migration. `key_slug` is stored as null, as `iss_slug` already is for self-signed certificates, and its index is not unique. The contract's JSON attribute for `KeySlug` changes from Always to AllowNull.

## Files to Create

| File | Purpose |
|------|---------|
| `src/library/core/CertificateKeyReader.cs` | Reads key type and size from a certificate |
| `src/test/CertificateWithoutStoredKeyTest.cs` | Export, chain, revocation and CRL for such a certificate |
| `src/test/CertificateKeyReaderTest.cs` | RSA, each curve, and unreadable input |

## Files to Modify

| File | Changes |
|------|---------|
| `src/library/core/Contract/Certificate.cs` | `HasStoredKey`; allow a null `KeySlug` |
| `src/library/core/Download/CertificateDownloadCatalog.cs` | Leave out the PFX when no key is stored |
| `src/library/service/CertificateService.cs` | Refuse PKCS #12 without a stored key |
| `src/web/Pages/CertificateDetail.razor(.cs)` | Three cases above; pass the value to the dialog |
| `src/web/Pages/Certificates.razor(.cs)`, `CertificateAuthorities.razor.cs` | Pass the value to the dialog |
| `src/web/Shared/DownloadCertificateDialog.razor(.cs)` | New parameter and explanation |
| `src/web/ViewModels/CertificateViewModel.cs`, `IssuedCertificateRow.cs` | Carry the value |
| `src/test/CertificateDownloadCatalogTest.cs` | Combinations of CA and stored key |

## Tests

- PKCS #12 is refused with a clear message; DER, PEM and both PKCS #7 formats still work.
- The certificate can be revoked and appears in its CA's CRL, and it is listed under its CA.
- A `KeySlug` whose key is missing keeps its existing export error.
- The AutoMapper round trip keeps a null `KeySlug`.
- The Razor pages have no component tests in this repo, so they are checked by building and by UAT.

## UAT

Existing certificates should look and download as before. No page can create a certificate without a stored key until "Sign a CSR" exists, so the new messages get their UAT with that item.
