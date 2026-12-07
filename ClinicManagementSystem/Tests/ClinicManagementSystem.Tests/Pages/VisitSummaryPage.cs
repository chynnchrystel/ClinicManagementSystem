namespace ClinicManagementSystem.Tests.Pages;

/// <summary>Patient side: /Consultations/MySummaries and /Consultations/Summary/{id}.</summary>
public sealed class VisitSummaryPage : BasePage
{
    public VisitSummaryPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public Task OpenListAsync() => GotoAsync("/Consultations/MySummaries");
    public Task OpenAsync(int consultationId) => GotoAsync($"/Consultations/Summary/{consultationId}");

    public ILocator Content => Page.Locator("main");
}
