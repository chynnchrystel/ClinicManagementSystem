using System.Net;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using F = ClinicManagementSystem.Tests.Infrastructure.ClinicWebApplicationFactory;

namespace ClinicManagementSystem.Tests.Integration;

/// <summary>Create / read / update / deactivate through the real MVC endpoints.</summary>
public class CrudTests : IClassFixture<ClinicWebApplicationFactory>
{
    private readonly ClinicWebApplicationFactory _factory;
    public CrudTests(ClinicWebApplicationFactory factory) => _factory = factory;

    private async Task<HttpClient> As(string email)
    {
        var client = _factory.CreateBrowserClient();
        await client.LoginAsync(email);
        return client;
    }

    // ------------------------------------------------------------------ Patients
    [Fact(DisplayName = "TC-PAT-01 Receptionist registers, views, edits and deactivates a patient")]
    public async Task Patient_FullLifecycle()
    {
        var client = await As(F.Receptionist);

        var create = await client.PostFormAsync("/Patients/Create", new()
        {
            ["FirstName"] = "Carmen", ["LastName"] = "Velasco", ["DateOfBirth"] = "1979-08-15", ["Gender"] = "2",
            ["ContactNumber"] = "+63 917 123 0000", ["Email"] = "carmen.velasco@mail.example", ["AccountStatus"] = "1"
        }, "/Patients/Create");
        Assert.True(create.IsRedirectTo("/Patients/Details/"), $"{create.StatusCode}");
        var id = await _factory.WithDbAsync(db => db.Patients.Where(p => p.Email == "carmen.velasco@mail.example").Select(p => p.PatientId).SingleAsync());

        // Read + live search partial (AJAX)
        Assert.Contains("Carmen Velasco", await client.GetStringAsync($"/Patients/Details/{id}"));
        var ajax = new HttpRequestMessage(HttpMethod.Get, "/Patients?search=Velasco");
        ajax.Headers.Add("X-Requested-With", "XMLHttpRequest");
        var partial = await (await client.SendAsync(ajax)).Content.ReadAsStringAsync();
        Assert.Contains("Carmen Velasco", partial);
        Assert.DoesNotContain("<html", partial); // only the table partial is returned

        // Update
        var edit = await client.PostFormAsync($"/Patients/Edit/{id}", new()
        {
            ["PatientId"] = id.ToString(), ["FirstName"] = "Carmen", ["LastName"] = "Velasco-Cruz", ["DateOfBirth"] = "1979-08-15",
            ["Gender"] = "2", ["ContactNumber"] = "+63 917 123 9999", ["Email"] = "carmen.velasco@mail.example", ["AccountStatus"] = "1"
        }, $"/Patients/Edit/{id}");
        Assert.True(edit.IsRedirectTo($"/Patients/Details/{id}"));

        // Deactivate
        var toggle = await client.PostFormAsync($"/Patients/ToggleStatus/{id}", new());
        Assert.True(toggle.IsRedirectTo($"/Patients/Details/{id}"));

        var saved = await _factory.WithDbAsync(db => db.Patients.AsNoTracking().SingleAsync(p => p.PatientId == id));
        Assert.Equal("Velasco-Cruz", saved.LastName);
        Assert.Equal("+63 917 123 9999", saved.ContactNumber);
        Assert.Equal(RecordStatus.Inactive, saved.AccountStatus);
    }

