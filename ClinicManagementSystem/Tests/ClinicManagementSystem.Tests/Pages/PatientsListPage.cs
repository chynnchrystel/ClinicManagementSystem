namespace ClinicManagementSystem.Tests.Pages;

/// <summary>/Patients – staff patient list with live (AJAX) search.</summary>
public sealed class PatientsListPage : BasePage
{
    public PatientsListPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    private ILocator SearchBox => Page.Locator("#patientFilters input[name='search']");

    /// <summary>The name links of the listed patients.</summary>
    public ILocator PatientNames => Page.Locator("#patientResults .appt-name");
    public ILocator EmptyMessage => Page.Locator("#patientResults .empty-state");

    public Task OpenAsync() => GotoAsync("/Patients");

    public async Task SearchAsync(string term)
    {
        var refreshed = Page.WaitForResponseAsync(r => r.Url.Contains("/Patients") && r.Url.Contains("search="));
        await SearchBox.FillAsync(term);
        await refreshed;
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }
}
