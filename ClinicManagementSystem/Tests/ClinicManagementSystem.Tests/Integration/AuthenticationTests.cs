using System.Net;
using ClinicManagementSystem.Tests.Infrastructure;
using F = ClinicManagementSystem.Tests.Infrastructure.ClinicWebApplicationFactory;

namespace ClinicManagementSystem.Tests.Integration;

public class AuthenticationTests : IClassFixture<ClinicWebApplicationFactory>
{
    private readonly ClinicWebApplicationFactory _factory;
    public AuthenticationTests(ClinicWebApplicationFactory factory) => _factory = factory;

    [Fact(DisplayName = "TC-AUTH-01 Valid login redirects to the dashboard and sets the auth cookie")]
    public async Task ValidLogin_RedirectsToDashboard()
    {
        var client = _factory.CreateBrowserClient();
        var response = await client.LoginAsync(F.Admin);

        Assert.True(response.IsRedirectToDashboard(), $"Got {response.StatusCode} {response.Headers.Location}");
        var dashboard = await client.GetAsync("/Dashboard");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        Assert.Contains("Clinic Overview", await dashboard.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "TC-AUTH-02 Invalid password shows an error and does not sign in")]
    public async Task InvalidLogin_ShowsError()
    {
        var client = _factory.CreateBrowserClient();
        var response = await client.LoginAsync(F.Receptionist, "Wrong@Password1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // form re-displayed
        Assert.Contains("Invalid email or password", await response.Content.ReadAsStringAsync());
        Assert.True((await client.GetAsync("/Dashboard")).IsRedirectTo("/Account/Login"));
    }

    [Fact(DisplayName = "TC-AUTH-03 Unknown e-mail gets the same generic error")]
    public async Task UnknownEmail_ShowsGenericError()
    {
        var response = await _factory.CreateBrowserClient().LoginAsync("nobody@clinic.local");
        Assert.Contains("Invalid email or password", await response.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "TC-AUTH-04 Logout ends the session")]
    public async Task Logout_EndsSession()
    {
        var client = _factory.CreateBrowserClient();
        await client.LoginAsync(F.Receptionist);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Dashboard")).StatusCode);

        var logout = await client.PostFormAsync("/Account/Logout", new());
        Assert.True(logout.IsRedirectTo("/Account/Login"));
        Assert.True((await client.GetAsync("/Dashboard")).IsRedirectTo("/Account/Login"));
    }

    [Fact(DisplayName = "TC-AUTH-05 Protected pages redirect anonymous users to login")]
    public async Task Anonymous_IsRedirectedToLogin()
    {
        var client = _factory.CreateBrowserClient();
        foreach (var url in new[] { "/Dashboard", "/Patients", "/Appointments", "/Consultations", "/Users" })
            Assert.True((await client.GetAsync(url)).IsRedirectTo("/Account/Login"), url);
    }

    [Fact(DisplayName = "TC-AUTH-06 Role-based dashboards (doctor and patient)")]
    public async Task RoleBasedDashboards()
    {
        var doctor = _factory.CreateBrowserClient();
        await doctor.LoginAsync(F.DoctorSantos);
        Assert.Contains("Today's Appointments", await doctor.GetStringAsync("/Dashboard"));

        var patient = _factory.CreateBrowserClient();
        await patient.LoginAsync(F.PatientMiguel);
        Assert.Contains("Next Appointment", await patient.GetStringAsync("/Dashboard"));
    }

    [Fact(DisplayName = "TC-AUTH-07 Patient self-registration creates an account and patient record")]
    public async Task Register_CreatesPatient()
    {
        var client = _factory.CreateBrowserClient();
        var token = await client.GetAntiForgeryTokenAsync("/Account/Register");
        var response = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["FirstName"] = "Lara", ["LastName"] = "Quinto", ["Email"] = "lara.quinto@mail.example",
            ["DateOfBirth"] = "1995-04-12", ["Gender"] = "2", ["ContactNumber"] = "+63 917 000 1111",
            ["Password"] = "Secure@123", ["ConfirmPassword"] = "Secure@123", ["__RequestVerificationToken"] = token
        }));

        Assert.True(response.IsRedirectToDashboard());
        var exists = await _factory.WithDbAsync(db => Task.FromResult(db.Patients.Any(p => p.Email == "lara.quinto@mail.example" && p.UserId != null)));
        Assert.True(exists);
    }

    [Fact(DisplayName = "TC-AUTH-08 POST without anti-forgery token is rejected")]
    public async Task PostWithoutToken_IsRejected()
    {
        var client = _factory.CreateBrowserClient();
        await client.LoginAsync(F.Receptionist);
        var response = await client.PostAsync("/Patients/ToggleStatus/1", new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<HttpResponseMessage> RegisterAsync(string email, string lastName, string dob)
    {
        var client = _factory.CreateBrowserClient();
        var token = await client.GetAntiForgeryTokenAsync("/Account/Register");
        return await client.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["FirstName"] = "Walk", ["LastName"] = lastName, ["Email"] = email,
            ["DateOfBirth"] = dob, ["Gender"] = "1", ["ContactNumber"] = "+63 917 000 2222",
            ["Password"] = "Secure@123", ["ConfirmPassword"] = "Secure@123", ["__RequestVerificationToken"] = token
        }));
    }

    private Task<int> AddWalkInPatientAsync(string email, string lastName, DateTime dob) =>
        _factory.WithDbAsync(async db =>
        {
            var p = new ClinicManagementSystem.Models.Patient
            {
                FirstName = "Walk", LastName = lastName, Email = email, DateOfBirth = dob,
                Gender = ClinicManagementSystem.Models.Gender.Male, ContactNumber = "+63 917 000 3333", RegistrationDate = DateTime.Now
            };
            db.Patients.Add(p);
            await db.SaveChangesAsync();
            return p.PatientId;
        });

    [Fact(DisplayName = "TC-AUTH-09 Self-registration links the front desk's existing record (email + last name + birth date)")]
    public async Task Register_LinksExistingWalkInRecord()
    {
        var id = await AddWalkInPatientAsync("walk.in@mail.example", "Santiago", new DateTime(1988, 3, 9));

        var response = await RegisterAsync("walk.in@mail.example", "santiago", "1988-03-09");

        Assert.True(response.IsRedirectToDashboard(), $"{response.StatusCode}");
        var records = await _factory.WithDbAsync(db => Task.FromResult(db.Patients.Where(p => p.Email == "walk.in@mail.example")
            .Select(p => new { p.PatientId, p.UserId }).ToList()));
        var only = Assert.Single(records); // no duplicate patient record
        Assert.Equal(id, only.PatientId);
        Assert.NotNull(only.UserId);
    }

    [Fact(DisplayName = "TC-AUTH-10 Email alone never claims an existing patient record")]
    public async Task Register_EmailMatchButDetailsDiffer_IsRefused()
    {
        await AddWalkInPatientAsync("someone.else@mail.example", "Bautista", new DateTime(1970, 1, 1));

        var response = await RegisterAsync("someone.else@mail.example", "Bautista", "1999-12-31");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // form re-shown
        Assert.Contains("contact the clinic", await response.Content.ReadAsStringAsync());
        var linked = await _factory.WithDbAsync(db => Task.FromResult(db.Patients.Any(p => p.Email == "someone.else@mail.example" && p.UserId != null)));
        Assert.False(linked);
    }
}
