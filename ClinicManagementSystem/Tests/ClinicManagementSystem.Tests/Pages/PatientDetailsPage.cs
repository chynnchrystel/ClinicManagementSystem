namespace ClinicManagementSystem.Tests.Pages;

/// <summary>/Patients/Details/{id} – the patient profile shown to staff after registration.</summary>
public sealed class PatientDetailsPage : BasePage
{
    public PatientDetailsPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public Task OpenAsync(int patientId) => GotoAsync($"/Patients/Details/{patientId}");

    public ILocator FullName => Page.Locator("h2.h4");
    public ILocator Summary => Page.Locator("h2.h4 + div.text-muted");          // "Patient #12 · 29 years old · Female"
    public ILocator StatusBadge => Page.Locator("h2.h4 ~ span.badge").First;

    /// <summary>The value next to a label in the info list, e.g. "Date of Birth".</summary>
    public ILocator Info(string label) =>
        Page.Locator(".info-list > div").Filter(new() { Has = Page.Locator(".label", new() { HasTextString = label }) })
            .Locator(".value");
}
