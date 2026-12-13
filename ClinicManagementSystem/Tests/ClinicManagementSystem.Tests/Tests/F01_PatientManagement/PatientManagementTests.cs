using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Base;
using ClinicManagementSystem.Tests.Pages;
using ClinicManagementSystem.Tests.TestData;
using static Microsoft.Playwright.Assertions;

namespace ClinicManagementSystem.Tests.Tests.F01_PatientManagement;

/// <summary>
/// F-01 – Patient Management (Test Plan TP-001, section 7.1; FR-PAT-01 … FR-PAT-08). TC-PAT-01 … TC-PAT-08.
/// Every test starts with the required user already signed in; T = the frozen clinic date (2030-01-08).
/// </summary>
[TestFixture, Category("F-01"), Category("PatientManagement")]
public class PatientManagementTests : BaseTest
{
    private PatientFormPage Form => new(Page, BaseUrl);
    private PatientDetailsPage Details => new(Page, BaseUrl);

    private static DateTime T => ClinicDates.Today;

    /// <summary>A valid patient; each test changes only the field it is about.</summary>
    private static PatientData ValidPatient(string firstName = "Joy", string lastName = "Santiago", string? email = null) =>
        new(firstName, lastName, new DateTime(2000, 5, 10), "Female", "09171234567", email);

    [Test, Description("F-01 · TC-PAT-01 · FR-PAT-01 · Positive / Data Verification: a patient registered with valid information is saved as Active and shown exactly as entered.")]
    public async Task TC_PAT_01_RegisterPatientWithValidInformation()
    {
        await LoginAsAsync(Accounts.Receptionist);
        var data = ValidPatient(email: "joy.santiago@mail.example") with { Address = "12 Mabini St., Cebu City" };

        await Form.RegisterAsync(data);

        await Expect(Form.Toast).ToContainTextAsync("Patient Joy Santiago registered successfully.");
        await Expect(Details.FullName).ToHaveTextAsync("Joy Santiago");
        await Expect(Details.StatusBadge).ToHaveTextAsync("Active");
        await Expect(Details.Summary).ToContainTextAsync("Female");
        await Expect(Details.Info("Date of Birth")).ToHaveTextAsync("May 10, 2000");
        await Expect(Details.Info("Contact Number")).ToHaveTextAsync("09171234567");
        await Expect(Details.Info("Email")).ToHaveTextAsync("joy.santiago@mail.example");
        await Expect(Details.Info("Address")).ToHaveTextAsync("12 Mabini St., Cebu City");

        var saved = await Db.PatientByEmailAsync("joy.santiago@mail.example");
        Assert.That(saved, Is.Not.Null, "The patient must be stored in the database.");
        Assert.Multiple(() =>
        {
            Assert.That(saved!.FirstName, Is.EqualTo("Joy"));
            Assert.That(saved.LastName, Is.EqualTo("Santiago"));
            Assert.That(saved.DateOfBirth, Is.EqualTo(new DateTime(2000, 5, 10)));
            Assert.That(saved.Gender, Is.EqualTo(Gender.Female));
            Assert.That(saved.ContactNumber, Is.EqualTo("09171234567"));
            Assert.That(saved.Email, Is.EqualTo("joy.santiago@mail.example"));
            Assert.That(saved.Address, Is.EqualTo("12 Mabini St., Cebu City"));
            Assert.That(saved.AccountStatus, Is.EqualTo(RecordStatus.Active));
        });
    }

    [Test, Description("F-01 · TC-PAT-02 · FR-PAT-02 · Negative / BVA (length 0): registration without a last name is rejected and nothing is saved.")]
    public async Task TC_PAT_02_RegisterPatientWithoutLastNameIsRejected()
    {
        await LoginAsAsync(Accounts.Receptionist);
        var before = await Db.PatientCountAsync();

        await Form.OpenAsync();
        await Form.FillAsync(ValidPatient(lastName: ""));
        await Form.ForceSaveAsync();

        await Expect(Form.FieldError("LastName")).ToHaveTextAsync("The Last Name field is required.");
        Assert.That(await Db.PatientCountAsync(), Is.EqualTo(before), "No patient record may be created.");
    }

