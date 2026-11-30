using System.Net;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using F = ClinicManagementSystem.Tests.Infrastructure.ClinicWebApplicationFactory;

namespace ClinicManagementSystem.Tests.Integration;

/// <summary>Role restrictions and record-ownership checks (URL / ID tampering).</summary>
public class AuthorizationTests : IClassFixture<ClinicWebApplicationFactory>
{
    private readonly ClinicWebApplicationFactory _factory;
    public AuthorizationTests(ClinicWebApplicationFactory factory) => _factory = factory;

    private async Task<HttpClient> As(string email)
    {
        var client = _factory.CreateBrowserClient();
        await client.LoginAsync(email);
        return client;
    }

    [Theory(DisplayName = "TC-AUTHZ-01 Roles cannot open pages outside their permissions")]
    [InlineData(F.PatientMiguel, "/Patients")]
    [InlineData(F.PatientMiguel, "/Users")]
    [InlineData(F.PatientMiguel, "/Consultations")]
    [InlineData(F.PatientMiguel, "/Doctors/Create")]
    [InlineData(F.Receptionist, "/Users")]
    [InlineData(F.Receptionist, "/Consultations")]
    [InlineData(F.Receptionist, "/Specializations/Create")]
    [InlineData(F.DoctorSantos, "/Patients")]
    [InlineData(F.DoctorSantos, "/Appointments/Create")]
    public async Task Forbidden_RedirectsToAccessDenied(string email, string url)
    {
        var client = await As(email);
        var response = await client.GetAsync(url);
        Assert.True(response.IsRedirectTo("/Account/AccessDenied"), $"{email} → {url}: {response.StatusCode} {response.Headers.Location}");
    }

    [Theory(DisplayName = "TC-AUTHZ-02 Roles can open pages within their permissions")]
    [InlineData(F.Admin, "/Users")]
    [InlineData(F.Admin, "/Consultations")]
    [InlineData(F.Receptionist, "/Patients")]
    [InlineData(F.Receptionist, "/Appointments/Create")]
    [InlineData(F.DoctorSantos, "/Consultations")]
    [InlineData(F.DoctorSantos, "/DoctorSchedules")]
    [InlineData(F.PatientMiguel, "/Appointments/Create")]
    [InlineData(F.PatientMiguel, "/Consultations/MySummaries")]
    public async Task Allowed_ReturnsOk(string email, string url)
    {
        var client = await As(email);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
    }

    [Fact(DisplayName = "TC-AUTHZ-03 A patient cannot open another patient's appointment by changing the ID")]
    public async Task Patient_CannotViewOthersAppointment()
    {
        var othersId = await _factory.WithDbAsync(db => db.Appointments
            .Where(a => a.Patient!.Email != F.PatientMiguel).Select(a => a.AppointmentId).FirstAsync());
        var ownId = await _factory.WithDbAsync(db => db.Appointments
            .Where(a => a.Patient!.Email == F.PatientMiguel).Select(a => a.AppointmentId).FirstAsync());

        var client = await As(F.PatientMiguel);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/Appointments/Details/{ownId}")).StatusCode);
        Assert.True((await client.GetAsync($"/Appointments/Details/{othersId}")).IsRedirectTo("/Account/AccessDenied"));
    }

