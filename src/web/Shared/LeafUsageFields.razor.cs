using Microsoft.AspNetCore.Components;
using Notary.Profiles;
using Notary.Web.ViewModels;

namespace Notary.Web.Shared;

/// <summary>
/// The usages of a certificate issued by a CA: stated when the CA's purpose fixes them, otherwise chosen
/// </summary>
public partial class LeafUsageFields : ComponentBase
{
    private int _selectedCertKeyUsage = 0;
    private string _selectedExKeyUsage = string.Empty;

    [Parameter, EditorRequired]
    public CreateCertificateViewModel ViewModel { get; set; } = default!;

    /// <summary>
    /// Whether to report that no key usage has been chosen
    /// </summary>
    [Parameter]
    public bool KeyUsageMissing { get; set; }

    private string UsageNote
    {
        get
        {
            var profile = ViewModel.IssuerProfile;
            if (profile == null)
                return string.Empty;

            string keyUsages = string.Join(", ", profile.GetLeafKeyUsages(ViewModel.KeyAlgorithm).Select(u =>
                ViewModel.CertificateKeyUsages.TryGetValue((int)u, out var name) ? name : u.ToString()));
            string extendedKeyUsages = string.Join(", ", profile.LeafExtendedKeyUsages.Select(oid =>
                ViewModel.ExtendedKeyUsages.TryGetValue(oid, out var name) ? name : KeyPurposeOids.GetName(oid)));

            return $"Usages are set by the {profile.DisplayName} CA. Key usages: {keyUsages}. Extended key usages: {extendedKeyUsages}.";
        }
    }
}
