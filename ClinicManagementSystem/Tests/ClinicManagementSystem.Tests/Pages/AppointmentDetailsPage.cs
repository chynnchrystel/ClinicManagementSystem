namespace ClinicManagementSystem.Tests.Pages;

/// <summary>/Appointments/Details/{id} – status, "what happens next" actions and history.</summary>
public sealed class AppointmentDetailsPage : BasePage
{
    public AppointmentDetailsPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public Task OpenAsync(int appointmentId) => GotoAsync($"/Appointments/Details/{appointmentId}");

    public ILocator StatusBadge => Page.Locator("h1 [data-status-badge]");
    public ILocator NextStepTitle => Page.Locator(".next-step h2");
    public ILocator DetailsCard => Page.Locator(".info-list");
    public ILocator Reason => Page.Locator(".card-body p").First;
    public ILocator HistoryEntries => Page.Locator("ul.timeline li");

    // Buttons start with a Bootstrap icon glyph, so match the visible text exactly instead of the accessible name.
    public ILocator ActionButton(string text) =>
        Page.Locator(".next-step button").Filter(new() { HasTextRegex = ExactText(text) });
    public ILocator ActionLink(string text) =>
        Page.Locator(".next-step a").Filter(new() { HasTextRegex = ExactText(text) });

    private static System.Text.RegularExpressions.Regex ExactText(string text) =>
        new($"^\\s*{System.Text.RegularExpressions.Regex.Escape(text)}\\s*$");

    public ILocator ApproveButton => ActionButton("Approve");
    public ILocator DeclineButton => ActionButton("Decline");
    public ILocator CancelButton => ActionButton("Cancel appointment");
    public ILocator AcceptNewTimeButton => ActionButton("Accept new time");
    public ILocator StartEarlyButton => ActionButton("Start consultation early");
    public ILocator StartConsultationLink => ActionLink("Start consultation");
    public ILocator ChangeDateTimeLink => ActionLink("Change date/time");
    public ILocator RequestNewTimeLink => ActionLink("Request new time");

    public Task ApproveAsync() => ClickAndConfirmAsync(ApproveButton);
    public Task DeclineAsync(string reason) => ClickAndConfirmAsync(DeclineButton, reason);
    public Task CancelAsync(string? remarks = null) => ClickAndConfirmAsync(CancelButton, remarks);
    public Task AcceptNewTimeAsync() => ClickAndConfirmAsync(AcceptNewTimeButton);

    /// <summary>"Start consultation early" asks for confirmation, then opens the consultation form.</summary>
    public Task StartConsultationEarlyAsync() => ClickAndConfirmAsync(StartEarlyButton);
}
