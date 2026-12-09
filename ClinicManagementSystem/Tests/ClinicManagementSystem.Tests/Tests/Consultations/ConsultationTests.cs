using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Base;
using ClinicManagementSystem.Tests.Pages;
using ClinicManagementSystem.Tests.TestData;
using static Microsoft.Playwright.Assertions;

namespace ClinicManagementSystem.Tests.Tests.Consultations;

/// <summary>F-05 – Consultation records (FR-CON-01…06, FR-APP-07a).</summary>
[TestFixture, Category("F-05"), Category("Consultations")]
public class ConsultationTests : BaseTest
{
    private AppointmentDetailsPage Details => new(Page, BaseUrl);
    private ConsultationFormPage Form => new(Page, BaseUrl);

    private static readonly TimeSpan NineAm = new(9, 0, 0);

    private Task<int> ArrangeAppointmentAsync(AppointmentStatus status, DateTime date) =>
        Db.CreateAppointmentAsync(Accounts.PatientMiguel.Email, Accounts.DrSantos.Email, date, NineAm, status, "Persistent cough for one week");

    private static readonly ConsultationData Bronchitis = new(
        Diagnosis: "Acute bronchitis",
        TreatmentNotes: "Rest, steam inhalation, increase fluid intake.",
        PrescriptionNotes: "Carbocisteine 500 mg three times a day for 7 days.",
        FollowUpDate: ClinicDates.Today.AddDays(7),
        PatientSummary: "You have a chest cold. Rest, drink plenty of fluids and come back in one week.",
        ReleaseToPatient: true);

