using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Base;
using ClinicManagementSystem.Tests.TestData;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Microsoft.Playwright.Assertions;

namespace ClinicManagementSystem.Tests.Tests.Regression;

/// <summary>
/// Regression checks for the code-audit fixes (F-01 … F-10). They are NOT part of Test Plan TP-001,
/// so they are marked Explicit: a normal "dotnet test" still runs the 34 plan test cases only.
/// Run them with:  dotnet test --filter "TestCategory=Regression"
/// </summary>
[TestFixture, Category("Regression"), Explicit("Audit regression checks – not part of Test Plan TP-001.")]
public class AuditRegressionTests : BaseTest
{
    [Test(Description = "F-01: a deactivated account loses its open session on the next request.")]
    public async Task DeactivatedAccountIsSignedOutOnNextRequest()
    {
        await LoginAsAsync(Accounts.Receptionist);

        // Deactivate exactly the way User Accounts does (IsActive off, locked out, new security stamp).
        using (var scope = App.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByEmailAsync(Accounts.Receptionist.Email))!;
            user.IsActive = false;
            await users.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            await users.UpdateSecurityStampAsync(user);
            await users.UpdateAsync(user);
        }

        await Page.GotoAsync(BaseUrl + "/Patients");
        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Account/Login"));
    }

    [Test(Description = "F-02: pages are sent with anti-framing and other security headers.")]
    public async Task SecurityHeadersAreSent()
    {
        var response = (await Page.GotoAsync(BaseUrl + "/"))!;
        var headers = await response.AllHeadersAsync();
        Assert.Multiple(() =>
        {
            Assert.That(headers["x-frame-options"], Is.EqualTo("DENY"));
            Assert.That(headers["content-security-policy"], Does.Contain("frame-ancestors 'none'"));
            Assert.That(headers["x-content-type-options"], Is.EqualTo("nosniff"));
            Assert.That(headers["referrer-policy"], Is.EqualTo("strict-origin-when-cross-origin"));
        });
    }

    [Test(Description = "F-04: a doctor created with a login account gets the Doctor role.")]
    public async Task DoctorCreatedWithAccountHasDoctorRole()
    {
        await LoginAsAsync(Accounts.Admin);
        await OpenDoctorFormAsync("new.doctor@clinic.local", "PRC-0999001");
        await Page.CheckAsync("#CreateAccount");
        await Page.FillAsync("#InitialPassword", Accounts.Admin.Password);
        await SaveDoctorAsync();
        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Doctors/Details/"));

        using var scope = App.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync("new.doctor@clinic.local");
        Assert.That(user, Is.Not.Null);
        Assert.That(await users.IsInRoleAsync(user!, Roles.Doctor), Is.True);
    }

    [Test(Description = "F-05: a tampered form cannot assign an inactive specialization to a new doctor.")]
    public async Task InactiveSpecializationIsRejectedOnCreate()
    {
        var inactiveId = await App.WithDbAsync(db => db.Specializations
            .Where(s => s.Status == RecordStatus.Inactive).Select(s => s.SpecializationId).FirstAsync());
        await LoginAsAsync(Accounts.Admin);
        await OpenDoctorFormAsync("tamper.doctor@clinic.local", "PRC-0999002");
        // The dropdown does not offer inactive specializations, so add the option the way a tampered request would.
        await Page.EvaluateAsync(@"id => {
            const s = document.querySelector('#SpecializationId');
            s.add(new Option('tampered', String(id)));
            s.value = String(id);
        }", inactiveId);
        await SaveDoctorAsync();

        await Expect(Page.Locator("[data-valmsg-for='SpecializationId']")).ToContainTextAsync("inactive");
        var saved = await App.WithDbAsync(db => db.Doctors.AnyAsync(d => d.Email == "tamper.doctor@clinic.local"));
        Assert.That(saved, Is.False);
    }

    [Test(Description = "F-06: a license that differs only in letter case is reported as a duplicate, not a server error.")]
    public async Task LowerCaseDuplicateLicenseIsRejected()
    {
        await LoginAsAsync(Accounts.Admin);
        await OpenDoctorFormAsync("dup.license@clinic.local", "prc-0102345"); // Dr. Santos has PRC-0102345
        await SaveDoctorAsync();

        await Expect(Page.Locator("[data-valmsg-for='LicenseNumber']")).ToContainTextAsync("already registered");
    }

    [Test(Description = "F-09: patient age is calculated on the clinic clock's date.")]
    public async Task PatientAgeUsesClinicClock()
    {
        // Miguel Torres, born 1994-03-14; the test clinic clock is 2030-01-08 → 35 years old.
        var id = await Db.PatientIdAsync(Accounts.PatientMiguel.Email);
        await LoginAsAsync(Accounts.Receptionist);
        await Page.GotoAsync(BaseUrl + "/Patients/Details/" + id);
        await Expect(Page.GetByText("35 years old")).ToBeVisibleAsync();
    }

    [Test(Description = "F-10: the reply link cannot be given extra mail headers through the sender's address.")]
    public async Task ReplyLinkEncodesSenderAddress()
    {
        await App.WithDbAsync(async db =>
        {
            db.ContactMessages.Add(new ContactMessage
            {
                Name = "Tester",
                Email = "x?bcc=evil@example.com",
                Subject = "Hello",
                Message = "Hi",
                SubmittedAt = App.Clock.GetLocalNow().DateTime
            });
            await db.SaveChangesAsync();
        });
        await LoginAsAsync(Accounts.Receptionist);
        await Page.GotoAsync(BaseUrl + "/Contact/Messages");

        var href = await Page.Locator(".cm-action-reply").First.GetAttributeAsync("href");
        Assert.That(href, Does.StartWith("mailto:x%3Fbcc%3Devil%40example.com?subject="));
        Assert.That(href, Does.Not.Contain("bcc=evil"));
    }

    // ---------------------------------------------------------------- helpers
    private async Task OpenDoctorFormAsync(string email, string license)
    {
        await Page.GotoAsync(BaseUrl + "/Doctors/Create");
        await Page.FillAsync("#FirstName", "Audit");
        await Page.FillAsync("#LastName", "Doctor");
        await Page.FillAsync("#Email", email);
        await Page.FillAsync("#ContactNumber", "09171234567");
        await Page.SelectOptionAsync("#SpecializationId", new SelectOptionValue { Label = "General Medicine" });
        await Page.FillAsync("#LicenseNumber", license);
    }

    private Task SaveDoctorAsync() =>
        Page.GetByRole(AriaRole.Button, new() { Name = "Save doctor" }).ClickAsync();
}
