using ClinicManagementSystem.Tests.TestData;

namespace ClinicManagementSystem.Tests.Pages;

/// <summary>/Appointments/Reschedule/{id} – staff move an appointment; a doctor requests a new time.</summary>
public sealed class ReschedulePage : BasePage
{
    public ReschedulePage(IPage page, string baseUrl) : base(page, baseUrl) { }

    private ILocator DateInput => Page.Locator("#NewDate");
    public ILocator Slot(string hhmm) => Page.Locator($"#slotGrid .slot-btn[data-value='{hhmm}']");

    public Task OpenAsync(int appointmentId) => GotoAsync($"/Appointments/Reschedule/{appointmentId}");

    public async Task RescheduleAsync(DateTime newDate, string hhmm, string remarks)
    {
        await DateInput.FillAsync(newDate.Iso());
        await DateInput.DispatchEventAsync("change");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Slot(hhmm).ClickAsync();
        await Assertions.Expect(Slot(hhmm)).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("selected"));
        await Page.Locator("#Remarks").FillAsync(remarks);
        await SubmitAsync(Page.Locator("form[action*='/Appointments/Reschedule/'] button[type=submit]"));
    }
}
