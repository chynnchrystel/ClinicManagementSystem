using ClinicManagementSystem.Tests.Utils;
namespace ClinicManagementSystem.Tests.Pages;

/// <summary>/DoctorSchedules/Create and /DoctorSchedules/Edit/{id}.</summary>
public sealed class ScheduleFormPage : BasePage
{
    public ScheduleFormPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public Task OpenCreateAsync(int? doctorId = null) =>
        GotoAsync("/DoctorSchedules/Create" + (doctorId is null ? "" : $"?doctorId={doctorId}"));

    public Task OpenEditAsync(int scheduleId) => GotoAsync($"/DoctorSchedules/Edit/{scheduleId}");

    public ILocator SlotLengthOptions => Page.Locator("#SlotDurationMinutes option");

    public async Task FillAsync(DayOfWeek day, string start, string end, int slotMinutes, int? doctorId = null)
    {
        if (doctorId.HasValue && await Page.Locator("select#DoctorId").CountAsync() > 0)
            await Page.Locator("select#DoctorId").SelectOptionAsync(doctorId.Value.ToString());
        await Page.Locator("#AvailableDay").SelectOptionAsync(day.ToString());
        await Page.Locator("#StartTime").FillAsync(start);
        await Page.Locator("#EndTime").FillAsync(end);
        await SetSlotLengthAsync(slotMinutes);
    }

    /// <summary>
    /// Picks the slot length. A value the dropdown does not offer is added to it first – the same as a
    /// user tampering with the request – so the server-side range check can be tested.
    /// </summary>
    public async Task SetSlotLengthAsync(int minutes)
    {
        await Page.EvaluateAsync(@"m => {
            const s = document.getElementById('SlotDurationMinutes');
            if (![...s.options].some(o => o.value === String(m))) s.add(new Option(m + ' minutes', String(m)));
        }", minutes);
        await Page.Locator("#SlotDurationMinutes").SelectOptionAsync(minutes.ToString());
    }

    /// <summary>Presses "Save schedule" / "Save changes".</summary>
    public Task SaveAsync() =>
        SubmitAsync(Page.Locator("form[action*='/DoctorSchedules/'] button[type=submit]"));

    /// <summary>Submits without the in-browser checks, so only the server's validation decides.</summary>
    public async Task ForceSaveAsync()
    {
        await Page.RunAndWaitForPageLoadAsync(() =>
            Page.EvaluateAsync("() => HTMLFormElement.prototype.submit.call(document.querySelector(\"form[action*='/DoctorSchedules/']\"))"));
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }
}
