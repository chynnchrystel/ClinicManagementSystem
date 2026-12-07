using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Base;
using ClinicManagementSystem.Tests.Pages;
using ClinicManagementSystem.Tests.TestData;
using static Microsoft.Playwright.Assertions;

namespace ClinicManagementSystem.Tests.Tests.AppointmentBooking;

/// <summary>F-02 – Appointment booking (FR-APP-01, 02, 03, 12).</summary>
[TestFixture, Category("F-02"), Category("AppointmentBooking")]
public class AppointmentBookingTests : BaseTest
{
    private BookAppointmentPage Booking => new(Page, BaseUrl);
    private AppointmentDetailsPage Details => new(Page, BaseUrl);

    /// <summary>Wednesday 9 January 2030 – Dr. Santos works 9:00–12:00.</summary>
    private static DateTime Wednesday => ClinicDates.Next(DayOfWeek.Wednesday);

    [Test, Description("F-02 · TC-BOOK-01 · Valid: a patient's request is saved as Pending and reaches the front desk.")]
    public async Task TC_BOOK_01_PatientRequestIsSavedAsPending()
    {
        var santos = await Db.DoctorIdAsync(Accounts.DrSantos.Email);
        await LoginAsAsync(Accounts.PatientMiguel);
        await Booking.OpenAsync();

        await Booking.BookAsync(santos, Wednesday, "09:00", "Persistent cough for one week");

        await Expect(Details.StatusBadge).ToHaveTextAsync("Pending");
        await Expect(Details.Toast).ToContainTextAsync("Your appointment request was submitted.");
        var saved = await Db.LatestAppointmentAsync(await Db.PatientIdAsync(Accounts.PatientMiguel.Email));
        Assert.That(saved!.Status, Is.EqualTo(AppointmentStatus.Pending));

        // The receptionist sees the request under the Pending tab.
        var reception = await NewSessionAsync();
        await LoginAsAsync(Accounts.Receptionist, reception);
        var list = new AppointmentsListPage(reception, BaseUrl);
        await list.OpenAsync();
        await list.ShowTabAsync("Pending");
        await Expect(list.RowBadge(saved.AppointmentId)).ToHaveTextAsync("Pending");
    }

    [Test, Description("F-02 · TC-BOOK-02 · Valid: a booking made by the receptionist is Approved immediately.")]
    public async Task TC_BOOK_02_StaffBookingIsApprovedImmediately()
    {
        var cruz = await Db.DoctorIdAsync(Accounts.DrCruz.Email);
        var miguel = await Db.PatientIdAsync(Accounts.PatientMiguel.Email);
        await LoginAsAsync(Accounts.Receptionist);
        await Booking.OpenAsync();

        await Booking.BookAsync(cruz, Wednesday, "10:00", "Child vaccination", patientId: miguel);

        await Expect(Details.StatusBadge).ToHaveTextAsync("Approved");
        await Expect(Details.Toast).ToContainTextAsync("Appointment booked and approved.");
        Assert.That((await Db.LatestAppointmentAsync(miguel))!.Status, Is.EqualTo(AppointmentStatus.Approved));
    }

    [Test, Description("F-02 · TC-BOOK-03 · Invalid: past dates and past times are rejected and nothing is saved.")]
    public async Task TC_BOOK_03_PastDateOrTimeIsRejected()
    {
        var santos = await Db.DoctorIdAsync(Accounts.DrSantos.Email);
        var miguel = await Db.PatientIdAsync(Accounts.PatientMiguel.Email);
        var before = await Db.AppointmentCountAsync(miguel);
        await LoginAsAsync(Accounts.PatientMiguel);
        await Booking.OpenAsync();

        // The page itself offers no slots for yesterday…
        await Booking.SelectDoctorAsync(santos);
        await Booking.SetDateAsync(ClinicDates.Yesterday);
        await Expect(Booking.SlotMessage).ToHaveTextAsync("Please choose today or a future date.");
        await Expect(Booking.SlotButtons).ToHaveCountAsync(0);

        // …and the server refuses it when sent anyway.
        await Booking.ForceSubmitAsync(santos, ClinicDates.Yesterday, "09:00", "Follow-up check-up");
        await Expect(Booking.FieldError("AppointmentDate")).ToHaveTextAsync("Appointment date cannot be in the past.");

        // Today, but at a time that has already passed (clinic clock is 07:00).
        await Booking.ForceSubmitAsync(santos, ClinicDates.Today, "06:30", "Follow-up check-up");
        await Expect(Booking.ValidationSummary).ToContainTextAsync("Appointments cannot be booked in the past.");

        Assert.That(await Db.AppointmentCountAsync(miguel), Is.EqualTo(before), "Nothing may be saved.");
    }

