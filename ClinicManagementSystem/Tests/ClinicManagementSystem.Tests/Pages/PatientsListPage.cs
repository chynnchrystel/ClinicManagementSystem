namespace ClinicManagementSystem.Tests.Pages;

/// <summary>/Patients – staff patient list with live (AJAX) search (wwwroot/js/patients.js).</summary>
public sealed class PatientsListPage : BasePage
{
    public PatientsListPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    private ILocator SearchBox => Page.Locator("#patientFilters input[name='search']");

    /// <summary>The name links of the listed patients.</summary>
    public ILocator PatientNames => Page.Locator("#patientResults tbody a.name");
    public ILocator EmptyMessage => Page.Locator("#patientResults .empty-state");

    public Task OpenAsync() => GotoAsync("/Patients");

    /// <summary>Types a search term; the table refreshes by itself after a short delay.</summary>
    public async Task SearchAsync(string term)
    {
        var refreshed = Page.WaitForResponseAsync(r => r.Url.Contains("/Patients") && r.Url.Contains("search="));
        await SearchBox.FillAsync(term);
        await refreshed;
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }
}
