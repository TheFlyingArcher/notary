using System;

namespace Notary.Contract;

/// <summary>
/// What a verified attestation says about a key: it was generated in this slot of this genuine YubiKey
/// </summary>
/// <param name="Serial">The YubiKey's serial number</param>
/// <param name="Firmware">The YubiKey's firmware version</param>
/// <param name="Slot">The PIV slot that holds the key, in lowercase hexadecimal, for example "9a"</param>
/// <param name="PinPolicy">When the key needs the PIN</param>
/// <param name="TouchPolicy">When the key needs a touch</param>
/// <param name="FormFactor">The model's shape and connector; null when the YubiKey does not say</param>
public sealed record YubiKeyAttestation(
    long Serial,
    Version Firmware,
    string Slot,
    PivPinPolicy PinPolicy,
    PivTouchPolicy TouchPolicy,
    YubiKeyFormFactor? FormFactor)
{
    private static readonly Version _fixedFirmware = new(5, 7);

    /// <summary>
    /// Whether someone with the YubiKey and special equipment could extract this key. Elliptic curve keys on firmware
    /// before 5.7 are affected (YSA-2024-03)
    /// </summary>
    /// <param name="keyAlgorithm">The type of the attested key</param>
    public bool IsKeyAtRisk(Algorithm keyAlgorithm) => keyAlgorithm == Algorithm.EllipticCurve && Firmware < _fixedFirmware;
}

/// <summary>
/// When a PIV key needs the PIN. The values are those in the attestation
/// </summary>
public enum PivPinPolicy
{
    /// <summary>
    /// A value this version of Notary does not know
    /// </summary>
    Unknown = 0,
    Never = 1,
    /// <summary>
    /// Once per session
    /// </summary>
    Once = 2,
    Always = 3,
    /// <summary>
    /// A fingerprint or the PIN, once per session
    /// </summary>
    MatchOnce = 4,
    /// <summary>
    /// A fingerprint or the PIN, every time
    /// </summary>
    MatchAlways = 5
}

/// <summary>
/// When a PIV key needs a touch. The values are those in the attestation
/// </summary>
public enum PivTouchPolicy
{
    /// <summary>
    /// A value this version of Notary does not know
    /// </summary>
    Unknown = 0,
    Never = 1,
    Always = 2,
    /// <summary>
    /// A touch counts for 15 seconds
    /// </summary>
    Cached = 3
}

/// <summary>
/// The shape and connector of a YubiKey. The values are those in the attestation, without the FIPS mark
/// </summary>
public enum YubiKeyFormFactor
{
    /// <summary>
    /// A value this version of Notary does not know
    /// </summary>
    Unknown = 0,
    UsbAKeychain = 1,
    UsbANano = 2,
    UsbCKeychain = 3,
    UsbCNano = 4,
    UsbCLightning = 5
}
