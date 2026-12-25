using Microsoft.AspNetCore.Components;
using Notary.Contract;

namespace Notary.Web.Shared;

/// <summary>
/// Shows what a verified attestation says about the YubiKey that holds a key
/// </summary>
public partial class YubiKeyDetails : ComponentBase
{
    [Parameter, EditorRequired]
    public YubiKeyAttestation Attestation { get; set; } = default!;

    /// <summary>
    /// The type of the attested key, which decides whether older firmware puts it at risk
    /// </summary>
    [Parameter, EditorRequired]
    public Algorithm KeyAlgorithm { get; set; }

    /// <summary>
    /// When the attestation was checked, in UTC; null leaves it out
    /// </summary>
    [Parameter]
    public DateTime? VerifiedAt { get; set; }

    private IEnumerable<(string Label, string Value)> Rows
    {
        get
        {
            yield return ("Serial number", $"{Attestation.Serial}");
            yield return ("Firmware", $"{Attestation.Firmware}");
            yield return ("Slot", SlotName(Attestation.Slot));
            yield return ("PIN", PinName(Attestation.PinPolicy));
            yield return ("Touch", TouchName(Attestation.TouchPolicy));
            yield return ("Model", FormName(Attestation.FormFactor));

            if (VerifiedAt is { } verified)
                yield return ("Checked by Notary", $"{verified} UTC");
        }
    }

    private static string SlotName(string slot) => slot switch
    {
        "9a" => "9a (authentication)",
        "9c" => "9c (digital signature)",
        "9d" => "9d (key management)",
        "9e" => "9e (card authentication)",
        _ => $"{slot} (retired key management)"
    };

    private static string PinName(PivPinPolicy policy) => policy switch
    {
        PivPinPolicy.Never => "Never needed",
        PivPinPolicy.Once => "Once per session",
        PivPinPolicy.Always => "Every time",
        PivPinPolicy.MatchOnce => "PIN or fingerprint, once per session",
        PivPinPolicy.MatchAlways => "PIN or fingerprint, every time",
        _ => "Unknown"
    };

    private static string TouchName(PivTouchPolicy policy) => policy switch
    {
        PivTouchPolicy.Never => "Never needed",
        PivTouchPolicy.Always => "Every time",
        PivTouchPolicy.Cached => "Needed, then remembered for 15 seconds",
        _ => "Unknown"
    };

    private static string FormName(YubiKeyFormFactor? form) => form switch
    {
        YubiKeyFormFactor.UsbAKeychain => "USB-A keychain",
        YubiKeyFormFactor.UsbANano => "USB-A Nano",
        YubiKeyFormFactor.UsbCKeychain => "USB-C keychain",
        YubiKeyFormFactor.UsbCNano => "USB-C Nano",
        YubiKeyFormFactor.UsbCLightning => "USB-C and Lightning",
        null => "Not given",
        _ => "Unknown"
    };
}
