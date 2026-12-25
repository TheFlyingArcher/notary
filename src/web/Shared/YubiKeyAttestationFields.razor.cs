using System.Text;
using Microsoft.AspNetCore.Components;
using Notary.Contract;
using Notary.Interface.Service;

namespace Notary.Web.Shared;

/// <summary>
/// Takes the optional proof that a CSR's key is on a YubiKey, and shows what it says
/// </summary>
public partial class YubiKeyAttestationFields : ComponentBase
{
    // The text arrives as one message, and Blazor drops the connection if one is over 32 KB
    private const int MaxPastedLength = 16_000;

    private string _attestation = string.Empty;
    private string _device = string.Empty;
    private Result<YubiKeyAttestation>? _result;

    /// <summary>
    /// The CSR that the attestation must match
    /// </summary>
    [Parameter, EditorRequired]
    public byte[] Csr { get; set; } = [];

    /// <summary>
    /// The type of the CSR's key
    /// </summary>
    [Parameter, EditorRequired]
    public Algorithm KeyAlgorithm { get; set; }

    [Inject]
    public ICertificateService CertificateService { get; set; } = default!;

    /// <summary>
    /// What to send when issuing: null only when both boxes are empty, so that half an attestation is refused, not ignored
    /// </summary>
    public YubiKeyAttestationFiles? Files =>
        string.IsNullOrWhiteSpace(_attestation) && string.IsNullOrWhiteSpace(_device)
            ? null
            : new YubiKeyAttestationFiles(ToBytes(_attestation), ToBytes(_device));

    private void OnAttestationChanged(string value)
    {
        _attestation = value;
        _result = null;
    }

    private void OnDeviceChanged(string value)
    {
        _device = value;
        _result = null;
    }

    private void OnCheckClick()
    {
        if (Files is { } files)
            _result = CertificateService.CheckAttestation(Csr, files);
    }

    private static byte[] ToBytes(string? text) => string.IsNullOrWhiteSpace(text) ? [] : Encoding.UTF8.GetBytes(text);
}
