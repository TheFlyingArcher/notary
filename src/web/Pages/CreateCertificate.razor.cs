using System;
using Microsoft.AspNetCore.Components;
using MudBlazor;

using Notary;
using C = Notary.Contract;
using Notary.Interface.Service;
using Notary.Loading;
using Notary.Profiles;
using Notary.Security;
using Notary.Validity;
using Notary.Web.ViewModels;
using Notary.Web.Shared;

namespace Notary.Web.Pages;

public partial class CreateCertificate : ComponentBase
{
    private MudForm form;
    private bool _isLoading = true;
    private bool success;
    private bool _submitAttempted;
    private string? _issuerProblem;
    private string[] errors = { };

    protected override async Task OnInitializedAsync()
    {
        _isLoading = true;

        // Only a CA that can currently issue leaf certificates is eligible (not revoked, not a Root)
        var eligible = await LoadingTracker.RunAsync(() => CertificateAuthorityService.GetLeafIssuingAuthoritiesAsync());
        var ca = string.IsNullOrEmpty(CaSlug) ? null : eligible.FirstOrDefault(c => c.Slug == CaSlug);

        if (ca == null)
        {
            Snackbar.Add("Select a certificate authority that can issue certificates first.", Severity.Warning);
            NavigationManager.NavigateTo("certificates");
            return;
        }

        var issuerCheck = await LoadingTracker.RunAsync(() => CertificateService.CheckIssuerAsync(ca.CertificateSlug));
        if (issuerCheck.IsSuccess)
            ApplyCa(ca);
        else
            _issuerProblem = issuerCheck.Error;

        _isLoading = false;
    }

    private void ApplyCa(C.CertificateAuthority ca)
    {
        ViewModel.SelectedCa = ca;

        ViewModel.Subject.Country = ca.DistinguishedName.Country;
        ViewModel.Subject.Locale = ca.DistinguishedName.Locale;
        ViewModel.Subject.Organization = ca.DistinguishedName.Organization;
        ViewModel.Subject.OrganizationalUnit = ca.DistinguishedName.OrganizationalUnit;
        ViewModel.Subject.StateProvince = ca.DistinguishedName.StateProvince;

        ViewModel.KeyAlgorithm = ca.KeyAlgorithm;
        if (ca.KeyAlgorithm == Algorithm.RSA && ca.KeyLength.HasValue)
            ViewModel.KeySize = ca.KeyLength.Value;
        else if (ca.KeyAlgorithm == Algorithm.EllipticCurve && ca.KeyCurve.HasValue)
            ViewModel.Curve = ca.KeyCurve.Value;
        else
            throw new InvalidCastException("Invalid values for either key size or key curve");

        ViewModel.RefreshUsages();
        ViewModel.RefreshValidity();
    }

    private KeySpec? IssuerKey => ViewModel.IssuerKey;

    private IReadOnlyList<int> AllowedRsaLengths => KeyOptions.AllowedRsaLengths(IssuerKey!);

    private IReadOnlyList<EllipticCurve> AllowedCurves => KeyOptions.AllowedCurves(IssuerKey!);

    private bool RsaOffered => AllowedRsaLengths.Count > 0;

    private bool EllipticCurveOffered => AllowedCurves.Count > 0;

    private string IssuerKeyText => IssuerKey == null ? string.Empty : KeyOptions.DescribeIssuer(IssuerKey);

    private string KeyFloorText => IssuerKey == null ? string.Empty : KeyOptions.Describe(IssuerKey);

    private static string RsaLabel(int length) => KeyOptions.Label(new KeySpec(Algorithm.RSA, null, length));

    private static string CurveLabel(EllipticCurve curve) => KeyOptions.Label(new KeySpec(Algorithm.EllipticCurve, curve, null));

    private string? RsaRelation(int length) => RelationText(new KeySpec(Algorithm.RSA, null, length));

    private string? CurveRelation(EllipticCurve curve) => RelationText(new KeySpec(Algorithm.EllipticCurve, curve, null));

    private string? RelationText(KeySpec candidate)
    {
        var relation = IssuerKey == null ? null : KeyOptions.Relate(IssuerKey, candidate);
        return relation.HasValue ? KeyOptions.RelationText(relation.Value) : null;
    }

    // Switching key type keeps the form valid: take the weakest allowed size or curve of the new type if the current one is
    // not offered, then let the usages follow the key (an EC key cannot encipher, and a purpose CA sets usages per key type)
    private void OnKeyAlgorithmChanged()
    {
        if (ViewModel.KeyAlgorithm == Algorithm.RSA && RsaOffered && !AllowedRsaLengths.Contains(ViewModel.KeySize))
            ViewModel.KeySize = AllowedRsaLengths[0];
        else if (ViewModel.KeyAlgorithm == Algorithm.EllipticCurve && EllipticCurveOffered && !AllowedCurves.Contains(ViewModel.Curve))
            ViewModel.Curve = AllowedCurves[0];

        ViewModel.RefreshUsages();
    }

    private bool KeyUsageMissing => _submitAttempted && ViewModel.SelectedCertificateKeyUsage.Count == 0;

    private async Task OnSubmitAsync()
    {
        _submitAttempted = true;
        // Drop usages the key cannot carry before checking that some remain
        ViewModel.DropUnavailableKeyUsages();
        await form.Validate();

        // An empty Key Usage extension is invalid (RFC 5280), so at least one usage is required
        if (!success || KeyUsageMissing)
            return;

        DateTime notBefore = DateTime.UtcNow;
        DateTime notAfter = ViewModel.SelectedPeriod.AddTo(notBefore);
        var request = new C.CertificateRequest
        {
            CertificateKeyUsageFlags = ViewModel.SelectedCertificateKeyUsage,
            IsCaCertificate = false,
            KeyAlgorithm = ViewModel.KeyAlgorithm,
            Name = ViewModel.Name,
            NotAfter = notAfter,
            NotBefore = notBefore,
            ExtendedKeyUsages = ViewModel.SelectedExKeyUsages,
            Subject = ViewModel.Subject,
            SubjectAlternativeNames = ViewModel.SubjectAlternativeNames
        };

        if (ViewModel.KeyAlgorithm == Algorithm.RSA)
            request.KeySize = ViewModel.KeySize;
        else if (ViewModel.KeyAlgorithm == Algorithm.EllipticCurve)
            request.Curve = ViewModel.Curve;

        request.ParentCertificateSlug = ViewModel.SelectedCa != null ? ViewModel.SelectedCa.CertificateSlug : null;

        _isLoading = true;
        var result = await LoadingTracker.RunAsync(() => Task.Run(async () => await CertificateService.IssueCertificateAsync(request)));
        _isLoading = false;

        if (!result.IsSuccess)
        {
            Snackbar.Add(result.Error, Severity.Error);
            return;
        }

        NavigationManager.NavigateTo("certificates");
    }

    [SupplyParameterFromQuery(Name = "ca")]
    public string CaSlug { get; set; }

    [Inject]
    public ILoadingTracker LoadingTracker { get; set; } = default!;

    [Inject]
    public ICertificateService CertificateService { get; set; }

    [Inject]
    public ICertificateAuthorityService CertificateAuthorityService { get; set; }

    [Inject]
    public ISnackbar Snackbar { get; set; }

    [Inject]
    public NavigationManager NavigationManager { get; set; }

    public CreateCertificateViewModel ViewModel { get; set; } = new();
}
