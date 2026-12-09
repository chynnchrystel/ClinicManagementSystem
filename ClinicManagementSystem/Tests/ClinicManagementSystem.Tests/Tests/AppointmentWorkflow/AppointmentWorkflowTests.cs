using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Base;
using ClinicManagementSystem.Tests.Pages;
using ClinicManagementSystem.Tests.TestData;
using static Microsoft.Playwright.Assertions;

namespace ClinicManagementSystem.Tests.Tests.AppointmentWorkflow;

/// <summary>F-03 – Appointment status workflow: approve, reject, reschedule, cancel, complete, overdue (FR-APP-04…09).</summary>
[TestFixture, Category("F-03"), Category("AppointmentWorkflow")]
public class AppointmentWorkflowTests : BaseTest
{
    private AppointmentDetailsPage Details => new(Page, BaseUrl);

    private static DateTime Wednesday => ClinicDates.Next(DayOfWeek.Wednesday);
    private static DateTime Thursday => ClinicDates.Next(DayOfWeek.Thursday);
    private static readonly TimeSpan NineAm = new(9, 0, 0);
    private static readonly TimeSpan TenAm = new(10, 0, 0);

    private Task<int> ArrangeAsync(AppointmentStatus status, DateTime date, TimeSpan time, Account? patient = null, bool awaiting = false) =>
        Db.CreateAppointmentAsync((patient ?? Accounts.PatientMiguel).Email, Accounts.DrSantos.Email, date, time, status, awaitingPatient: awaiting);

    [Test, Description("F-03 · TC-WF-01 · Valid: the receptionist approves a pending request from the list without a page reload.")]
    public async Task TC_WF_01_ReceptionistApprovesPendingRequest()
    {
        var id = await ArrangeAsync(AppointmentStatus.Pending, Wednesday, NineAm);
        await LoginAsAsync(Accounts.Receptionist);
        var list = new AppointmentsListPage(Page, BaseUrl);
        await list.OpenAsync();
        await list.ShowTabAsync("Pending");
        // Count full page loads only (the list's own AJAX refresh updates the URL with history.replaceState,
        // which is not a reload).
        var navigations = 0;
        Page.Load += (_, _) => navigations++;

        await list.QuickActionAsync(id, "approve");

        await Expect(list.RowBadge(id)).ToHaveTextAsync("Approved"); // updated in place (the list refreshes shortly after)
        await Expect(list.Toast.Filter(new() { HasText = "Appointment approved." })).ToBeVisibleAsync();
        Assert.That(navigations, Is.Zero, "The status must change without reloading the page.");
        var saved = await Db.AppointmentAsync(id);
        Assert.That(saved.Status, Is.EqualTo(AppointmentStatus.Approved));
        Assert.That(saved.History.Select(h => h.Action), Does.Contain("Approved"));
    }

    [Test, Description("F-03 · TC-WF-02 · Valid: rejecting a request cancels it and records 'Rejected' with the reason.")]
    public async Task TC_WF_02_RejectRequestWithReason()
    {
        var id = await ArrangeAsync(AppointmentStatus.Pending, Wednesday, NineAm);
        await LoginAsAsync(Accounts.Receptionist);
        await Details.OpenAsync(id);

        await Details.DeclineAsync("Doctor unavailable");

        await Expect(Details.Toast).ToContainTextAsync("Appointment request rejected.");
        await Expect(Details.StatusBadge).ToHaveTextAsync("Cancelled");
        await Expect(Details.HistoryEntries.Last).ToContainTextAsync("Rejected");
        await Expect(Details.HistoryEntries.Last).ToContainTextAsync("Doctor unavailable");
    }

    [Test, Description("F-03 · TC-WF-03 · Valid/accuracy: rescheduling sets Rescheduled, records old and new time, and frees the old slot.")]
    public async Task TC_WF_03_RescheduleApprovedAppointment()
    {
        var id = await ArrangeAsync(AppointmentStatus.Approved, Wednesday, NineAm);
        await LoginAsAsync(Accounts.Receptionist);
        await Details.OpenAsync(id);
        await Details.ChangeDateTimeLink.ClickAsync();

        await new ReschedulePage(Page, BaseUrl).RescheduleAsync(Thursday, "10:00", "Patient asked for a later day");

        await Expect(Details.Toast).ToContainTextAsync("Appointment rescheduled.");
        await Expect(Details.StatusBadge).ToHaveTextAsync("Rescheduled");
        await Expect(Details.HistoryEntries.Last).ToContainTextAsync("Moved from");
        await Expect(Details.HistoryEntries.Last).ToContainTextAsync("Jan 10, 2030 10:00 AM");
        var saved = await Db.AppointmentAsync(id);
        Assert.That((saved.AppointmentDate, saved.AppointmentTime), Is.EqualTo((Thursday, TenAm)));

        // The old Wednesday 9:00 slot can be booked again.
        var booking = new BookAppointmentPage(Page, BaseUrl);
        await booking.OpenAsync();
        await booking.SelectDoctorAsync(await Db.DoctorIdAsync(Accounts.DrSantos.Email));
        await booking.SetDateAsync(Wednesday);
        await Expect(booking.Slot("09:00")).ToBeEnabledAsync();
    }

