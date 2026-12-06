using System.Net;
using System.Text;
using System.Text.Json;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using F = ClinicManagementSystem.Tests.Infrastructure.ClinicWebApplicationFactory;

namespace ClinicManagementSystem.Tests.Integration;

/// <summary>End-to-end appointment lifecycle through the web endpoints.</summary>
public class AppointmentWorkflowTests : IClassFixture<ClinicWebApplicationFactory>
{
    private readonly ClinicWebApplicationFactory _factory;
    public AppointmentWorkflowTests(ClinicWebApplicationFactory factory) => _factory = factory;

    private async Task<HttpClient> As(string email)
    {
        var client = _factory.CreateBrowserClient();
        await client.LoginAsync(email);
        return client;
    }

    /// <summary>Finds a free slot for a doctor using the same AJAX endpoint the booking page uses.</summary>
    private static async Task<(DateTime Date, string Time)> FindFreeSlotAsync(HttpClient client, int doctorId, int startDaysAhead)
    {
        for (var offset = startDaysAhead; offset < startDaysAhead + 30; offset++)
        {
            var date = DateTime.Today.AddDays(offset);
            using var doc = JsonDocument.Parse(await client.GetStringAsync($"/Appointments/AvailableSlots?doctorId={doctorId}&date={date:yyyy-MM-dd}"));
            var free = doc.RootElement.GetProperty("slots").EnumerateArray().FirstOrDefault(s => s.GetProperty("available").GetBoolean());
            if (free.ValueKind != JsonValueKind.Undefined) return (date, free.GetProperty("value").GetString()!);
        }
        throw new InvalidOperationException("No free slot found");
    }

    private static async Task<HttpResponseMessage> PostJsonAsync(HttpClient client, string url, object body)
    {
        var token = await client.GetAntiForgeryTokenAsync("/Dashboard");
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json") };
        request.Headers.Add("RequestVerificationToken", token);
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        return await client.SendAsync(request);
    }

    private Task<int> DoctorIdAsync(string email) =>
        _factory.WithDbAsync(db => db.Doctors.Where(d => d.Email == email).Select(d => d.DoctorId).SingleAsync());

    [Fact(DisplayName = "TC-WF-01 Patient requests → receptionist approves (AJAX) → reschedules → patient cancels")]
    public async Task FullLifecycle()
    {
        var doctorId = await DoctorIdAsync(F.DoctorLim);
        var patient = await As(F.PatientAna);
        var (date, time) = await FindFreeSlotAsync(patient, doctorId, 10);

        // 1. Patient request → Pending
        var create = await patient.PostFormAsync("/Appointments/Create", new()
        {
            ["DoctorId"] = doctorId.ToString(), ["AppointmentDate"] = date.ToString("yyyy-MM-dd"), ["AppointmentTime"] = time,
            ["ReasonForVisit"] = "Palpitations follow-up", ["PatientId"] = "1" // tampered PatientId must be ignored
        }, "/Appointments/Create");
        Assert.True(create.IsRedirectTo("/Appointments/Details/"), $"{create.StatusCode}");
        var appt = await _factory.WithDbAsync(db => db.Appointments.Include(a => a.Patient).AsNoTracking()
            .SingleAsync(a => a.ReasonForVisit == "Palpitations follow-up"));
        Assert.Equal(AppointmentStatus.Pending, appt.Status);
        Assert.Equal(F.PatientAna, appt.Patient!.Email); // booked for the signed-in patient, not patient #1

        // 2. Receptionist approves via the AJAX endpoint
        var reception = await As(F.Receptionist);
        var approve = await PostJsonAsync(reception, "/Appointments/UpdateStatus", new { id = appt.AppointmentId, action = "approve" });
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
        Assert.Contains("\"status\":\"Approved\"", await approve.Content.ReadAsStringAsync());

        // 3. Receptionist reschedules to another free slot
        var (newDate, newTime) = await FindFreeSlotAsync(reception, doctorId, 12);
        var reschedule = await reception.PostFormAsync($"/Appointments/Reschedule/{appt.AppointmentId}", new()
        {
            ["AppointmentId"] = appt.AppointmentId.ToString(), ["NewDate"] = newDate.ToString("yyyy-MM-dd"), ["NewTime"] = newTime, ["Remarks"] = "Doctor attending seminar"
        }, $"/Appointments/Reschedule/{appt.AppointmentId}");
        Assert.True(reschedule.IsRedirectTo($"/Appointments/Details/{appt.AppointmentId}"), $"{reschedule.StatusCode}");

        // 4. Patient cancels (form post with confirmation remarks)
        var cancel = await patient.PostFormAsync("/Appointments/ChangeStatus", new()
        {
            ["id"] = appt.AppointmentId.ToString(), ["actionName"] = "cancel", ["remarks"] = "Feeling better"
        }, $"/Appointments/Details/{appt.AppointmentId}");
        Assert.True(cancel.IsRedirectTo($"/Appointments/Details/{appt.AppointmentId}"));

        var final = await _factory.WithDbAsync(db => db.Appointments.Include(a => a.History).AsNoTracking().SingleAsync(a => a.AppointmentId == appt.AppointmentId));
        Assert.Equal(AppointmentStatus.Cancelled, final.Status);
        Assert.Equal(newDate.Date, final.AppointmentDate);
        Assert.Equal(new[] { "Requested", "Approved", "Rescheduled", "Cancelled" }, final.History.OrderBy(h => h.AppointmentHistoryId).Select(h => h.Action));
    }

