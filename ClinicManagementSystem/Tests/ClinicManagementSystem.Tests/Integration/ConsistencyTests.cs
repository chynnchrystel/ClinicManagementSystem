using System.Net;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using F = ClinicManagementSystem.Tests.Infrastructure.ClinicWebApplicationFactory;

namespace ClinicManagementSystem.Tests.Integration;

/// <summary>Multi-step edits are all-or-nothing, and logins always end up with the profile they need.</summary>
public class ConsistencyTests : IClassFixture<ClinicWebApplicationFactory>
{
    private readonly ClinicWebApplicationFactory _factory;
    public ConsistencyTests(ClinicWebApplicationFactory factory) => _factory = factory;

    private async Task<HttpClient> AdminAsync()
    {
        var client = _factory.CreateBrowserClient();
        await client.LoginAsync(F.Admin);
        return client;
    }

    private async Task<string> CreateUserAsync(HttpClient admin, string email, string role)
    {
        var create = await admin.PostFormAsync("/Users/Create", new()
        {
            ["FirstName"] = "Test", ["LastName"] = "User", ["Email"] = email, ["Role"] = role,
            ["Password"] = F.Password, ["ConfirmPassword"] = F.Password
        }, "/Users/Create");
        Assert.True(create.IsRedirectTo("/Users"), $"{create.StatusCode}");
        return await _factory.WithDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());
    }

    [Fact(DisplayName = "TC-USR-00 Admin registers a receptionist; a tampered role is ignored")]
    public async Task RegisterReceptionist_AlwaysCreatesReceptionist()
    {
        var admin = await AdminAsync();
        var page = await admin.GetAsync("/Users/RegisterReceptionist");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);

        const string email = "new.frontdesk@clinic.local";
        var create = await admin.PostFormAsync("/Users/RegisterReceptionist", new()
        {
            ["FirstName"] = "Front", ["LastName"] = "Desk", ["Email"] = email, ["Role"] = Roles.Administrator,
            ["Password"] = F.Password, ["ConfirmPassword"] = F.Password
        }, "/Users/RegisterReceptionist");
        Assert.True(create.IsRedirectTo("/Users"), $"{create.StatusCode}");

        var roles = await _factory.WithDbAsync(db => (from u in db.Users
                                                      join ur in db.UserRoles on u.Id equals ur.UserId
                                                      join r in db.Roles on ur.RoleId equals r.Id
                                                      where u.Email == email
                                                      select r.Name).ToListAsync());
        Assert.Equal(new[] { Roles.Receptionist }, roles);

        var receptionist = _factory.CreateBrowserClient();
        await receptionist.LoginAsync(F.Receptionist);
        var forbidden = await receptionist.GetAsync("/Users/RegisterReceptionist");
        Assert.NotEqual(HttpStatusCode.OK, forbidden.StatusCode);
    }

    [Fact(DisplayName = "TC-USR-01 A rejected new password saves none of the other user edits")]
    public async Task UserEdit_BadPassword_SavesNothing()
    {
        var admin = await AdminAsync();
        var id = await CreateUserAsync(admin, "atomic.edit@clinic.local", Roles.Receptionist);

        var edit = await admin.PostFormAsync($"/Users/Edit/{id}", new()
        {
            ["Id"] = id, ["FirstName"] = "Renamed", ["LastName"] = "User", ["Role"] = Roles.Doctor,
            ["IsActive"] = "false", ["NewPassword"] = "weakpassword" // no digit / uppercase / symbol
        }, $"/Users/Edit/{id}");

        Assert.Equal(HttpStatusCode.OK, edit.StatusCode); // form shown again with the error
        var (name, active, roles) = await _factory.WithDbAsync(async db =>
        {
            var u = await db.Users.AsNoTracking().SingleAsync(x => x.Id == id);
            var r = await (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id
                           where ur.UserId == id select role.Name).ToListAsync();
            return (u.FirstName, u.IsActive, r);
        });
        Assert.Equal("Test", name);
        Assert.True(active);
        Assert.Equal(new[] { Roles.Receptionist }, roles);
    }

    [Fact(DisplayName = "TC-USR-02 Changing a user's role to Patient creates their patient record")]
    public async Task UserEdit_RoleToPatient_CreatesProfile()
    {
        var admin = await AdminAsync();
        var id = await CreateUserAsync(admin, "role.change@clinic.local", Roles.Receptionist);

        var edit = await admin.PostFormAsync($"/Users/Edit/{id}", new()
        {
            ["Id"] = id, ["FirstName"] = "Test", ["LastName"] = "User", ["Role"] = Roles.Patient, ["IsActive"] = "true"
        }, $"/Users/Edit/{id}");
        Assert.True(edit.IsRedirectTo("/Users"), $"{edit.StatusCode}");

        Assert.True(await _factory.WithDbAsync(db => db.Patients.AnyAsync(p => p.UserId == id)));

        // The new patient can open the booking page right away.
        var patient = _factory.CreateBrowserClient();
        await patient.LoginAsync("role.change@clinic.local");
        Assert.Equal(HttpStatusCode.OK, (await patient.GetAsync("/Appointments/Create")).StatusCode);
    }

    [Fact(DisplayName = "TC-USR-03 A doctor login with no doctor profile gets a helpful page, not a 403")]
    public async Task DoctorWithoutProfile_SeesNoProfilePage()
    {
        var admin = await AdminAsync();
        await CreateUserAsync(admin, "no.profile.doctor@clinic.local", Roles.Doctor);

        var doctor = _factory.CreateBrowserClient();
        await doctor.LoginAsync("no.profile.doctor@clinic.local");
        foreach (var url in new[] { "/Consultations", "/DoctorSchedules" })
        {
            var response = await doctor.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("not linked to a profile", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact(DisplayName = "TC-SCH-04 Putting a doctor on leave warns about their upcoming appointments")]
    public async Task DoctorOnLeave_WarnsAboutAppointments()
    {
        var admin = await AdminAsync();
        // Dr. Santos has upcoming appointments in the demo data.
        var d = await _factory.WithDbAsync(db => db.Doctors.AsNoTracking().SingleAsync(x => x.Email == F.DoctorSantos));
        var upcoming = await _factory.WithDbAsync(db => db.Appointments.CountAsync(a => a.DoctorId == d.DoctorId
            && a.AppointmentDate > DateTime.Today
            && (a.Status == AppointmentStatus.Pending || a.Status == AppointmentStatus.Approved || a.Status == AppointmentStatus.Rescheduled)));
        Assert.True(upcoming > 0);

        var edit = await admin.PostFormAsync($"/Doctors/Edit/{d.DoctorId}", new()
        {
            ["DoctorId"] = d.DoctorId.ToString(), ["FirstName"] = d.FirstName, ["LastName"] = d.LastName, ["Email"] = d.Email,
            ["ContactNumber"] = d.ContactNumber, ["SpecializationId"] = d.SpecializationId.ToString(),
            ["LicenseNumber"] = d.LicenseNumber, ["AvailabilityStatus"] = ((int)AvailabilityStatus.OnLeave).ToString()
        }, $"/Doctors/Edit/{d.DoctorId}");
        Assert.True(edit.IsRedirectTo($"/Doctors/Details/{d.DoctorId}"), $"{edit.StatusCode}");

        var page = await admin.GetStringAsync($"/Doctors/Details/{d.DoctorId}");
        Assert.Contains("upcoming appointment(s) that no longer fit", page);
    }
}