    [Fact(DisplayName = "TC-PAT-02 Server-side validation rejects an invalid patient form")]
    public async Task Patient_InvalidForm_IsRejected()
    {
        var client = await As(F.Receptionist);
        var before = await _factory.WithDbAsync(db => db.Patients.CountAsync());
        // 1) Missing required field (data-annotation validation)
        var missing = await client.PostFormAsync("/Patients/Create", new()
        {
            ["FirstName"] = "", ["LastName"] = "NoFirstName", ["DateOfBirth"] = "1990-01-01",
            ["Gender"] = "1", ["ContactNumber"] = "0917", ["AccountStatus"] = "1"
        }, "/Patients/Create");
        Assert.Equal(HttpStatusCode.OK, missing.StatusCode); // form redisplayed with errors
        Assert.Contains("The First Name field is required", await missing.Content.ReadAsStringAsync());

        // 2) Business rule (IValidatableObject): birth date in the future
        var future = await client.PostFormAsync("/Patients/Create", new()
        {
            ["FirstName"] = "Future", ["LastName"] = "Baby", ["DateOfBirth"] = DateTime.Today.AddDays(5).ToString("yyyy-MM-dd"),
            ["Gender"] = "1", ["ContactNumber"] = "0917", ["AccountStatus"] = "1"
        }, "/Patients/Create");
        Assert.Equal(HttpStatusCode.OK, future.StatusCode);
        Assert.Contains("cannot be in the future", await future.Content.ReadAsStringAsync());
        Assert.Equal(before, await _factory.WithDbAsync(db => db.Patients.CountAsync()));
    }

    // ------------------------------------------------------------------ Specializations
    [Fact(DisplayName = "TC-SPEC-01 Admin creates, edits and deletes a specialization; duplicates are rejected")]
    public async Task Specialization_Crud()
    {
        var client = await As(F.Admin);
        var create = await client.PostFormAsync("/Specializations/Create", new() { ["Name"] = "Neurology", ["Description"] = "Brain and nerves", ["Status"] = "1" }, "/Specializations/Create");
        Assert.True(create.IsRedirectTo("/Specializations"));
        var id = await _factory.WithDbAsync(db => db.Specializations.Where(s => s.Name == "Neurology").Select(s => s.SpecializationId).SingleAsync());

        var duplicate = await client.PostFormAsync("/Specializations/Create", new() { ["Name"] = "Neurology", ["Status"] = "1" }, "/Specializations/Create");
        Assert.Contains("already exists", await duplicate.Content.ReadAsStringAsync());

        var edit = await client.PostFormAsync($"/Specializations/Edit/{id}", new() { ["SpecializationId"] = id.ToString(), ["Name"] = "Neurology", ["Description"] = "Updated", ["Status"] = "0" }, $"/Specializations/Edit/{id}");
        Assert.True(edit.IsRedirectTo("/Specializations"));
        Assert.Equal(RecordStatus.Inactive, await _factory.WithDbAsync(db => db.Specializations.Where(s => s.SpecializationId == id).Select(s => s.Status).SingleAsync()));

        var delete = await client.PostFormAsync($"/Specializations/Delete/{id}", new(), $"/Specializations/Delete/{id}");
        Assert.True(delete.IsRedirectTo("/Specializations"));
        Assert.False(await _factory.WithDbAsync(db => db.Specializations.AnyAsync(s => s.SpecializationId == id)));
    }

    [Fact(DisplayName = "TC-SPEC-02 A specialization in use is deactivated instead of deleted")]
    public async Task Specialization_InUse_IsDeactivated()
    {
        var id = await _factory.WithDbAsync(db => db.Specializations.Where(s => s.Name == "Cardiology").Select(s => s.SpecializationId).SingleAsync());
        var client = await As(F.Admin);
        await client.PostFormAsync($"/Specializations/Delete/{id}", new(), $"/Specializations/Delete/{id}");
        var spec = await _factory.WithDbAsync(db => db.Specializations.AsNoTracking().SingleOrDefaultAsync(s => s.SpecializationId == id));
        Assert.NotNull(spec);
        Assert.Equal(RecordStatus.Inactive, spec!.Status);
        // restore for other tests
        await _factory.WithDbAsync(async db => { (await db.Specializations.FindAsync(id))!.Status = RecordStatus.Active; return await db.SaveChangesAsync(); });
    }

