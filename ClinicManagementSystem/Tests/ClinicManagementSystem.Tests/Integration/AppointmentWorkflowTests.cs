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
