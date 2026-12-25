namespace Notary.Contract;

/// <summary>
/// The two certificates that show a key was generated on a YubiKey, as supplied and not yet checked
/// </summary>
/// <param name="Attestation">The attestation certificate that the YubiKey made for the key, PEM or DER</param>
/// <param name="Device">The YubiKey's own certificate, from slot f9, PEM or DER</param>
public sealed record YubiKeyAttestationFiles(byte[] Attestation, byte[] Device);