    // ------------------------------------------------------------------ Doctors
    [Fact(DisplayName = "TC-DOC-01 Admin adds, edits and deletes a doctor (with login account)")]
    public async Task Doctor_Crud()
    {
        var client = await As(F.Admin);
        var specId = await _factory.WithDbAsync(db => db.Specializations.Where(s => s.Name == "Pediatrics").Select(s => s.SpecializationId).SingleAsync());

        var token = await client.GetAntiForgeryTokenAsync("/Doctors/Create");
        using var form = new MultipartFormDataContent
        {
            { new StringContent("Hana"), "FirstName" }, { new StringContent("Mercado"), "LastName" },
            { new StringContent("dr.mercado@clinic.local"), "Email" }, { new StringContent("+63 917 222 3333"), "ContactNumber" },
            { new StringContent(specId.ToString()), "SpecializationId" }, { new StringContent("PRC-0999001"), "LicenseNumber" },
            { new StringContent("1"), "AvailabilityStatus" }, { new StringContent("true"), "CreateAccount" },
            { new StringContent("Doctor@123"), "InitialPassword" }, { new StringContent(token), "__RequestVerificationToken" }
        };
        var create = await client.PostAsync("/Doctors/Create", form);
        Assert.True(create.IsRedirectTo("/Doctors/Details/"), $"{create.StatusCode}");
        var doctor = await _factory.WithDbAsync(db => db.Doctors.AsNoTracking().SingleAsync(d => d.LicenseNumber == "PRC-0999001"));
        Assert.NotNull(doctor.UserId);

        // The new doctor can sign in
        var docClient = _factory.CreateBrowserClient();
        Assert.True((await docClient.LoginAsync("dr.mercado@clinic.local", "Doctor@123")).IsRedirectToDashboard());

        // Edit
        var editToken = await client.GetAntiForgeryTokenAsync($"/Doctors/Edit/{doctor.DoctorId}");
        using var editForm = new MultipartFormDataContent
        {
            { new StringContent(doctor.DoctorId.ToString()), "DoctorId" }, { new StringContent("Hana"), "FirstName" }, { new StringContent("Mercado"), "LastName" },
            { new StringContent("dr.mercado@clinic.local"), "Email" }, { new StringContent("+63 917 222 3333"), "ContactNumber" },
            { new StringContent(specId.ToString()), "SpecializationId" }, { new StringContent("PRC-0999001"), "LicenseNumber" },
            { new StringContent("2"), "AvailabilityStatus" }, { new StringContent(editToken), "__RequestVerificationToken" }
        };
        Assert.True((await client.PostAsync($"/Doctors/Edit/{doctor.DoctorId}", editForm)).IsRedirectTo($"/Doctors/Details/{doctor.DoctorId}"));
        Assert.Equal(AvailabilityStatus.OnLeave, await _factory.WithDbAsync(db => db.Doctors.Where(d => d.DoctorId == doctor.DoctorId).Select(d => d.AvailabilityStatus).SingleAsync()));

        // Delete (no appointments → permanent)
        var delete = await client.PostFormAsync($"/Doctors/Delete/{doctor.DoctorId}", new(), $"/Doctors/Delete/{doctor.DoctorId}");
        Assert.True(delete.IsRedirectTo("/Doctors"));
        Assert.False(await _factory.WithDbAsync(db => db.Doctors.AnyAsync(d => d.DoctorId == doctor.DoctorId)));
    }

