using System;

namespace Notary.Contract;

/// <summary>
/// The verified proof, recorded when a certificate was issued, that its private key is on a YubiKey
/// </summary>
/// <param name="YubiKey">What the attestation said</param>
/// <param name="VerifiedAt">When Notary checked it, in UTC</param>
public sealed record CertificateAttestation(YubiKeyAttestation YubiKey, DateTime VerifiedAt);