    [Test, Description("F-01 · TC-PAT-03 · FR-PAT-03 · BVA: date of birth T and T − 120 years are saved; T + 1 day and T − 120 years − 1 day are rejected.")]
    public async Task TC_PAT_03_DateOfBirthBoundaries()
    {
        await LoginAsAsync(Accounts.Receptionist);

        // Positive: on both limits.
        foreach (var (lastName, dob) in new[] { ("Upper", T), ("Lower", T.AddYears(-120)) })
        {
            await Form.OpenAsync();
            await Form.FillAsync(ValidPatient("Boundary", lastName) with { DateOfBirth = dob });
            await Form.ForceSaveAsync();

            await Expect(Details.FullName).ToHaveTextAsync($"Boundary {lastName}");
            Assert.That((await Db.PatientByNameAsync("Boundary", lastName))?.DateOfBirth, Is.EqualTo(dob),
                $"Date of birth {dob:yyyy-MM-dd} must be saved.");
        }

        // Negative: one day outside each limit.
        var before = await Db.PatientCountAsync();
        var outside = new[]
        {
            (dob: T.AddDays(1), message: "Date of birth cannot be in the future."),
            (dob: T.AddYears(-120).AddDays(-1), message: "Please enter a valid date of birth.")
        };
        foreach (var (dob, message) in outside)
        {
            await Form.OpenAsync();
            await Form.FillAsync(ValidPatient("Boundary", "Outside") with { DateOfBirth = dob });
            await Form.ForceSaveAsync();

            await Expect(Form.FieldError("DateOfBirth")).ToHaveTextAsync(message);
        }
        Assert.That(await Db.PatientCountAsync(), Is.EqualTo(before), "Dates outside the range may not be saved.");
    }

    [Test, Description("F-01 · TC-PAT-04 · FR-PAT-04 · BVA: a 60-character first name is saved and fully displayed; 61 characters are rejected.")]
    public async Task TC_PAT_04_FirstNameLengthBoundary()
    {
        await LoginAsAsync(Accounts.Receptionist);
        var sixty = new string('A', 60);
        var sixtyOne = new string('B', 61);

        await Form.OpenAsync();
        await Form.FillAsync(ValidPatient(firstName: sixty));
        await Form.ForceSaveAsync();
        await Expect(Details.FullName).ToHaveTextAsync($"{sixty} Santiago");
        Assert.That((await Db.PatientByNameAsync(sixty, "Santiago"))?.FirstName, Has.Length.EqualTo(60));

        var before = await Db.PatientCountAsync();
        await Form.OpenAsync();
        await Expect(Form.FirstNameInput).ToHaveAttributeAsync("maxlength", "60"); // the UI itself stops at 60
        await Form.FillAsync(ValidPatient(firstName: sixtyOne));                     // 61 characters posted directly
        await Form.ForceSaveAsync();

        await Expect(Form.FieldError("FirstName")).ToHaveTextAsync("The field First Name must be a string with a maximum length of 60.");
        Assert.That(await Db.PatientCountAsync(), Is.EqualTo(before), "A 61-character name may not be saved.");
    }

    [Test, Description("F-01 · TC-PAT-05 · FR-PAT-05 · Negative: an e-mail already used by another patient is rejected.")]
    public async Task TC_PAT_05_DuplicateEmailIsRejected()
    {
        await LoginAsAsync(Accounts.Receptionist);
        var before = await Db.PatientCountAsync();

        await Form.OpenAsync();
        await Form.FillAsync(ValidPatient(email: Accounts.PatientMiguel.Email)); // patient@clinic.local
        await Form.ForceSaveAsync();

        await Expect(Form.FieldError("Email")).ToHaveTextAsync("Another patient already uses this email address.");
        Assert.That(await Db.PatientCountAsync(), Is.EqualTo(before), "No patient record may be created.");
    }

