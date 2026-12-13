using ClinicManagementSystem.Tests.Utils;
using ClinicManagementSystem.Tests.TestData;

namespace ClinicManagementSystem.Tests.Pages;

/// <summary>/DoctorSchedules – weekly availability grid and the generated-slot preview.</summary>
public sealed class DoctorSchedulesPage : BasePage
{
    public DoctorSchedulesPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public Task OpenAsync(int? doctorId = null) => GotoAsync("/DoctorSchedules" + (doctorId is null ? "" : $"?doctorId={doctorId}"));

    /// <summary>The column of one weekday in the weekly grid (e.g. "Sat").</summary>
    public ILocator DayColumn(DayOfWeek day) =>
        Page.Locator(".week-day").Filter(new() { Has = Page.Locator(".day-name", new() { HasText = day.ToString()[..3] }) });

    /// <summary>A schedule block, found by the time range text, e.g. "8:00 AM – 12:00 PM".</summary>
    public ILocator Block(DayOfWeek day, string timeRange) =>
        DayColumn(day).Locator(".slot-block").Filter(new() { HasText = timeRange });

    public async Task DeactivateAsync(DayOfWeek day, string timeRange)
    {
        await Block(day, timeRange).Locator("button[title='Deactivate']").ClickAsync();
        await Page.RunAndWaitForPageLoadAsync(() => ConfirmDialogAsync());
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    // ---- slot preview ----
    public ILocator PreviewSlots => Page.Locator("#slotPreview .slot-btn");
    public ILocator PreviewAvailableSlots => Page.Locator("#slotPreview .slot-btn:not([disabled])");
    public ILocator PreviewSummary => Page.Locator("#slotSummary");

    public async Task PreviewSlotsForAsync(DateTime date)
    {
        await Page.Locator("#slotDate").FillAsync(date.Iso());
        await Page.Locator("#slotDate").DispatchEventAsync("change");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Assertions.Expect(Page.Locator("#slotPreview .spinner-border")).ToHaveCountAsync(0);
    }
}