    [Test, Description("F-05 · TC-CON-01 · Valid: the assigned doctor records a consultation; the appointment becomes Completed.")]
    public async Task TC_CON_01_DoctorRecordsConsultation()
    {
        var id = await ArrangeAppointmentAsync(AppointmentStatus.Approved, ClinicDates.Today);
        await LoginAsAsync(Accounts.DrSantos);
        await Details.OpenAsync(id);
        await Details.StartConsultationLink.ClickAsync();

        await Form.FillAsync(Bronchitis, completeAppointment: true);
        await Form.SaveAsync();

        await Expect(Form.Toast).ToContainTextAsync("Consultation record saved.");
        var record = await Db.ConsultationForAppointmentAsync(id);
        Assert.That(record, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(record!.Diagnosis, Is.EqualTo("Acute bronchitis"));
            Assert.That(record.PrescriptionNotes, Is.EqualTo(Bronchitis.PrescriptionNotes));
            Assert.That(record.FollowUpDate, Is.EqualTo(Bronchitis.FollowUpDate));
            Assert.That(record.IsReleasedToPatient, Is.True);
        });
        Assert.That((await Db.AppointmentAsync(id)).Status, Is.EqualTo(AppointmentStatus.Completed));
    }

    [Test, Description("F-05 · TC-CON-02 · Prohibited: a doctor cannot record a consultation for another doctor's appointment.")]
    public async Task TC_CON_02_DoctorCannotRecordForAnotherDoctor()
    {
        var santosAppointment = await ArrangeAppointmentAsync(AppointmentStatus.Approved, ClinicDates.Today);
        await LoginAsAsync(Accounts.DrCruz);

        await Form.OpenCreateAsync(santosAppointment);

        await Expect(Form.AccessDeniedHeading).ToBeVisibleAsync();
        Assert.That(await Db.ConsultationCountAsync(santosAppointment), Is.Zero);
    }

    [Test, Description("F-05 · TC-CON-03 · Prohibited: receptionists have no access to consultation records.")]
    public async Task TC_CON_03_ReceptionistCannotOpenConsultationRecords()
    {
        var dashboard = await LoginAsAsync(Accounts.Receptionist);

        await dashboard.GotoAsync("/Consultations");

        await Expect(dashboard.AccessDeniedHeading).ToBeVisibleAsync();
    }

    [Test, Description("F-05 · TC-CON-04 · Business rule: a confirmed future visit can be started early (completes today, frees the slot); a Pending one cannot.")]
    public async Task TC_CON_04_StartConsultationEarly()
    {
        var monday = ClinicDates.Next(DayOfWeek.Monday);
        var approved = await ArrangeAppointmentAsync(AppointmentStatus.Approved, monday);
        var pending = await Db.CreateAppointmentAsync(Accounts.PatientAna.Email, Accounts.DrSantos.Email, monday, new TimeSpan(10, 0, 0), AppointmentStatus.Pending);
        await LoginAsAsync(Accounts.DrSantos);

        // Approved, next Monday → allowed after confirming.
        await Details.OpenAsync(approved);
        await Details.StartConsultationEarlyAsync();
        await Form.FillAsync(Bronchitis);
        await Form.SaveAsync();

        var completed = await Db.AppointmentAsync(approved);
        Assert.That(completed.Status, Is.EqualTo(AppointmentStatus.Completed));
        Assert.That(completed.History.Select(h => h.Action), Does.Contain("Completed early"));
        var schedules = new DoctorSchedulesPage(Page, BaseUrl);
        await schedules.OpenAsync();
        await schedules.PreviewSlotsForAsync(monday);
        await Expect(schedules.PreviewSlots.Filter(new() { HasText = "9:00 AM" })).ToBeEnabledAsync(); // original slot is free again

        // Pending → no button, and the server refuses it.
        await Details.OpenAsync(pending);
        await Expect(Details.StartEarlyButton).ToHaveCountAsync(0);
        await Details.GotoAsync($"/Consultations/Create?appointmentId={pending}&early=true");
        await Expect(Details.Toast).ToContainTextAsync("This request has not been approved yet.");
        Assert.That(await Db.ConsultationCountAsync(pending), Is.Zero);
    }

    [Test, Description("F-05 · TC-CON-05 · Business rule: a Finalized record's clinical notes are locked; only the patient summary can change.")]
    public async Task TC_CON_05_FinalizedRecordIsLocked()
    {
        var id = await ArrangeAppointmentAsync(AppointmentStatus.Completed, ClinicDates.Yesterday);
        var consultation = await Db.CreateConsultationAsync(id, "Acute bronchitis", ConsultationStatus.Finalized,
            released: true, patientSummary: "Rest and drink fluids.");
        await LoginAsAsync(Accounts.DrSantos);
        await Form.OpenEditAsync(consultation);
        await Expect(Page.GetByText("This record is finalized.")).ToBeVisibleAsync();
        await Expect(Form.Diagnosis).Not.ToBeEditableAsync();

        await Form.ForceValueAsync("Diagnosis", "Pneumonia");
        await Form.PatientSummary.FillAsync("Updated: rest for three more days.");
        await Form.SaveAsync();

        var saved = await Db.ConsultationForAppointmentAsync(id);
        Assert.That(saved!.Diagnosis, Is.EqualTo("Acute bronchitis"), "Clinical notes of a finalized record must not change.");
        Assert.That(saved.PatientSummary, Is.EqualTo("Updated: rest for three more days."));
    }

    [Test, Description("F-05 · TC-CON-06 · Invalid: releasing to the patient without a patient summary is rejected.")]
    public async Task TC_CON_06_ReleaseWithoutSummaryIsRejected()
    {
        var id = await ArrangeAppointmentAsync(AppointmentStatus.Approved, ClinicDates.Today);
        await LoginAsAsync(Accounts.DrSantos);
        await Form.OpenCreateAsync(id);

        await Form.FillAsync(Bronchitis with { PatientSummary = "", ReleaseToPatient = true });
        await Form.SaveAsync();

        await Expect(Form.FieldError("PatientSummary")).ToHaveTextAsync("Write a patient summary before releasing it.");
        Assert.That(await Db.ConsultationCountAsync(id), Is.Zero);
        Assert.That((await Db.AppointmentAsync(id)).Status, Is.EqualTo(AppointmentStatus.Approved));
    }

    [Test, Description("F-05 · TC-CON-07 · Accuracy: the patient sees only the released summary and follow-up date, never the clinical notes.")]
    public async Task TC_CON_07_PatientSeesOnlyReleasedSummary()
    {
        var visit = await ArrangeAppointmentAsync(AppointmentStatus.Completed, ClinicDates.Yesterday);
        var released = await Db.CreateConsultationAsync(visit, "Allergic rhinitis", ConsultationStatus.Finalized,
            released: true, patientSummary: "Your sneezing is caused by an allergy. Avoid dust at home.",
            prescription: "Cetirizine 10 mg once daily", followUp: new DateTime(2030, 1, 21));
        var otherVisit = await Db.CreateAppointmentAsync(Accounts.PatientMiguel.Email, Accounts.DrSantos.Email,
            ClinicDates.Yesterday, new TimeSpan(10, 0, 0), AppointmentStatus.Completed);
        var unreleased = await Db.CreateConsultationAsync(otherVisit, "Draft finding", ConsultationStatus.Draft);
        var summary = new VisitSummaryPage(Page, BaseUrl);
        await LoginAsAsync(Accounts.PatientMiguel);

        await summary.OpenAsync(released);
        await Expect(summary.Content).ToContainTextAsync("Your sneezing is caused by an allergy. Avoid dust at home.");
        await Expect(summary.Content).ToContainTextAsync("January 21, 2030");
        await Expect(summary.Content).Not.ToContainTextAsync("Allergic rhinitis");
        await Expect(summary.Content).Not.ToContainTextAsync("Cetirizine");

        var response = await Page.GotoAsync($"{BaseUrl}/Consultations/Summary/{unreleased}");
        Assert.That(response!.Status, Is.EqualTo(404), "An unreleased record must not be visible to the patient.");
        await summary.OpenListAsync();
        await Expect(summary.Content).Not.ToContainTextAsync("Draft finding");
    }

    [Test, Description("F-05 · TC-CON-08 · Prohibited: a second consultation for the same appointment is not created; the doctor is sent to the existing one.")]
    public async Task TC_CON_08_NoDuplicateConsultation()
    {
        var id = await ArrangeAppointmentAsync(AppointmentStatus.Completed, ClinicDates.Yesterday);
        var existing = await Db.CreateConsultationAsync(id, "Acute bronchitis", ConsultationStatus.Draft);
        await LoginAsAsync(Accounts.DrSantos);

        await Form.OpenCreateAsync(id);

        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex($"/Consultations/Edit/{existing}$"));
        await Expect(Form.Toast).ToContainTextAsync("A consultation record already exists for this appointment.");
        Assert.That(await Db.ConsultationCountAsync(id), Is.EqualTo(1));
    }
}
