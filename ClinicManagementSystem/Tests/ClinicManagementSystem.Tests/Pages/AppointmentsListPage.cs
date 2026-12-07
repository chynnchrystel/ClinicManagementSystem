namespace ClinicManagementSystem.Tests.Pages;

/// <summary>/Appointments – list with status tabs and quick actions that update the status through AJAX.</summary>
public sealed class AppointmentsListPage : BasePage
{
    public AppointmentsListPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public Task OpenAsync() => GotoAsync("/Appointments");

    public async Task ShowTabAsync(string status)
    {
        await Page.Locator($".status-tab[data-status='{status}']").ClickAsync();
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    public ILocator Row(int appointmentId) => Page.Locator($"tr[data-appointment-row='{appointmentId}']");
    public ILocator RowBadge(int appointmentId) => Row(appointmentId).Locator("[data-status-badge]");
    public ILocator RowAction(int appointmentId, string action) => Row(appointmentId).Locator($"[data-status-action='{action}']");

    /// <summary>Clicks a quick action (approve, reject, cancel …) in a row and confirms it. No page reload happens.</summary>
    public async Task QuickActionAsync(int appointmentId, string action, string? remarks = null)
    {
        await RowAction(appointmentId, action).ClickAsync();
        await ConfirmDialogAsync(remarks);
    }
}
