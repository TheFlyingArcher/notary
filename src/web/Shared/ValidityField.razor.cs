using Microsoft.AspNetCore.Components;
using Notary.Web.ViewModels;

namespace Notary.Web.Shared;

/// <summary>
/// Chooses how long a certificate issued by a CA is valid
/// </summary>
public partial class ValidityField : ComponentBase
{
    [Parameter, EditorRequired]
    public CreateCertificateViewModel ViewModel { get; set; } = default!;

    private bool AnyAllowed => ViewModel.ValidityOptions.Any(o => o.IsAllowed);

    private string HelperText => AnyAllowed
        ? "Choose how long the certificate is valid. It cannot outlive its issuing CA."
        : "No validity period fits within the issuing CA's remaining lifetime.";
}