    [Test, Description("F-02 · TC-BOOK-04 · Boundary: exactly 6 months ahead is accepted, 6 months + 1 day is rejected.")]
    public async Task TC_BOOK_04_SixMonthBookingLimit()
    {
        var santos = await Db.DoctorIdAsync(Accounts.DrSantos.Email);
        var lastAllowed = ClinicDates.BookingLimit;            // Monday 8 July 2030
        await LoginAsAsync(Accounts.PatientMiguel);

        await Booking.OpenAsync();
        await Booking.BookAsync(santos, lastAllowed, "09:00", "Annual physical examination");
        await Expect(Details.StatusBadge).ToHaveTextAsync("Pending");

        await Booking.OpenAsync();
        await Booking.ForceSubmitAsync(santos, lastAllowed.AddDays(1), "09:00", "Annual physical examination");
        await Expect(Booking.ValidationSummary).ToContainTextAsync("Appointments can be booked at most 6 months in advance.");
    }

    [Test, Description("F-02 · TC-BOOK-05 · Business rule: two patients cannot book the same doctor, date and slot.")]
    public async Task TC_BOOK_05_SameSlotCannotBeBookedTwice()
    {
        var santos = await Db.DoctorIdAsync(Accounts.DrSantos.Email);

        // Ana opens the form and picks 9:00 first…
        var anaPage = await NewSessionAsync();
        await LoginAsAsync(Accounts.PatientAna, anaPage);
        var anaBooking = new BookAppointmentPage(anaPage, BaseUrl);
        await anaBooking.OpenAsync();
        await anaBooking.SelectDoctorAsync(santos);
        await anaBooking.SetDateAsync(Wednesday);
        await anaBooking.SelectSlotAsync("09:00");
        await anaBooking.FillReasonAsync("Allergy consultation");

        // …but Miguel sends his request for the same slot before her.
        await LoginAsAsync(Accounts.PatientMiguel);
        await Booking.OpenAsync();
        await Booking.BookAsync(santos, Wednesday, "09:00", "Headache and dizziness");
        await Expect(Details.StatusBadge).ToHaveTextAsync("Pending");

        await anaBooking.SubmitAsync();
        await Expect(anaBooking.ValidationSummary).ToContainTextAsync("The selected time slot is already booked. Please choose another slot.");

        // The slot list now shows 9:00 as taken.
        await anaBooking.SelectDoctorAsync(santos);
        await anaBooking.SetDateAsync(Wednesday);
        await Expect(anaBooking.Slot("09:00")).ToBeDisabledAsync();
    }

    [Test, Description("F-02 · TC-BOOK-06 · Business rule: times outside the doctor's schedule (Sunday, 9 PM) are rejected.")]
    public async Task TC_BOOK_06_TimeOutsideScheduleIsRejected()
    {
        var santos = await Db.DoctorIdAsync(Accounts.DrSantos.Email);
        var sunday = ClinicDates.Next(DayOfWeek.Sunday);
        await LoginAsAsync(Accounts.PatientMiguel);
        await Booking.OpenAsync();

        await Booking.SelectDoctorAsync(santos);
        await Booking.SetDateAsync(sunday);
        await Expect(Booking.SlotMessage).ToHaveTextAsync("The doctor has no schedule on Sundays. Please pick another date.");
        await Expect(Booking.SlotButtons).ToHaveCountAsync(0);

        await Booking.ForceSubmitAsync(santos, sunday, "09:00", "Knee pain after running");
        await Expect(Booking.ValidationSummary).ToContainTextAsync("The selected time is outside the doctor's available schedule.");

        await Booking.ForceSubmitAsync(santos, Wednesday, "21:00", "Knee pain after running");
        await Expect(Booking.ValidationSummary).ToContainTextAsync("The selected time is outside the doctor's available schedule.");
    }