    [Fact(DisplayName = "TC-WF-02 Server rejects double booking even if the client submits a taken slot")]
    public async Task DoubleBooking_IsRejectedByServer()
    {
        var doctorId = await DoctorIdAsync(F.DoctorSantos);
        var reception = await As(F.Receptionist);
        var (date, time) = await FindFreeSlotAsync(reception, doctorId, 15);
        var patientIds = await _factory.WithDbAsync(db => db.Patients.Where(p => p.AccountStatus == RecordStatus.Active).Select(p => p.PatientId).Take(2).ToListAsync());

        Dictionary<string, string> Form(int pid) => new()
        {
            ["PatientId"] = pid.ToString(), ["DoctorId"] = doctorId.ToString(), ["AppointmentDate"] = date.ToString("yyyy-MM-dd"),
            ["AppointmentTime"] = time, ["ReasonForVisit"] = "Double booking test"
        };
        var first = await reception.PostFormAsync("/Appointments/Create", Form(patientIds[0]), "/Appointments/Create");
        Assert.True(first.IsRedirectTo("/Appointments/Details/"));

        var second = await reception.PostFormAsync("/Appointments/Create", Form(patientIds[1]), "/Appointments/Create");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Contains("already booked", await second.Content.ReadAsStringAsync());
        Assert.Equal(1, await _factory.WithDbAsync(db => db.Appointments.CountAsync(a => a.ReasonForVisit == "Double booking test")));
    }

