using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Base;
using ClinicManagementSystem.Tests.Pages;
using ClinicManagementSystem.Tests.TestData;
using static Microsoft.Playwright.Assertions;

namespace ClinicManagementSystem.Tests.Tests.F05_Consultations;

/// <summary>F-05 – Consultation Records (Test Plan TP-001, section 7.5; FR-CON-01 … FR-CON-06). TC-CON-01 … TC-CON-06.</summary>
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


    [Test, Description("F-05 · TC-CON-03 · Business rule: a Finalized record's clinical notes are locked; only the patient summary can change.")]
    public async Task TC_CON_03_FinalizedRecordIsLocked()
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

    [Test, Description("F-05 · TC-CON-04 · Invalid: releasing to the patient without a patient summary is rejected.")]
    public async Task TC_CON_04_ReleaseWithoutSummaryIsRejected()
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

    [Test, Description("F-05 · TC-CON-05 · Accuracy: the patient sees only the released summary and follow-up date, never the clinical notes.")]
    public async Task TC_CON_05_PatientSeesOnlyReleasedSummary()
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

    [Test, Description("F-05 · TC-CON-06 · Prohibited: a second consultation for the same appointment is not created; the doctor is sent to the existing one.")]
    public async Task TC_CON_06_NoDuplicateConsultation()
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