    [Test, Description("F-02 · TC-BOOK-07 · Business rule: staff cannot book a doctor whose specialization was deactivated.")]
    public async Task TC_BOOK_07_DoctorInInactiveSpecializationCannotBeBooked()
    {
        var santos = await Db.DoctorIdAsync(Accounts.DrSantos.Email);
        var miguel = await Db.PatientIdAsync(Accounts.PatientMiguel.Email);
        var before = await Db.AppointmentCountAsync(miguel);

        // The receptionist fills in a booking with Dr. Santos (General Medicine)…
        await LoginAsAsync(Accounts.Receptionist);
        await Booking.OpenAsync();
        await Booking.SelectPatientAsync(miguel);
        await Booking.SelectDoctorAsync(santos);
        await Booking.SetDateAsync(Wednesday);
        await Booking.SelectSlotAsync("09:00");
        await Booking.FillReasonAsync("Annual physical examination");

        // …meanwhile the administrator turns General Medicine off.
        var adminPage = await NewSessionAsync();
        await LoginAsAsync(Accounts.Admin, adminPage);
        var specEdit = new SpecializationEditPage(adminPage, BaseUrl);
        await specEdit.OpenAsync(await Db.SpecializationIdOfDoctorAsync(Accounts.DrSantos.Email));
        await specEdit.SetStatusAsync("Inactive");

        await Booking.SubmitAsync();
        await Expect(Booking.ValidationSummary).ToContainTextAsync("General Medicine is not currently offered");
        Assert.That(await Db.AppointmentCountAsync(miguel), Is.EqualTo(before), "Nothing may be saved.");
    }

    [Test, Description("F-02 · TC-BOOK-08 · Accuracy: the saved appointment shows exactly what was entered, with a 'Requested' history entry.")]
    public async Task TC_BOOK_08_SavedAppointmentMatchesWhatWasEntered()
    {
        var santos = await Db.DoctorIdAsync(Accounts.DrSantos.Email);
        await LoginAsAsync(Accounts.PatientMiguel);
        await Booking.OpenAsync();

        await Booking.BookAsync(santos, Wednesday, "10:30", "Blood pressure monitoring");

        await Expect(Details.DetailsCard).ToContainTextAsync("Wednesday, January 9, 2030");
        await Expect(Details.DetailsCard).ToContainTextAsync("10:30 AM");
        await Expect(Details.DetailsCard).ToContainTextAsync("Elena Santos");
        await Expect(Details.DetailsCard).ToContainTextAsync("Miguel Torres");
        await Expect(Page.GetByText("Blood pressure monitoring")).ToBeVisibleAsync();
        await Expect(Details.HistoryEntries).ToHaveCountAsync(1);
        await Expect(Details.HistoryEntries.First).ToContainTextAsync("Requested");
        await Expect(Details.HistoryEntries.First).ToContainTextAsync(Accounts.PatientMiguel.Email);

        var saved = await Db.LatestAppointmentAsync(await Db.PatientIdAsync(Accounts.PatientMiguel.Email));
        Assert.Multiple(() =>
        {
            Assert.That(saved!.DoctorId, Is.EqualTo(santos));
            Assert.That(saved.AppointmentDate, Is.EqualTo(Wednesday));
            Assert.That(saved.AppointmentTime, Is.EqualTo(new TimeSpan(10, 30, 0)));
            Assert.That(saved.ReasonForVisit, Is.EqualTo("Blood pressure monitoring"));
        });
    }
}