    [Test, Description("F-01 · TC-PAT-06 · FR-PAT-06 · Negative: an inactive patient cannot be selected for booking, and a forced booking is rejected.")]
    public async Task TC_PAT_06_InactivePatientCannotBeBooked()
    {
        await LoginAsAsync(Accounts.Receptionist);
        var clara = await Db.PatientIdByNameAsync("Clara", "Ocampo"); // seeded as Inactive
        var miguel = await Db.PatientIdAsync(Accounts.PatientMiguel.Email);
        var santos = await Db.DoctorIdAsync(Accounts.DrSantos.Email);
        var booking = new BookAppointmentPage(Page, BaseUrl);

        await booking.OpenAsync();
        await Expect(Page.Locator($"#PatientId option[value='{miguel}']")).ToBeAttachedAsync();
        await Expect(Page.Locator($"#PatientId option[value='{clara}']")).ToHaveCountAsync(0);

        // Forced booking: post Clara's ID directly, with an otherwise valid slot (Wednesday 9:00, Dr. Santos).
        await booking.PostFormAsync("/Appointments/Create", new Dictionary<string, string>
        {
            ["PatientId"] = clara.ToString(),
            ["DoctorId"] = santos.ToString(),
            ["AppointmentDate"] = ClinicDates.NextWeekday().Iso(),
            ["AppointmentTime"] = "09:00",
            ["ReasonForVisit"] = "General check-up"
        });

        await Expect(booking.ValidationSummary).ToContainTextAsync("This patient record is inactive.");
        Assert.That(await Db.AppointmentCountAsync(clara), Is.EqualTo(0), "No appointment may be created.");
    }

    [Test, Description("F-01 · TC-PAT-07 · FR-PAT-07 · Positive / Negative: 'Torr' lists only Miguel Torres; 'zzzz' lists nothing.")]
    public async Task TC_PAT_07_SearchPatients()
    {
        await LoginAsAsync(Accounts.Receptionist);
        var list = new PatientsListPage(Page, BaseUrl);
        await list.OpenAsync();

        await list.SearchAsync("Torr");
        await Expect(list.PatientNames).ToHaveTextAsync(new[] { "Miguel Torres" });

        await list.SearchAsync("zzzz");
        await Expect(list.PatientNames).ToHaveCountAsync(0);
        await Expect(list.EmptyMessage).ToHaveTextAsync("No patients match your search.");
    }

    [Test, Description("F-01 · TC-PAT-08 · FR-PAT-08 · Positive / Data Verification: a patient updates their contact number; name, date of birth and gender cannot be edited.")]
    public async Task TC_PAT_08_PatientUpdatesOwnContactNumber()
    {
        await LoginAsAsync(Accounts.PatientMiguel);
        var before = (await Db.PatientByEmailAsync(Accounts.PatientMiguel.Email))!;
        var profile = new MyProfilePage(Page, BaseUrl);

        await profile.OpenAsync();
        await Expect(profile.LockedFieldInputs).ToHaveCountAsync(0);
        await Expect(profile.CardName).ToHaveTextAsync("Miguel Torres");
        await Expect(profile.ReadOnlyValue("Date of birth")).ToHaveTextAsync("Mar 14, 1994");
        await Expect(profile.ReadOnlyValue("Gender")).ToHaveTextAsync("Male");

        await profile.UpdateContactNumberAsync("09998887777");

        await Expect(profile.Toast).ToContainTextAsync("Your profile has been updated.");
        await Expect(profile.ContactNumber).ToHaveValueAsync("09998887777");
        var after = (await Db.PatientByEmailAsync(Accounts.PatientMiguel.Email))!;
        Assert.Multiple(() =>
        {
            Assert.That(after.ContactNumber, Is.EqualTo("09998887777"));
            Assert.That(after.FirstName, Is.EqualTo(before.FirstName));
            Assert.That(after.LastName, Is.EqualTo(before.LastName));
            Assert.That(after.DateOfBirth, Is.EqualTo(before.DateOfBirth));
            Assert.That(after.Gender, Is.EqualTo(before.Gender));
        });
    }
}
