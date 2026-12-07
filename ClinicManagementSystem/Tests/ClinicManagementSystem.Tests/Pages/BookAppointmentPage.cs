using ClinicManagementSystem.Tests.Utils;
using ClinicManagementSystem.Tests.TestData;

namespace ClinicManagementSystem.Tests.Pages;

/// <summary>
/// /Appointments/Create – patients request, staff book. Doctors and time slots load through AJAX
/// (wwwroot/js/booking.js), so every step waits for the network to settle.
/// </summary>
public sealed class BookAppointmentPage : BasePage
{
    public BookAppointmentPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    private ILocator PatientSelect => Page.Locator("#PatientId");
    private ILocator DoctorSelect => Page.Locator("#DoctorId");
    private ILocator DateInput => Page.Locator("#AppointmentDate");
    private ILocator Reason => Page.Locator("#ReasonForVisit");
    private ILocator SubmitButton => Page.Locator("#bookingForm button[type=submit]");

    public ILocator SlotMessage => Page.Locator("#slotMessage");
    public ILocator SlotButtons => Page.Locator("#slotGrid .slot-btn");
    public ILocator AvailableSlotButtons => Page.Locator("#slotGrid .slot-btn:not([disabled])");
    public ILocator Slot(string hhmm) => Page.Locator($"#slotGrid .slot-btn[data-value='{hhmm}']");
    public ILocator SummaryTime => Page.Locator("#sumTime");

    public Task OpenAsync() => GotoAsync("/Appointments/Create");

    public async Task SelectPatientAsync(int patientId) =>
        await PatientSelect.SelectOptionAsync(patientId.ToString());

    public async Task SelectDoctorAsync(int doctorId)
    {
        await Assertions.Expect(DoctorSelect.Locator($"option[value='{doctorId}']")).ToBeAttachedAsync();
        await DoctorSelect.SelectOptionAsync(doctorId.ToString());
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    public async Task SetDateAsync(DateTime date)
    {
        await DateInput.FillAsync(date.Iso());
        await DateInput.DispatchEventAsync("change");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        await Assertions.Expect(SlotMessage).Not.ToContainTextAsync("Loading");
    }

    public async Task SelectSlotAsync(string hhmm)
    {
        await Slot(hhmm).ClickAsync();
        await Assertions.Expect(Slot(hhmm)).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("selected"));
    }

    public Task FillReasonAsync(string reason) => Reason.FillAsync(reason);

    public Task SubmitAsync() => SubmitAsync(SubmitButton);

    /// <summary>Doctor → date → slot → reason → submit, as a user would do it.</summary>
    public async Task BookAsync(int doctorId, DateTime date, string hhmm, string reason, int? patientId = null)
    {
        if (patientId.HasValue) await SelectPatientAsync(patientId.Value);
        await SelectDoctorAsync(doctorId);
        await SetDateAsync(date);
        await SelectSlotAsync(hhmm);
        await FillReasonAsync(reason);
        await SubmitAsync();
    }

    /// <summary>
    /// Sends a booking for a date/time the page itself would not offer (past, too far ahead, outside
    /// the schedule) – like a user editing the request. Proves the SERVER enforces the rule.
    /// </summary>
    public async Task ForceSubmitAsync(int doctorId, DateTime date, string hhmm, string reason, int? patientId = null)
    {
        if (patientId.HasValue) await SelectPatientAsync(patientId.Value);
        await SelectDoctorAsync(doctorId);
        await FillReasonAsync(reason);
        await Page.RunAndWaitForPageLoadAsync(() => Page.EvaluateAsync(@"([date, time]) => {
            const d = document.getElementById('AppointmentDate');
            d.removeAttribute('min'); d.removeAttribute('max'); d.value = date;
            document.getElementById('AppointmentTime').value = time;
            HTMLFormElement.prototype.submit.call(document.getElementById('bookingForm')); // skips client-side checks
        }", new[] { date.Iso(), hhmm }));
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }
}
