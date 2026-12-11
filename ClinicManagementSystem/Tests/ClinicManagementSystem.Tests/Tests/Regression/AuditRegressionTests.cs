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
            await users.SetLockoutEndDateAsync(user, ApplicationUser.LockedIndefinitely);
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

    [Test(Description = "F-07: the database itself refuses a second doctor profile with the same e-mail.")]
    public async Task DuplicateDoctorEmailIsRefusedByDatabase()
    {
        var existing = await App.WithDbAsync(db => db.Doctors.AsNoTracking().FirstAsync(d => d.Email == Accounts.DrSantos.Email));

        var save = () => App.WithDbAsync(async db =>
        {
            // Bypasses the app's own check, as two simultaneous saves would.
            db.Doctors.Add(new Doctor
            {
                FirstName = "Copy",
                LastName = "Doctor",
                Email = existing.Email,
                ContactNumber = "09170000000",
                SpecializationId = existing.SpecializationId,
                LicenseNumber = "PRC-0999003"
            });
            await db.SaveChangesAsync();
        });

        Assert.That(async () => await save(), Throws.InstanceOf<DbUpdateException>());
    }

    [Test(Description = "F-08: User Accounts cannot reactivate the login of an inactive patient record.")]
    public async Task LoginOfInactivePatientCannotBeReactivated()
    {
        string userId;
        using (var scope = App.Services.CreateScope())
        {
            // Deactivate the patient the way the Patients page does: record Inactive + login blocked.
            var db = scope.ServiceProvider.GetRequiredService<ClinicManagementSystem.Data.ApplicationDbContext>();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var patient = await db.Patients.FirstAsync(p => p.Email == Accounts.PatientAna.Email);
            patient.AccountStatus = RecordStatus.Inactive;
            await db.SaveChangesAsync();
            var user = (await users.FindByIdAsync(patient.UserId!))!;
            user.IsActive = false;
            await users.SetLockoutEndDateAsync(user, ApplicationUser.LockedIndefinitely);
            await users.UpdateAsync(user);
            userId = user.Id;
        }

        await LoginAsAsync(Accounts.Admin);
        await Page.GotoAsync(BaseUrl + "/Users/Edit/" + userId);
        await Page.CheckAsync("#IsActive");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Save changes" }).ClickAsync();

        await Expect(Page.Locator(".validation-summary-errors")).ToContainTextAsync("patient record is inactive");
        using var check = App.Services.CreateScope();
        var stillInactive = await check.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(userId);
        Assert.That(stillInactive!.IsActive, Is.False);
    }

    [Test(Description = "Deactivating a user stores a lockout date that MySQL's datetime column can hold.")]
    public async Task DeactivationLockoutFitsMySqlDatetime()
    {
        string userId;
        using (var scope = App.Services.CreateScope())
            userId = (await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
                .FindByEmailAsync(Accounts.Receptionist.Email))!.Id;

        await LoginAsAsync(Accounts.Admin);
        await Page.GotoAsync(BaseUrl + "/Users/Edit/" + userId);
        await Page.UncheckAsync("#IsActive");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Save changes" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Users$"));

        using var check = App.Services.CreateScope();
        var user = (await check.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(userId))!;
        // SQLite (tests) accepts any value, so check the value itself: MySQL datetime has whole seconds and
        // ends at 9999-12-31 23:59:59 – DateTimeOffset.MaxValue rounded past that and failed the save.
        Assert.Multiple(() =>
        {
            Assert.That(user.IsActive, Is.False);
            Assert.That(user.LockoutEnd, Is.Not.Null);
            Assert.That(user.LockoutEnd!.Value.Ticks % TimeSpan.TicksPerSecond, Is.Zero);
            Assert.That(user.LockoutEnd!.Value.Year, Is.LessThan(9999));
        });
    }

    [Test(Description = "Deactivating a patient also cancels a visit whose time already passed (not only upcoming ones).")]
    public async Task DeactivatingPatientCancelsOverdueVisit()
    {
        var overdueId = await Db.CreateAppointmentAsync(Accounts.PatientAna.Email, Accounts.DrCruz.Email,
            ClinicDates.Yesterday, new TimeSpan(10, 0, 0), AppointmentStatus.Approved);
        var anaId = await Db.PatientIdAsync(Accounts.PatientAna.Email);

        await LoginAsAsync(Accounts.Receptionist);
        var patientPage = new Pages.PatientDetailsPage(Page, BaseUrl);
        await patientPage.OpenAsync(anaId);
        await patientPage.PostFormAsync($"/Patients/ToggleStatus/{anaId}", new Dictionary<string, string>());

        var visit = await Db.AppointmentAsync(overdueId);
        Assert.Multiple(() =>
        {
            Assert.That(visit.Status, Is.EqualTo(AppointmentStatus.Cancelled));
            Assert.That(visit.Remarks, Does.Contain("patient record was deactivated"));
        });
    }

    [Test(Description = "An open visit of an inactive patient offers no reschedule, explains why, and can still be cancelled.")]
    public async Task InactivePatientVisitCannotBeRescheduled()
    {
        // Older data: a visit left open on a patient record that is already Inactive.
        var overdueId = await Db.CreateAppointmentAsync(Accounts.PatientAna.Email, Accounts.DrCruz.Email,
            ClinicDates.Yesterday, new TimeSpan(10, 0, 0), AppointmentStatus.Approved);
        await App.WithDbAsync(async db =>
        {
            var ana = await db.Patients.FirstAsync(p => p.Email == Accounts.PatientAna.Email);
            ana.AccountStatus = RecordStatus.Inactive;
            await db.SaveChangesAsync();
        });

        await LoginAsAsync(Accounts.Receptionist);
        var details = new Pages.AppointmentDetailsPage(Page, BaseUrl);
        await details.OpenAsync(overdueId);
        await Expect(Page.Locator("[data-patient-inactive]")).ToContainTextAsync("Ana Reyes's patient record is inactive");
        await Expect(Page.Locator($"a[href$='/Appointments/Reschedule/{overdueId}']")).ToHaveCountAsync(0);
        await Expect(details.CancelButton).ToBeVisibleAsync();

        // Opening the reschedule page directly is refused with the explanation.
        await Page.GotoAsync(BaseUrl + "/Appointments/Reschedule/" + overdueId);
        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex($"/Appointments/Details/{overdueId}$"));
        await Expect(Page.Locator(".app-toast")).ToContainTextAsync("Reactivate the patient under Patients first, or cancel this visit.");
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