    [Fact(DisplayName = "TC-AUTHZ-04 A doctor cannot open consultations of patients not assigned to them")]
    public async Task Doctor_CannotViewUnassignedConsultation()
    {
        // A consultation written by another doctor for a patient Dr. Santos has never seen.
        var foreignId = await _factory.WithDbAsync(async db =>
        {
            var santosId = await db.Doctors.Where(d => d.Email == F.DoctorSantos).Select(d => d.DoctorId).FirstAsync();
            var santosPatients = await db.Appointments.Where(a => a.DoctorId == santosId).Select(a => a.PatientId).Distinct().ToListAsync();
            return await db.ConsultationRecords.Where(c => c.DoctorId != santosId && !santosPatients.Contains(c.PatientId))
                .Select(c => (int?)c.ConsultationId).FirstOrDefaultAsync();
        });
        if (foreignId is null)
        {
            // Seed data randomly assigned every patient to Dr. Santos – create an isolated record instead.
            foreignId = await _factory.WithDbAsync(async db =>
            {
                var lim = await db.Doctors.FirstAsync(d => d.Email == F.DoctorLim);
                var p = new Patient { FirstName = "Isolated", LastName = "Case", ContactNumber = "0900", DateOfBirth = new DateTime(1990, 1, 1), Gender = Gender.Male };
                db.Patients.Add(p);
                await db.SaveChangesAsync();
                var a = new Appointment { PatientId = p.PatientId, DoctorId = lim.DoctorId, AppointmentDate = DateTime.Today.AddDays(-3), AppointmentTime = new(9, 0, 0), ReasonForVisit = "Test", Status = AppointmentStatus.Completed };
                db.Appointments.Add(a);
                await db.SaveChangesAsync();
                var c = new ConsultationRecord { AppointmentId = a.AppointmentId, PatientId = p.PatientId, DoctorId = lim.DoctorId, Diagnosis = "Confidential" };
                db.ConsultationRecords.Add(c);
                await db.SaveChangesAsync();
                return (int?)c.ConsultationId;
            });
        }

        var client = await As(F.DoctorSantos);
        Assert.True((await client.GetAsync($"/Consultations/Details/{foreignId}")).IsRedirectTo("/Account/AccessDenied"));
        Assert.True((await client.GetAsync($"/Consultations/Edit/{foreignId}")).IsRedirectTo("/Account/AccessDenied"));
    }

    [Fact(DisplayName = "TC-AUTHZ-05 Patients only see summaries released to them")]
    public async Task Patient_CannotSeeUnreleasedOrForeignSummary()
    {
        var (unreleasedOwn, foreignReleased) = await _factory.WithDbAsync(async db =>
        {
            var miguel = await db.Patients.FirstAsync(p => p.Email == F.PatientMiguel);
            var own = await db.ConsultationRecords.FirstAsync(c => c.PatientId == miguel.PatientId);
            own.IsReleasedToPatient = false;
            await db.SaveChangesAsync();
            var foreign = await db.ConsultationRecords.FirstAsync(c => c.PatientId != miguel.PatientId && c.IsReleasedToPatient);
            return (own.ConsultationId, foreign.ConsultationId);
        });

        var client = await As(F.PatientMiguel);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Consultations/Summary/{unreleasedOwn}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Consultations/Summary/{foreignReleased}")).StatusCode);
        // and never the clinical record page
        Assert.True((await client.GetAsync($"/Consultations/Details/{unreleasedOwn}")).IsRedirectTo("/Account/AccessDenied"));
    }

    [Fact(DisplayName = "TC-AUTHZ-06 A patient cannot approve their own request through the AJAX endpoint")]
    public async Task Patient_CannotApproveViaAjax()
    {
        var pendingId = await _factory.WithDbAsync(db => db.Appointments
            .Where(a => a.Patient!.Email == F.PatientMiguel && a.Status == AppointmentStatus.Pending).Select(a => a.AppointmentId).FirstAsync());

        var client = await As(F.PatientMiguel);
        var token = await client.GetAntiForgeryTokenAsync("/Dashboard");
        var request = new HttpRequestMessage(HttpMethod.Post, "/Appointments/UpdateStatus")
        {
            Content = new StringContent($"{{\"id\":{pendingId},\"action\":\"approve\"}}", System.Text.Encoding.UTF8, "application/json")
        };
        request.Headers.Add("RequestVerificationToken", token);
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var status = await _factory.WithDbAsync(db => db.Appointments.Where(a => a.AppointmentId == pendingId).Select(a => a.Status).FirstAsync());
        Assert.Equal(AppointmentStatus.Pending, status);
    }

    [Fact(DisplayName = "TC-AUTHZ-07 A doctor cannot edit another doctor's schedule")]
    public async Task Doctor_CannotEditOtherSchedule()
    {
        var limScheduleId = await _factory.WithDbAsync(db => db.DoctorSchedules
            .Where(s => s.Doctor!.Email == F.DoctorLim).Select(s => s.ScheduleId).FirstAsync());
        var client = await As(F.DoctorSantos);
        Assert.True((await client.GetAsync($"/DoctorSchedules/Edit/{limScheduleId}")).IsRedirectTo("/Account/AccessDenied"));
    }
}