    [Fact(DisplayName = "TC-DOC-02 Duplicate license numbers are rejected")]
    public async Task Doctor_DuplicateLicense_IsRejected()
    {
        var client = await As(F.Admin);
        var specId = await _factory.WithDbAsync(db => db.Specializations.Select(s => s.SpecializationId).FirstAsync());
        var token = await client.GetAntiForgeryTokenAsync("/Doctors/Create");
        using var form = new MultipartFormDataContent
        {
            { new StringContent("Copy"), "FirstName" }, { new StringContent("Cat"), "LastName" }, { new StringContent("copy@clinic.local"), "Email" },
            { new StringContent("0917"), "ContactNumber" }, { new StringContent(specId.ToString()), "SpecializationId" },
            { new StringContent("PRC-0102345"), "LicenseNumber" }, { new StringContent("1"), "AvailabilityStatus" }, { new StringContent(token), "__RequestVerificationToken" }
        };
        var response = await client.PostAsync("/Doctors/Create", form);
        Assert.Contains("already registered", await response.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "TC-DOC-03 Uploading a non-image file as profile picture is rejected")]
    public async Task Doctor_FakeImage_IsRejected()
    {
        var client = await As(F.Admin);
        var specId = await _factory.WithDbAsync(db => db.Specializations.Select(s => s.SpecializationId).FirstAsync());
        var token = await client.GetAntiForgeryTokenAsync("/Doctors/Create");
        var fake = new ByteArrayContent("MZ this is an exe"u8.ToArray());
        fake.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        using var form = new MultipartFormDataContent
        {
            { new StringContent("Img"), "FirstName" }, { new StringContent("Test"), "LastName" }, { new StringContent("img@clinic.local"), "Email" },
            { new StringContent("0917"), "ContactNumber" }, { new StringContent(specId.ToString()), "SpecializationId" },
            { new StringContent("PRC-IMG-1"), "LicenseNumber" }, { new StringContent("1"), "AvailabilityStatus" },
            { fake, "ProfileImage", "photo.png" }, { new StringContent(token), "__RequestVerificationToken" }
        };
        var response = await client.PostAsync("/Doctors/Create", form);
        Assert.Contains("does not match a valid image", await response.Content.ReadAsStringAsync());
        Assert.False(await _factory.WithDbAsync(db => db.Doctors.AnyAsync(d => d.LicenseNumber == "PRC-IMG-1")));
    }

    // ------------------------------------------------------------------ Schedules
    [Fact(DisplayName = "TC-SCH-05 Doctor adds own schedule; overlapping schedule is rejected")]
    public async Task Schedule_CreateAndOverlap()
    {
        var client = await As(F.DoctorSantos);
        // Sunday has no seeded schedule for anyone.
        var ok = await client.PostFormAsync("/DoctorSchedules/Create", new()
        {
            ["AvailableDay"] = "Sunday", ["StartTime"] = "09:00", ["EndTime"] = "11:00", ["SlotDurationMinutes"] = "30", ["Status"] = "1"
        }, "/DoctorSchedules/Create");
        Assert.True(ok.IsRedirectTo("/DoctorSchedules"), $"{ok.StatusCode}");

        var overlap = await client.PostFormAsync("/DoctorSchedules/Create", new()
        {
            ["AvailableDay"] = "Sunday", ["StartTime"] = "10:30", ["EndTime"] = "12:00", ["SlotDurationMinutes"] = "30", ["Status"] = "1"
        }, "/DoctorSchedules/Create");
        Assert.Equal(HttpStatusCode.OK, overlap.StatusCode);
        Assert.Contains("overlaps", await overlap.Content.ReadAsStringAsync());

        var count = await _factory.WithDbAsync(db => db.DoctorSchedules.CountAsync(s => s.Doctor!.Email == F.DoctorSantos && s.AvailableDay == DayOfWeek.Sunday));
        Assert.Equal(1, count);
    }

    [Fact(DisplayName = "TC-SCH-06 Deactivating a schedule removes its slots")]
    public async Task Schedule_Deactivate()
    {
        var client = await As(F.Admin);
        var schedule = await _factory.WithDbAsync(db => db.DoctorSchedules.AsNoTracking().FirstAsync(s => s.Doctor!.Email == F.DoctorLim && s.AvailableDay == DayOfWeek.Wednesday));
        var toggle = await client.PostFormAsync($"/DoctorSchedules/ToggleStatus/{schedule.ScheduleId}", new());
        Assert.True(toggle.IsRedirectTo("/DoctorSchedules"));

        var nextWednesday = DateTime.Today.AddDays(((int)DayOfWeek.Wednesday - (int)DateTime.Today.DayOfWeek + 7) % 7 + 7);
        var json = await client.GetStringAsync($"/Appointments/AvailableSlots?doctorId={schedule.DoctorId}&date={nextWednesday:yyyy-MM-dd}");
        Assert.Contains("\"slots\":[]", json); // Wednesday only had this one block
    }
}
