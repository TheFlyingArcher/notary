using Microsoft.AspNetCore.Components;
using MudBlazor;
using Notary.Contract;

namespace Notary.Web.Shared;

/// <summary>
/// The subject alternative names of a certificate being created, with a dialog to add one
/// </summary>
public partial class AlternativeNameList : ComponentBase
{
    /// <summary>
    /// The names, which this component adds to and removes from
    /// </summary>
    [Parameter, EditorRequired]
    public List<SubjectAlternativeName> Names { get; set; } = default!;

    [Inject]
    public IDialogService DialogService { get; set; } = default!;

    [Inject]
    public ISnackbar Snackbar { get; set; } = default!;

    private async Task OnAddClick()
    {
        var dialog = await DialogService.ShowAsync<SubjectAlternativeNameDialog>("Subject Alternative Name");
        var result = await dialog.Result;
        if (result is not { Canceled: false, Data: SubjectAlternativeName san })
            return;

        // Issuing makes the same check, but by then the form is filled in
        var check = AlternativeNames.Check(san);
        if (check.IsSuccess)
            Names.Add(san);
        else
            Snackbar.Add(check.Error, Severity.Error);
    }
}
