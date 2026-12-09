using ClinicManagementSystem.Tests.Base;
using ClinicManagementSystem.Tests.Pages;
using ClinicManagementSystem.Tests.TestData;
using Microsoft.EntityFrameworkCore;
using static Microsoft.Playwright.Assertions;

namespace ClinicManagementSystem.Tests.Tests.Authentication;

/// <summary>F-01 – User authentication and role-based access (FR-AUTH-01…10, FR-USR-01).</summary>
[TestFixture, Category("F-01"), Category("Authentication")]
public class AuthenticationTests : BaseTest
{
    private LoginPage Login => new(Page, BaseUrl);

    [Test, Description("F-01 · TC-AUTH-01 · Valid: a patient signs in on the Patient tab and lands on the patient dashboard.")]
    public async Task TC_AUTH_01_PatientLogsInWithValidCredentials()
    {
        var dashboard = await LoginAsAsync(Accounts.PatientMiguel);

        await Expect(dashboard.Heading).ToHaveTextAsync("Hello, Miguel");
    }

    [Test, Description("F-01 · TC-AUTH-02 · Invalid: a wrong password is refused with one generic message.")]
    public async Task TC_AUTH_02_WrongPasswordIsRejected()
    {
        await Login.OpenAsync();
        await Login.LoginAsync(Accounts.PatientMiguel.Email, "Wrong123!", LoginRole.Patient);

        await Expect(Login.ValidationSummary).ToHaveTextAsync("Invalid email or password.");
        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Account/Login"));
    }

    [Test, Description("F-01 · TC-AUTH-03 · Business rule: correct credentials on the wrong role tab are refused.")]
    public async Task TC_AUTH_03_WrongRoleTabIsRejected()
    {
        await Login.OpenAsync();
        await Login.LoginAsync(Accounts.PatientMiguel.Email, Accounts.PatientMiguel.Password, LoginRole.Admin);

        await Expect(Login.ValidationSummary).ToHaveTextAsync("Invalid email, password, or selected role.");
        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Account/Login"));
    }

    [Test, Description("F-01 · TC-AUTH-04 · Boundary: the 5th wrong password locks the account; even the right password is then refused.")]
    public async Task TC_AUTH_04_FiveFailedAttemptsLockTheAccount()
    {
        var account = Accounts.Receptionist;
        await Login.OpenAsync();

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            await Login.LoginAsync(account.Email, "Wrong123!", account.Tab);
            await Expect(Login.ValidationSummary).ToHaveTextAsync("Invalid email or password.");
        }

        await Login.LoginAsync(account.Email, "Wrong123!", account.Tab); // 5th failure
        await Expect(Login.ValidationSummary).ToHaveTextAsync("Too many failed attempts. Your account is locked for 10 minutes.");

        await Login.LoginAsync(account.Email, account.Password, account.Tab); // correct password, still locked
        await Expect(Login.ValidationSummary).ToHaveTextAsync("Too many failed attempts. Your account is locked for 10 minutes.");
        await Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Account/Login"));
    }

    [Test, Description("F-01 · TC-AUTH-05 · Invalid/boundary: 7 characters and 'no symbol' passwords are refused; 8 characters meeting every rule is accepted.")]
    public async Task TC_AUTH_05_PasswordRulesAreEnforcedOnRegistration()
    {
        var register = new RegisterPage(Page, BaseUrl);
        var data = new RegistrationData("Juan", "Dela Cruz", "juan.delacruz@mail.example", new DateTime(2000, 1, 15), "Male", "09171234567", "Abc123!");

        await register.OpenAsync();
        await register.RegisterAsync(data);                                       // 7 characters
        await Expect(register.Errors).ToContainTextAsync(new[] { "minimum length of 8" });

        await register.RegisterAsync(data with { Password = "Abcd1234" });         // 8 characters, no symbol
        await Expect(register.Errors).ToContainTextAsync(new[] { "non alphanumeric" });
        Assert.That(await App.WithDbAsync(db => db.Users.AnyAsync(u => u.Email == data.Email)), Is.False,
            "No account may be created with an invalid password.");

        await register.RegisterAsync(data with { Password = "Abcd123!" });         // 8 characters, all rules met
        await Expect(register.Heading).ToHaveTextAsync("Hello, Juan");
    }

    [Test, Description("F-01 · TC-AUTH-06 · Accuracy: registration creates one login AND one linked patient record with the same details.")]
    public async Task TC_AUTH_06_RegistrationCreatesLinkedPatientRecord()
    {
        var register = new RegisterPage(Page, BaseUrl);
        var data = new RegistrationData("Juan", "Dela Cruz", "juan.delacruz@mail.example", new DateTime(2000, 1, 15), "Male", "09171234567", "Abcd123!");

        await register.OpenAsync();
        await register.RegisterAsync(data);

        await Expect(register.Toast).ToContainTextAsync("Welcome, Juan! Your patient account is ready.");
        var (user, patients) = await App.WithDbAsync(async db =>
        {
            var u = await db.Users.SingleAsync(x => x.Email == data.Email);
            var p = await db.Patients.Where(x => x.UserId == u.Id).ToListAsync();
            return (u, p);
        });
        Assert.That(patients, Has.Count.EqualTo(1), "Exactly one patient record is linked to the new login.");
        Assert.Multiple(() =>
        {
            Assert.That(user.FirstName, Is.EqualTo("Juan"));
            Assert.That(patients[0].FirstName, Is.EqualTo("Juan"));
            Assert.That(patients[0].LastName, Is.EqualTo("Dela Cruz"));
            Assert.That(patients[0].Email, Is.EqualTo(data.Email));
            Assert.That(patients[0].DateOfBirth, Is.EqualTo(data.DateOfBirth));
        });

        // The front desk sees the same details.
        var reception = await NewSessionAsync();
        await LoginAsAsync(Accounts.Receptionist, reception);
        await reception.GotoAsync($"{BaseUrl}/Patients/Details/{patients[0].PatientId}");
        await Expect(reception.Locator("main")).ToContainTextAsync("Juan Dela Cruz");
        await Expect(reception.Locator("main")).ToContainTextAsync(data.Email);
    }

    [Test, Description("F-01 · TC-AUTH-07 · Prohibited: a patient opening the admin-only User Accounts page gets Access Denied.")]
    public async Task TC_AUTH_07_PatientCannotOpenAdminPages()
    {
        var dashboard = await LoginAsAsync(Accounts.PatientMiguel);

        await dashboard.GotoAsync("/Users");

        await Expect(dashboard.AccessDeniedHeading).ToBeVisibleAsync();
    }

    [Test, Description("F-01 · TC-AUTH-08 · Business rule: an account the admin deactivated can no longer sign in.")]
    public async Task TC_AUTH_08_DeactivatedAccountCannotSignIn()
    {
        await LoginAsAsync(Accounts.Admin);
        var editUser = new UserEditPage(Page, BaseUrl);
        await editUser.OpenAsync(await Db.UserIdAsync(Accounts.PatientAna.Email));
        await editUser.SetActiveAsync(false);
        await Expect(editUser.Toast).ToBeVisibleAsync();

        var anaPage = await NewSessionAsync();
        var anaLogin = new LoginPage(anaPage, BaseUrl);
        await anaLogin.OpenAsync();
        await anaLogin.LoginAsync(Accounts.PatientAna.Email, Accounts.PatientAna.Password, LoginRole.Patient);

        await Expect(anaLogin.ValidationSummary).ToHaveTextAsync("This account has been deactivated. Please contact the clinic.");
    }
}
