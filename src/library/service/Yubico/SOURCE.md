# Yubico certificates

These files are built into `Notary.Service`. A YubiKey attestation is accepted only if it leads back to one of them.

Downloaded unchanged from https://developers.yubico.com/PKI/ on 2026-12-23, and compared with the copies in [go-piv](https://github.com/go-piv/piv-go), which were identical.

| File | Contains | Used for firmware |
|------|----------|-------------------|
| `yubico-piv-ca-1.pem` | Yubico PIV Root CA Serial 263751 | Before 5.7.4 |
| `yubico-ca-1.pem` | Yubico Attestation Root 1 | 5.7.4 and later |
| `yubico-intermediate.pem` | The CAs below Yubico Attestation Root 1 | 5.7.4 and later |

SHA-256 fingerprints of the CAs that may issue a PIV device certificate, and of the new root:

| Certificate | Fingerprint |
|-------------|-------------|
| Yubico PIV Root CA Serial 263751 | `63ece914e54dd87915f34033c85af4c0696ba1512f8add66ced738331207b546` |
| Yubico Attestation Root 1 | `62760c6a6ef91679f454c8902b80fd009825b3f25da90f1fbace2ec6586cd5a8` |
| Yubico PIV Attestation A 1 | `6de693f05376f5d8ca29069261e1c8626c75d503bd2edbfd75354cad1f722870` |
| Yubico PIV Attestation B 1 | `2d55b7998f4e42569d6d8fa382b6dc77d1dacf07358b19701163892922b17052` |
| Yubico PIV Attestation B2 1 | `0c90b7d184a36edf50a35f9be935f0c5689bfdcfe5bdd073366cafb49061a440` |

## Updating

Yubico adds CAs for new devices, and attestations from those devices are refused until the files here are updated.

1. Download the files from the address above and compare them with an independent copy.
2. Replace the files, and update the tables here and the fingerprints in `YubicoTrustTest`.