    [Fact(DisplayName = "TC-WF-03 Booking a past date is rejected by the server")]
    public async Task PastDate_IsRejected()
    {
        var doctorId = await DoctorIdAsync(F.DoctorSantos);
        var patient = await As(F.PatientMiguel);
        var response = await patient.PostFormAsync("/Appointments/Create", new()
        {
            ["DoctorId"] = doctorId.ToString(), ["AppointmentDate"] = DateTime.Today.AddDays(-3).ToString("yyyy-MM-dd"),
            ["AppointmentTime"] = "09:00", ["ReasonForVisit"] = "Past booking attempt"
        }, "/Appointments/Create");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("cannot be in the past", await response.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "TC-WF-04 Receptionist rejects a pending request")]
    public async Task Reject_PendingRequest()
    {
        var pendingId = await _factory.WithDbAsync(db => db.Appointments.Where(a => a.Status == AppointmentStatus.Pending && a.AppointmentDate > DateTime.Today)
            .Select(a => a.AppointmentId).FirstAsync());
        var reception = await As(F.Receptionist);
        var response = await PostJsonAsync(reception, "/Appointments/UpdateStatus", new { id = pendingId, action = "reject", remarks = "Doctor fully booked" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var appt = await _factory.WithDbAsync(db => db.Appointments.AsNoTracking().SingleAsync(a => a.AppointmentId == pendingId));
        Assert.Equal(AppointmentStatus.Cancelled, appt.Status);
        Assert.Contains("Request declined", appt.Remarks);
    }

    [Fact(DisplayName = "TC-WF-04b Overdue pending request cannot be approved or declined, only rescheduled")]
    public async Task Overdue_PendingRequest_OnlyReschedule()
    {
        var doctorId = await DoctorIdAsync(F.DoctorLim);
        var overdueId = await _factory.WithDbAsync(async db =>
        {
            var patientId = await db.Patients.Where(p => p.Email == F.PatientAna).Select(p => p.PatientId).SingleAsync();
            var appt = new Appointment
            {
                PatientId = patientId, DoctorId = doctorId, AppointmentDate = DateTime.Today.AddDays(-2),
                AppointmentTime = new TimeSpan(9, 0, 0), ReasonForVisit = "Overdue request test", Status = AppointmentStatus.Pending
            };
            db.Appointments.Add(appt);
            await db.SaveChangesAsync();
            return appt.AppointmentId;
        });
        var reception = await As(F.Receptionist);

        var approve = await PostJsonAsync(reception, "/Appointments/UpdateStatus", new { id = overdueId, action = "approve" });
        Assert.Equal(HttpStatusCode.BadRequest, approve.StatusCode);
        Assert.Contains("overdue", await approve.Content.ReadAsStringAsync());

        var reject = await PostJsonAsync(reception, "/Appointments/UpdateStatus", new { id = overdueId, action = "reject" });
        Assert.Equal(HttpStatusCode.BadRequest, reject.StatusCode);

        var details = await (await reception.GetAsync($"/Appointments/Details/{overdueId}")).Content.ReadAsStringAsync();
        Assert.Contains("Overdue", details);
        Assert.Contains($"/Appointments/Reschedule/{overdueId}", details);

        var (newDate, newTime) = await FindFreeSlotAsync(reception, doctorId, 14);
        var reschedule = await reception.PostFormAsync($"/Appointments/Reschedule/{overdueId}", new()
        {
            ["AppointmentId"] = overdueId.ToString(), ["NewDate"] = newDate.ToString("yyyy-MM-dd"), ["NewTime"] = newTime, ["Remarks"] = "Missed approval window"
        }, $"/Appointments/Reschedule/{overdueId}");
        Assert.True(reschedule.IsRedirectTo($"/Appointments/Details/{overdueId}"), $"{reschedule.StatusCode}");
        var status = await _factory.WithDbAsync(db => db.Appointments.Where(a => a.AppointmentId == overdueId).Select(a => a.Status).SingleAsync());
        Assert.Equal(AppointmentStatus.Rescheduled, status);
    }

    [Fact(DisplayName = "TC-WF-04c Doctor sees an unfinished past visit as Overdue on the dashboard and Upcoming list")]
    public async Task Doctor_SeesOverdueConsultation()
    {
        var doctorId = await DoctorIdAsync(F.DoctorLim);
        var overdueId = await _factory.WithDbAsync(async db =>
        {
            var patientId = await db.Patients.Where(p => p.Email == F.PatientAna).Select(p => p.PatientId).SingleAsync();
            var appt = new Appointment
            {
                PatientId = patientId, DoctorId = doctorId, AppointmentDate = DateTime.Today.AddDays(-3),
                AppointmentTime = new TimeSpan(10, 0, 0), ReasonForVisit = "Overdue consultation test", Status = AppointmentStatus.Approved
            };
            db.Appointments.Add(appt);
            await db.SaveChangesAsync();
            return appt.AppointmentId;
        });
        var doctor = await As(F.DoctorLim);

        var dashboard = await (await doctor.GetAsync("/Dashboard")).Content.ReadAsStringAsync();
        Assert.Contains("Overdue consultation test", dashboard);
        Assert.Contains($"/Consultations/Create?appointmentId={overdueId}", dashboard);
        Assert.Contains("Needs action", dashboard);

        var upcoming = await (await doctor.GetAsync("/Appointments?when=upcoming")).Content.ReadAsStringAsync();
        Assert.Contains("Overdue consultation test", upcoming);
        Assert.Contains("Needs action", upcoming);
    }

    private Task<int> AddAppointmentAsync(int doctorId, DateTime date, TimeSpan time, AppointmentStatus status, string reason) =>
        _factory.WithDbAsync(async db =>
        {
            var patientId = await db.Patients.Where(p => p.Email == F.PatientAna).Select(p => p.PatientId).SingleAsync();
            var appt = new Appointment { PatientId = patientId, DoctorId = doctorId, AppointmentDate = date, AppointmentTime = time, ReasonForVisit = reason, Status = status };
            db.Appointments.Add(appt);
            await db.SaveChangesAsync();
            return appt.AppointmentId;
        });

    [Fact(DisplayName = "TC-WF-04d Doctor cancels an overdue visit only with a reason, and only when overdue")]
    public async Task Doctor_CancelsOverdueVisit_WithReason()
    {
        var doctorId = await DoctorIdAsync(F.DoctorLim);
        var overdueId = await AddAppointmentAsync(doctorId, DateTime.Today.AddDays(-4), new(11, 0, 0), AppointmentStatus.Approved, "Doctor cancel test");
        var futureId = await AddAppointmentAsync(doctorId, DateTime.Today.AddDays(40), new(11, 0, 0), AppointmentStatus.Approved, "Doctor cancel future test");
        var doctor = await As(F.DoctorLim);

        var noReason = await PostJsonAsync(doctor, "/Appointments/UpdateStatus", new { id = overdueId, action = "cancel", remarks = "" });
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);

        var notOverdue = await PostJsonAsync(doctor, "/Appointments/UpdateStatus", new { id = futureId, action = "cancel", remarks = "No reason" });
        Assert.Equal(HttpStatusCode.BadRequest, notOverdue.StatusCode);

        var ok = await PostJsonAsync(doctor, "/Appointments/UpdateStatus", new { id = overdueId, action = "cancel", remarks = "Patient did not show up" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var appt = await _factory.WithDbAsync(db => db.Appointments.AsNoTracking().SingleAsync(a => a.AppointmentId == overdueId));
        Assert.Equal(AppointmentStatus.Cancelled, appt.Status);
        Assert.Contains("Patient did not show up", appt.Remarks);

        // Another doctor cannot touch it.
        var otherId = await AddAppointmentAsync(await DoctorIdAsync(F.DoctorSantos), DateTime.Today.AddDays(-4), new(11, 0, 0), AppointmentStatus.Approved, "Other doctor test");
        var forbidden = await PostJsonAsync(doctor, "/Appointments/UpdateStatus", new { id = otherId, action = "cancel", remarks = "x" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact(DisplayName = "TC-WF-04g Doctor or front desk marks an overdue visit as a no-show; not allowed before the time")]
    public async Task OverdueVisit_MarkedNoShow()
    {
        var doctorId = await DoctorIdAsync(F.DoctorLim);
        var byDoctorId = await AddAppointmentAsync(doctorId, DateTime.Today.AddDays(-6), new(9, 30, 0), AppointmentStatus.Approved, "No-show by doctor test");
        var byDeskId = await AddAppointmentAsync(doctorId, DateTime.Today.AddDays(-6), new(10, 30, 0), AppointmentStatus.Rescheduled, "No-show by desk test");
        var futureId = await AddAppointmentAsync(doctorId, DateTime.Today.AddDays(41), new(9, 30, 0), AppointmentStatus.Approved, "No-show future test");
        var doctor = await As(F.DoctorLim);
        var reception = await As(F.Receptionist);
        var patient = await As(F.PatientAna);

        var tooEarly = await PostJsonAsync(doctor, "/Appointments/UpdateStatus", new { id = futureId, action = "noshow", remarks = "" });
        Assert.Equal(HttpStatusCode.BadRequest, tooEarly.StatusCode);

        var patientTry = await PostJsonAsync(patient, "/Appointments/UpdateStatus", new { id = byDoctorId, action = "noshow", remarks = "" });
        Assert.NotEqual(HttpStatusCode.OK, patientTry.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await PostJsonAsync(doctor, "/Appointments/UpdateStatus", new { id = byDoctorId, action = "noshow", remarks = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PostJsonAsync(reception, "/Appointments/UpdateStatus", new { id = byDeskId, action = "noshow", remarks = "Called twice, no answer" })).StatusCode);

        var closed = await _factory.WithDbAsync(db => db.Appointments.AsNoTracking().Include(a => a.History)
            .Where(a => a.AppointmentId == byDoctorId || a.AppointmentId == byDeskId).ToListAsync());
        Assert.All(closed, a =>
        {
            Assert.Equal(AppointmentStatus.Cancelled, a.Status);
            Assert.Contains(a.History, h => h.Action == "No-show");
        });
        Assert.Contains("Called twice, no answer", closed.Single(a => a.AppointmentId == byDeskId).Remarks);
        Assert.Equal(AppointmentStatus.Approved, await _factory.WithDbAsync(db => db.Appointments.Where(a => a.AppointmentId == futureId).Select(a => a.Status).SingleAsync()));
    }

    [Fact(DisplayName = "TC-WF-04e Doctor's reschedule request goes to the patient, who accepts it")]
    public async Task Doctor_RequestsReschedule_BecomesPending()
    {
        var doctorId = await DoctorIdAsync(F.DoctorLim);
        var overdueId = await AddAppointmentAsync(doctorId, DateTime.Today.AddDays(-5), new(11, 30, 0), AppointmentStatus.Approved, "Doctor reschedule test");
        var doctor = await As(F.DoctorLim);

        var page = await doctor.GetAsync($"/Appointments/Reschedule/{overdueId}");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("Request a new time", await page.Content.ReadAsStringAsync());

        var (newDate, newTime) = await FindFreeSlotAsync(doctor, doctorId, 16);
        var noReason = await doctor.PostFormAsync($"/Appointments/Reschedule/{overdueId}", new()
        {
            ["AppointmentId"] = overdueId.ToString(), ["NewDate"] = newDate.ToString("yyyy-MM-dd"), ["NewTime"] = newTime, ["Remarks"] = ""
        }, $"/Appointments/Reschedule/{overdueId}");
        Assert.Equal(HttpStatusCode.OK, noReason.StatusCode); // form re-shown with the error
        Assert.Contains("Please enter a reason", await noReason.Content.ReadAsStringAsync());

        var send = await doctor.PostFormAsync($"/Appointments/Reschedule/{overdueId}", new()
        {
            ["AppointmentId"] = overdueId.ToString(), ["NewDate"] = newDate.ToString("yyyy-MM-dd"), ["NewTime"] = newTime, ["Remarks"] = "Patient missed the visit"
        }, $"/Appointments/Reschedule/{overdueId}");
        Assert.True(send.IsRedirectTo($"/Appointments/Details/{overdueId}"), $"{send.StatusCode}");

        var appt = await _factory.WithDbAsync(db => db.Appointments.AsNoTracking().SingleAsync(a => a.AppointmentId == overdueId));
        Assert.Equal(AppointmentStatus.Pending, appt.Status);
        Assert.Equal(newDate.Date, appt.AppointmentDate);
        var history = await _factory.WithDbAsync(db => db.AppointmentHistories.AsNoTracking().Where(h => h.AppointmentId == overdueId).Select(h => h.Action).ToListAsync());
        Assert.Contains("Reschedule requested", history);
        Assert.True(appt.AwaitingPatientConfirmation);

        // The request goes to the patient, not the front desk: the receptionist cannot approve it.
        var reception = await As(F.Receptionist);
        var approve = await PostJsonAsync(reception, "/Appointments/UpdateStatus", new { id = overdueId, action = "approve" });
        Assert.Equal(HttpStatusCode.BadRequest, approve.StatusCode);

        // The patient sees the proposal and accepts it → confirmed as Rescheduled.
        var patient = await As(F.PatientAna);
        var details = await (await patient.GetAsync($"/Appointments/Details/{overdueId}")).Content.ReadAsStringAsync();
        Assert.Contains("Your doctor proposed a new time", details);
        var accept = await PostJsonAsync(patient, "/Appointments/UpdateStatus", new { id = overdueId, action = "accept-time" });
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        appt = await _factory.WithDbAsync(db => db.Appointments.AsNoTracking().SingleAsync(a => a.AppointmentId == overdueId));
        Assert.Equal(AppointmentStatus.Rescheduled, appt.Status);
        Assert.False(appt.AwaitingPatientConfirmation);

        // A visit that is not overdue cannot be sent back by the doctor.
        var futureId = await AddAppointmentAsync(doctorId, DateTime.Today.AddDays(41), new(11, 30, 0), AppointmentStatus.Approved, "Doctor reschedule future test");
        var refused = await doctor.GetAsync($"/Appointments/Reschedule/{futureId}");
        Assert.True(refused.IsRedirectTo($"/Appointments/Details/{futureId}"), $"{refused.StatusCode}");
    }

    [Fact(DisplayName = "TC-WF-04f Patient declines the doctor's proposed time → appointment cancelled")]
    public async Task Patient_DeclinesProposedTime()
    {
        var doctorId = await DoctorIdAsync(F.DoctorLim);
        var overdueId = await AddAppointmentAsync(doctorId, DateTime.Today.AddDays(-6), new(14, 30, 0), AppointmentStatus.Approved, "Decline proposal test");
        var doctor = await As(F.DoctorLim);
        var (newDate, newTime) = await FindFreeSlotAsync(doctor, doctorId, 18);
        var send = await doctor.PostFormAsync($"/Appointments/Reschedule/{overdueId}", new()
        {
            ["AppointmentId"] = overdueId.ToString(), ["NewDate"] = newDate.ToString("yyyy-MM-dd"), ["NewTime"] = newTime, ["Remarks"] = "Doctor was away"
        }, $"/Appointments/Reschedule/{overdueId}");
        Assert.True(send.IsRedirectTo($"/Appointments/Details/{overdueId}"), $"{send.StatusCode}");

        // Another patient cannot answer it.
        var otherPatient = await As(F.PatientMiguel);
        var foreign = await PostJsonAsync(otherPatient, "/Appointments/UpdateStatus", new { id = overdueId, action = "accept-time" });
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);

        var patient = await As(F.PatientAna);
        var decline = await PostJsonAsync(patient, "/Appointments/UpdateStatus", new { id = overdueId, action = "decline-time", remarks = "Cannot make it" });
        Assert.Equal(HttpStatusCode.OK, decline.StatusCode);
        var appt = await _factory.WithDbAsync(db => db.Appointments.AsNoTracking().SingleAsync(a => a.AppointmentId == overdueId));
        Assert.Equal(AppointmentStatus.Cancelled, appt.Status);
        Assert.Contains("Cannot make it", appt.Remarks);
    }

    [Fact(DisplayName = "TC-WF-05b A finalized consultation's clinical notes are locked; only the patient summary can change")]
    public async Task FinalizedConsultation_ClinicalNotesLocked()
    {
        var doctorId = await DoctorIdAsync(F.DoctorLim);
        var apptId = await AddAppointmentAsync(doctorId, DateTime.Today.AddDays(-8), new(9, 0, 0), AppointmentStatus.Completed, "Finalized lock test");
        var recordId = await _factory.WithDbAsync(async db =>
        {
            var appt = await db.Appointments.SingleAsync(a => a.AppointmentId == apptId);
            var c = new ConsultationRecord
            {
                AppointmentId = apptId, PatientId = appt.PatientId, DoctorId = doctorId, ConsultationDate = appt.AppointmentDate,
                Diagnosis = "Original diagnosis", PrescriptionNotes = "Original Rx", Status = ConsultationStatus.Finalized
            };
            db.ConsultationRecords.Add(c);
            await db.SaveChangesAsync();
            return c.ConsultationId;
        });
        var doctor = await As(F.DoctorLim);

        var page = await (await doctor.GetAsync($"/Consultations/Edit/{recordId}")).Content.ReadAsStringAsync();
        Assert.Contains("This record is finalized", page);

        var post = await doctor.PostFormAsync($"/Consultations/Edit/{recordId}", new()
        {
            ["ConsultationId"] = recordId.ToString(), ["AppointmentId"] = apptId.ToString(),
            ["ConsultationDate"] = DateTime.Today.ToString("yyyy-MM-dd"), ["Diagnosis"] = "Tampered diagnosis",
            ["PrescriptionNotes"] = "Tampered Rx", ["Status"] = "1", // try to reopen as Draft
            ["PatientSummary"] = "Rest and fluids.", ["IsReleasedToPatient"] = "true"
        }, $"/Consultations/Edit/{recordId}");
        Assert.True(post.IsRedirectTo($"/Consultations/Details/{recordId}"), $"{post.StatusCode}");

        var saved = await _factory.WithDbAsync(db => db.ConsultationRecords.AsNoTracking().SingleAsync(c => c.ConsultationId == recordId));
        Assert.Equal("Original diagnosis", saved.Diagnosis);
        Assert.Equal("Original Rx", saved.PrescriptionNotes);
        Assert.Equal(ConsultationStatus.Finalized, saved.Status);
        Assert.Equal("Rest and fluids.", saved.PatientSummary);
        Assert.True(saved.IsReleasedToPatient);
    }

    [Fact(DisplayName = "TC-WF-05 Doctor records a consultation and the appointment becomes Completed")]
    public async Task Doctor_RecordsConsultation()
    {
        // An approved appointment of Dr. Santos dated today (seed creates one at 16:30 on weekdays) or create one in the past.
        var apptId = await _factory.WithDbAsync(async db =>
        {
            var santos = await db.Doctors.SingleAsync(d => d.Email == F.DoctorSantos);
            var patient = await db.Patients.FirstAsync(p => p.AccountStatus == RecordStatus.Active);
            var a = new Appointment
            {
                PatientId = patient.PatientId, DoctorId = santos.DoctorId, AppointmentDate = DateTime.Today.AddDays(-1),
                AppointmentTime = new TimeSpan(15, 0, 0), ReasonForVisit = "Consultation test", Status = AppointmentStatus.Approved
            };
            db.Appointments.Add(a);
            await db.SaveChangesAsync();
            return a.AppointmentId;
        });

        var doctor = await As(F.DoctorSantos);
        Assert.Equal(HttpStatusCode.OK, (await doctor.GetAsync($"/Consultations/Create?appointmentId={apptId}")).StatusCode);
        var response = await doctor.PostFormAsync("/Consultations/Create", new()
        {
            ["AppointmentId"] = apptId.ToString(), ["ConsultationDate"] = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd"),
            ["Diagnosis"] = "Acute bronchitis", ["TreatmentNotes"] = "Rest and fluids", ["PrescriptionNotes"] = "None",
            ["FollowUpDate"] = DateTime.Today.AddDays(14).ToString("yyyy-MM-dd"), ["Status"] = "2",
            ["PatientSummary"] = "Mild chest infection. Rest and drink fluids.", ["IsReleasedToPatient"] = "true", ["CompleteAppointment"] = "true"
        }, $"/Consultations/Create?appointmentId={apptId}");
        Assert.True(response.IsRedirectTo("/Consultations/Details/"), $"{response.StatusCode}");

        var (status, consult) = await _factory.WithDbAsync(async db => (
            await db.Appointments.Where(a => a.AppointmentId == apptId).Select(a => a.Status).SingleAsync(),
            await db.ConsultationRecords.AsNoTracking().SingleAsync(c => c.AppointmentId == apptId)));
        Assert.Equal(AppointmentStatus.Completed, status);
        Assert.Equal("Acute bronchitis", consult.Diagnosis);
        Assert.True(consult.IsReleasedToPatient);

        // A second consultation for the same appointment is not allowed
        var again = await doctor.GetAsync($"/Consultations/Create?appointmentId={apptId}");
        Assert.True(again.IsRedirectTo($"/Consultations/Edit/{consult.ConsultationId}"));
    }

    [Fact(DisplayName = "TC-WF-06 A doctor cannot record a consultation for another doctor's appointment")]
    public async Task Doctor_CannotRecordForOthers()
    {
        var limAppt = await _factory.WithDbAsync(db => db.Appointments.Where(a => a.Doctor!.Email == F.DoctorLim).Select(a => a.AppointmentId).FirstAsync());
        var santos = await As(F.DoctorSantos);
        Assert.True((await santos.GetAsync($"/Consultations/Create?appointmentId={limAppt}")).IsRedirectTo("/Account/AccessDenied"));
    }

    private Task<int> AddSantosAppointmentAsync(DateTime date, AppointmentStatus status, int hour) =>
        _factory.WithDbAsync(async db =>
        {
            var santos = await db.Doctors.SingleAsync(d => d.Email == F.DoctorSantos);
            var patient = await db.Patients.FirstAsync(p => p.AccountStatus == RecordStatus.Active);
            var a = new Appointment
            {
                PatientId = patient.PatientId, DoctorId = santos.DoctorId, AppointmentDate = date,
                AppointmentTime = new TimeSpan(hour, 0, 0), ReasonForVisit = "Early consultation test", Status = status
            };
            db.Appointments.Add(a);
            await db.SaveChangesAsync();
            return a.AppointmentId;
        });

    [Fact(DisplayName = "TC-WF-10 Doctor starts a consultation early; the appointment is completed and the change is recorded")]
    public async Task Doctor_StartsConsultationEarly()
    {
        var apptId = await AddSantosAppointmentAsync(DateTime.Today.AddDays(10), AppointmentStatus.Approved, 7);
        var doctor = await As(F.DoctorSantos);

        // The details page offers the early option; the normal form refuses without it.
        Assert.Contains("Start consultation early", await (await doctor.GetAsync($"/Appointments/Details/{apptId}")).Content.ReadAsStringAsync());
        Assert.True((await doctor.GetAsync($"/Consultations/Create?appointmentId={apptId}")).IsRedirectTo($"/Appointments/Details/{apptId}"));

        var form = await doctor.GetAsync($"/Consultations/Create?appointmentId={apptId}&early=true");
        Assert.Equal(HttpStatusCode.OK, form.StatusCode);
        Assert.Contains("Early consultation", await form.Content.ReadAsStringAsync());

        // Even if "complete" is not sent, an early consultation always completes the appointment.
        var response = await doctor.PostFormAsync("/Consultations/Create", new()
        {
            ["AppointmentId"] = apptId.ToString(), ["Early"] = "true", ["ConsultationDate"] = DateTime.Today.ToString("yyyy-MM-dd"),
            ["Diagnosis"] = "Seen early", ["Status"] = "2", ["CompleteAppointment"] = "false"
        }, $"/Consultations/Create?appointmentId={apptId}&early=true");
        Assert.True(response.IsRedirectTo("/Consultations/Details/"), $"{response.StatusCode}");

        var (status, history) = await _factory.WithDbAsync(async db => (
            await db.Appointments.Where(a => a.AppointmentId == apptId).Select(a => a.Status).SingleAsync(),
            await db.AppointmentHistories.Where(h => h.AppointmentId == apptId).Select(h => h.Action).ToListAsync()));
        Assert.Equal(AppointmentStatus.Completed, status);
        Assert.Contains("Completed early", history);
    }

    [Fact(DisplayName = "TC-WF-11 Pending requests and other doctors' appointments cannot be started early")]
    public async Task StartEarly_IsLimited()
    {
        var pendingId = await AddSantosAppointmentAsync(DateTime.Today.AddDays(11), AppointmentStatus.Pending, 7);
        var santos = await As(F.DoctorSantos);
        Assert.DoesNotContain("Start consultation early", await (await santos.GetAsync($"/Appointments/Details/{pendingId}")).Content.ReadAsStringAsync());
        Assert.True((await santos.GetAsync($"/Consultations/Create?appointmentId={pendingId}&early=true")).IsRedirectTo($"/Appointments/Details/{pendingId}"));

        var approvedId = await AddSantosAppointmentAsync(DateTime.Today.AddDays(12), AppointmentStatus.Approved, 7);
        var lim = await As(F.DoctorLim);
        Assert.True((await lim.GetAsync($"/Consultations/Create?appointmentId={approvedId}&early=true")).IsRedirectTo("/Account/AccessDenied"));
    }

    [Fact(DisplayName = "TC-WF-09 Submitting the booking form without choosing a time shows a validation message")]
    public async Task MissingTime_ShowsValidationError()
    {
        var doctorId = await DoctorIdAsync(F.DoctorSantos);
        var patient = await As(F.PatientMiguel);
        var response = await patient.PostFormAsync("/Appointments/Create", new()
        {
            ["DoctorId"] = doctorId.ToString(), ["AppointmentDate"] = DateTime.Today.AddDays(7).ToString("yyyy-MM-dd"),
            ["AppointmentTime"] = "", ["ReasonForVisit"] = "No time selected"
        }, "/Appointments/Create");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Please choose an available time slot", await response.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "TC-WF-08 AJAX doctor lookup filters by specialization and lists working days")]
    public async Task AvailableDoctors_FiltersBySpecialization()
    {
        var cardiologyId = await _factory.WithDbAsync(db => db.Specializations.Where(s => s.Name == "Cardiology").Select(s => s.SpecializationId).SingleAsync());
        var patient = await As(F.PatientMiguel);
        using var doc = JsonDocument.Parse(await patient.GetStringAsync($"/Appointments/AvailableDoctors?specializationId={cardiologyId}"));
        var list = doc.RootElement.EnumerateArray().ToList();
        Assert.NotEmpty(list);
        Assert.All(list, d => Assert.Equal("Cardiology", d.GetProperty("specialization").GetString()));
        Assert.Contains(1, list[0].GetProperty("days").EnumerateArray().Select(x => x.GetInt32())); // Monday
    }

    [Fact(DisplayName = "TC-WF-07 Calendar and AJAX filter endpoints return the user's appointments")]
    public async Task Calendar_And_Filters()
    {
        var reception = await As(F.Receptionist);
        var start = DateTime.Today.AddDays(-30).ToString("yyyy-MM-dd");
        var end = DateTime.Today.AddDays(30).ToString("yyyy-MM-dd");
        using var events = JsonDocument.Parse(await reception.GetStringAsync($"/Appointments/CalendarEvents?start={start}&end={end}"));
        Assert.True(events.RootElement.GetArrayLength() > 0);

        var req = new HttpRequestMessage(HttpMethod.Get, "/Appointments?status=Completed");
        req.Headers.Add("X-Requested-With", "XMLHttpRequest");
        var partial = await (await reception.SendAsync(req)).Content.ReadAsStringAsync();
        Assert.Contains("Completed", partial);
        Assert.DoesNotContain(">Pending</span>", partial);
    }
}
