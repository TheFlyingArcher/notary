using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using MudBlazor;

using Notary.Contract;
using Notary.Interface.Service;
using Notary.Loading;
using Notary.Security;
using Notary.Web.Shared;
using Notary.Web.ViewModels;

namespace Notary.Web.Pages;

/// <summary>
/// Issues a certificate for the public key in a certificate signing request: first read the request, then review and issue
/// </summary>
public partial class SignCsr : ComponentBase
{
    // The most the service reads
    private const int MaxFileBytes = 64 * 1024;

    // Pasted text arrives as one message, and Blazor drops the connection if one is over 32 KB
    private const int MaxPastedLength = 16_000;

    // A CSR arrives in well under a second. Without this, Blazor waits a minute for a browser that sends nothing
    private static readonly TimeSpan _uploadTimeout = TimeSpan.FromSeconds(15);

    private MudForm? _form;
    private YubiKeyAttestationFields? _attestation;
    private bool _isValid;
    private bool _isLoading = true;
    private bool _submitAttempted;
    private string _pastedCsr = string.Empty;
    private string? _issuerProblem;
    private string? _csrProblem;
    private string? _keyProblem;
    private byte[] _csrBytes = [];
    private CsrDetails? _csr;

    protected override async Task OnInitializedAsync()
    {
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
            ViewModel.SelectedCa = ca;
        else
            _issuerProblem = issuerCheck.Error;

        _isLoading = false;
    }

    private async Task OnFileChosenAsync(InputFileChangeEventArgs e)
    {
        if (e.FileCount == 0)
            return;

        var file = e.File;
        if (file.Size > MaxFileBytes)
        {
            _csrProblem = $"{file.Name} is larger than {MaxFileBytes / 1024} KB, so it is not a certificate signing request.";
            return;
        }

        byte[]? data = null;
        _isLoading = true;
        try
        {
            data = await ReadFileAsync(file);
        }
        catch (Exception ex) when (IsUploadFailure(ex))
        {
            Logger.LogWarning(ex, "A CSR file of {Size} bytes did not arrive from the browser", file.Size);
            _csrProblem = $"{file.Name} did not arrive from the browser. Choose it again, or paste its text below.";
        }
        finally
        {
            _isLoading = false;
        }

        if (data != null)
            ReadCsr(data);
    }

    private static async Task<byte[]> ReadFileAsync(IBrowserFile file)
    {
        using var timeout = new CancellationTokenSource(_uploadTimeout);
        using var content = new MemoryStream();
        await using var stream = file.OpenReadStream(MaxFileBytes, timeout.Token);
        await stream.CopyToAsync(content, timeout.Token);

        return content.ToArray();
    }

    // The browser can stall, fail to read the file or send something unexpected, and Blazor reports each differently
    private static bool IsUploadFailure(Exception ex) =>
        ex is IOException or OperationCanceledException or TimeoutException or JSException or InvalidOperationException;

    private void OnReadPastedClick() => ReadCsr(Encoding.UTF8.GetBytes(_pastedCsr ?? string.Empty));

    private void ReadCsr(byte[] data)
    {
        var result = CertificateService.ReadCsr(data);
        if (!result.IsSuccess)
        {
            _csrProblem = result.Error;
            return;
        }

        _csrProblem = null;
        _csrBytes = data;
        _csr = result.Value;
        _submitAttempted = false;

        var strength = KeyStrength.CheckNotWeaker(ViewModel.IssuerKey, _csr.Key);
        _keyProblem = strength.IsSuccess ? null : strength.Error;

        ViewModel.Name = _csr.Subject.CommonName ?? string.Empty;
        ViewModel.Subject.CommonName = _csr.Subject.CommonName;
        ViewModel.Subject.Country = _csr.Subject.Country;
        ViewModel.Subject.StateProvince = _csr.Subject.StateProvince;
        ViewModel.Subject.Locale = _csr.Subject.Locale;
        ViewModel.Subject.Organization = _csr.Subject.Organization;
        ViewModel.Subject.OrganizationalUnit = _csr.Subject.OrganizationalUnit;
        ViewModel.SubjectAlternativeNames.Clear();
        ViewModel.SubjectAlternativeNames.AddRange(_csr.SubjectAlternativeNames);

        // The CSR's key decides which usages are possible
        ViewModel.KeyAlgorithm = _csr.Key.Algorithm;
        ViewModel.RefreshUsages();
        ViewModel.RefreshValidity();
    }

    private void OnUseAnotherClick()
    {
        _csr = null;
        _csrBytes = [];
        _keyProblem = null;
        _pastedCsr = string.Empty;
    }

    private bool KeyUsageMissing => _submitAttempted && ViewModel.SelectedCertificateKeyUsage.Count == 0;

    private async Task OnSubmitAsync()
    {
        if (_form == null || ViewModel.SelectedCa == null || ViewModel.SelectedPeriod == null)
            return;

        _submitAttempted = true;
        ViewModel.DropUnavailableKeyUsages();
        await _form.ValidateAsync();

        if (!_isValid || KeyUsageMissing)
            return;

        var user = (await AuthenticationStateProvider.GetAuthenticationStateAsync()).User;

        // A CA whose purpose sets the usages does so when issuing, and refuses any sent to it
        var request = new CsrIssueRequest(
            _csrBytes,
            ViewModel.SelectedCa.Slug,
            ViewModel.Name,
            ViewModel.Subject,
            ViewModel.SubjectAlternativeNames,
            ViewModel.SelectedPeriod.AddTo(DateTime.UtcNow),
            ViewModel.UsagesLocked ? [] : [.. ViewModel.SelectedCertificateKeyUsage.Select(u => (CertificateKeyUsage)u)],
            ViewModel.UsagesLocked ? [] : [.. ViewModel.SelectedExKeyUsages],
            user.Identity?.Name,
            _attestation?.Files);

        _isLoading = true;
        Result<Certificate> result;
        try
        {
            result = await LoadingTracker.RunAsync(() => Task.Run(() => CertificateService.IssueFromCsrAsync(request)));
        }
        finally
        {
            _isLoading = false;
        }

        if (!result.IsSuccess)
        {
            Snackbar.Add(result.Error, Severity.Error);
            return;
        }

        NavigationManager.NavigateTo($"/certificate?slug={Uri.EscapeDataString(result.Value.Slug)}");
    }

    [SupplyParameterFromQuery(Name = "ca")]
    public string? CaSlug { get; set; }

    [Inject]
    public AuthenticationStateProvider AuthenticationStateProvider { get; set; } = default!;

    [Inject]
    public ICertificateAuthorityService CertificateAuthorityService { get; set; } = default!;

    [Inject]
    public ICertificateService CertificateService { get; set; } = default!;

    [Inject]
    public ILogger<SignCsr> Logger { get; set; } = default!;

    [Inject]
    public ILoadingTracker LoadingTracker { get; set; } = default!;

    [Inject]
    public NavigationManager NavigationManager { get; set; } = default!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    private CreateCertificateViewModel ViewModel { get; } = new() { OffersCaKeyUsages = false };
}