    [Test, Description("F-03 · TC-WF-04 · Prohibited: a Completed appointment cannot be approved or rescheduled.")]
    public async Task TC_WF_04_CompletedAppointmentCannotChange()
    {
        var id = await ArrangeAsync(AppointmentStatus.Completed, ClinicDates.Yesterday, NineAm);
        await LoginAsAsync(Accounts.Receptionist);
        await Details.OpenAsync(id);

        await Expect(Details.ApproveButton).ToHaveCountAsync(0);
        await Expect(Details.ChangeDateTimeLink).ToHaveCountAsync(0);

        await Details.GotoAsync($"/Appointments/Reschedule/{id}");   // try the page directly
        await Expect(Details.Toast).ToContainTextAsync("A Completed appointment cannot be rescheduled.");
        await Expect(Details.StatusBadge).ToHaveTextAsync("Completed");
        Assert.That((await Db.AppointmentAsync(id)).Status, Is.EqualTo(AppointmentStatus.Completed));
    }

    [Test, Description("F-03 · TC-WF-05 · Prohibited: a patient cannot open or cancel another patient's appointment.")]
    public async Task TC_WF_05_PatientCannotTouchAnotherPatientsAppointment()
    {
        var anasAppointment = await ArrangeAsync(AppointmentStatus.Approved, Wednesday, NineAm, Accounts.PatientAna);
        var dashboard = await LoginAsAsync(Accounts.PatientMiguel);

        await Details.OpenAsync(anasAppointment);
        await Expect(Details.AccessDeniedHeading).ToBeVisibleAsync();

        await dashboard.OpenAsync(); // a page of his own, to get a valid anti-forgery token
        await dashboard.PostFormAsync("/Appointments/ChangeStatus",
            new Dictionary<string, string> { ["id"] = anasAppointment.ToString(), ["actionName"] = "cancel" });
        await Expect(dashboard.AccessDeniedHeading).ToBeVisibleAsync();
        Assert.That((await Db.AppointmentAsync(anasAppointment)).Status, Is.EqualTo(AppointmentStatus.Approved));
    }

    [Test, Description("F-03 · TC-WF-06 · Business rule: a doctor cannot complete an appointment before its date.")]
    public async Task TC_WF_06_CannotCompleteBeforeScheduledDate()
    {
        var id = await ArrangeAsync(AppointmentStatus.Approved, ClinicDates.Next(DayOfWeek.Monday), NineAm);
        await LoginAsAsync(Accounts.DrSantos);
        await Details.OpenAsync(id);
        await Expect(Details.ActionButton("Complete without notes")).ToHaveCountAsync(0);

        await Details.PostFormAsync("/Appointments/ChangeStatus",
            new Dictionary<string, string> { ["id"] = id.ToString(), ["actionName"] = "complete" });

        await Expect(Details.Toast).ToContainTextAsync("An appointment cannot be completed before its scheduled date.");
        Assert.That((await Db.AppointmentAsync(id)).Status, Is.EqualTo(AppointmentStatus.Approved));
    }

    [Test, Description("F-03 · TC-WF-07 · Business rule: a Pending request whose time has passed is shown as Overdue and can no longer be approved.")]
    public async Task TC_WF_07_UnapprovedRequestInThePastIsOverdue()
    {
        var id = await ArrangeAsync(AppointmentStatus.Pending, ClinicDates.Yesterday, TenAm);
        await LoginAsAsync(Accounts.Receptionist);

        await Details.OpenAsync(id);

        await Expect(Details.StatusBadge).ToHaveTextAsync("Overdue");
        await Expect(Details.NextStepTitle).ToHaveTextAsync("Overdue – this request was not approved in time");
        await Expect(Details.ApproveButton).ToHaveCountAsync(0);
        await Expect(Details.ActionLink("Reschedule")).ToBeVisibleAsync();
    }

    [Test, Description("F-03 · TC-WF-08 · Business rule: the doctor proposes a new time for an overdue visit; only the patient can accept it.")]
    public async Task TC_WF_08_DoctorProposesNewTimeAndPatientAccepts()
    {
        var id = await ArrangeAsync(AppointmentStatus.Approved, ClinicDates.Yesterday, TenAm);

        // Doctor requests a new time.
        await LoginAsAsync(Accounts.DrSantos);
        await Details.OpenAsync(id);
        await Details.RequestNewTimeLink.ClickAsync();
        await new ReschedulePage(Page, BaseUrl).RescheduleAsync(Thursday, "10:00", "Doctor was called to an emergency");
        await Expect(Details.Toast).ToContainTextAsync("Reschedule request sent to the patient.");
        var proposed = await Db.AppointmentAsync(id);
        Assert.That(proposed.Status, Is.EqualTo(AppointmentStatus.Pending));
        Assert.That(proposed.AwaitingPatientConfirmation, Is.True);

        // The front desk cannot confirm it on the patient's behalf.
        var reception = await NewSessionAsync();
        await LoginAsAsync(Accounts.Receptionist, reception);
        var receptionDetails = new AppointmentDetailsPage(reception, BaseUrl);
        await receptionDetails.OpenAsync(id);
        await Expect(receptionDetails.NextStepTitle).ToContainTextAsync("New time proposed to the patient");
        await Expect(receptionDetails.ApproveButton).ToHaveCountAsync(0);

        // The patient accepts.
        var patient = await NewSessionAsync();
        await LoginAsAsync(Accounts.PatientMiguel, patient);
        var patientDetails = new AppointmentDetailsPage(patient, BaseUrl);
        await patientDetails.OpenAsync(id);
        await patientDetails.AcceptNewTimeAsync();

        await Expect(patientDetails.Toast).ToContainTextAsync("New time accepted. Your appointment is confirmed.");
        await Expect(patientDetails.StatusBadge).ToHaveTextAsync("Rescheduled");
        var accepted = await Db.AppointmentAsync(id);
        Assert.That((accepted.AppointmentDate, accepted.AppointmentTime), Is.EqualTo((Thursday, TenAm)));
    }
}
