using Notary.Contract;

namespace Notary.Interface.Service;

/// <summary>
/// Checks YubiKey PIV attestations
/// </summary>
public interface IYubiKeyAttestationVerifier
{
    /// <summary>
    /// Check that a key was generated on a genuine YubiKey. Works offline
    /// </summary>
    /// <param name="attestation">The attestation certificate that the YubiKey made for the key, PEM or DER</param>
    /// <param name="device">The YubiKey's own certificate, from slot f9, PEM or DER</param>
    /// <param name="publicKey">The key it must be about, as a DER SubjectPublicKeyInfo</param>
    /// <returns>What the attestation says, or a failure saying why it was refused</returns>
    Result<YubiKeyAttestation> Verify(byte[] attestation, byte[] device, byte[] publicKey);
}
