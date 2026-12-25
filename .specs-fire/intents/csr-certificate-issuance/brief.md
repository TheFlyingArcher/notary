---
id: csr-certificate-issuance
title: Issue certificates from a CSR for hardware-held keys
status: in_progress
created: 2026-12-22T00:00:00Z
---

# Intent: Issue certificates from a CSR for hardware-held keys

## Goal

Let Notary issue a certificate for a key it has never seen the private half of. The user uploads a PKCS #10 certificate signing request (CSR), typically made by a YubiKey or smart card, reviews it, and gets a certificate signed by a chosen CA.

## Users

Notary admins and writers who enroll hardware tokens for people or devices. The main motivation is learning how smart card authentication works end to end.

## Problem

Notary generates and stores every private key itself. A hardware token is only worthwhile when its key is generated on the device and cannot leave it, so today the only route is importing a PFX, which leaves a copy of the key outside the token.

## Success Criteria

- A CSR in PEM or DER form can be signed by a selected CA from a "Sign a CSR" page.
- Notary proves the requester holds the private key by verifying the CSR's own signature.
- The CSR's subject and alternative names prefill the form; the user can change them, and the form decides what is issued.
- Usages always come from the issuing CA's profile, never from the CSR.
- Only leaf certificates are issued; a CSR asking to be a CA is refused.
- The key strength rule, validity limits, CRL distribution point and revocation apply as they do to other certificates.
- No private key is stored for these certificates, and the pages say so and do not offer a PFX.
- A user principal name (UPN) is encoded the way Windows smart card logon expects.
- An optional YubiKey attestation can be checked to prove the key was generated on the device.
- A guide covers YubiKey enrollment through to an mTLS login.

## Constraints

- Follow the repo coding standards: `Result` for expected failures, positional records, BouncyCastle for X.509 work.
- Existing certificates and issuance behave as before, except for the UPN encoding fix.
- No database migration.
- CSRs and attestations are untrusted input: limit their size and never return parser details or a 500 for malformed ones.
- Hardware steps can only be verified by the user with a real YubiKey.

## Notes

Decisions from capture (2026-12-22): leaf certificates only; CSR names prefill an editable form; a separate page beside the existing create buttons; UPN fix, YubiKey guide and attestation are included.

Out of scope: signing subordinate CA CSRs, enrollment protocols (ACME, EST, SCEP), signing in to Notary with a certificate, FIDO2, Ed25519 keys, a per-CA "attestation required" policy, and storing CA keys in an HSM.

Findings from the code that shape the work:

- `CertificateDetail.razor.cs` shows "not found" when a certificate has no stored key.
- `KeySpecs.FromKey` identifies an EC curve by field size alone. That is safe for keys Notary makes, but a CSR on secp256k1 or a brainpool curve would be taken for a NIST curve.
- `SanKind.UserPrincipal` is written as a directoryName, which is wrong and expected to fail for a value such as `alice@example.com`.
- A P-384 CA can only issue P-384 and above, so a CA for YubiKeys is best on P-256 or RSA 3072.
