using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Base;
using ClinicManagementSystem.Tests.Pages;
using ClinicManagementSystem.Tests.TestData;
using static Microsoft.Playwright.Assertions;

namespace ClinicManagementSystem.Tests.Tests.F04_DoctorSchedules;

/// <summary>F-04 – Doctor Schedule Management (Test Plan TP-001, section 7.4; FR-SCH-01 … FR-SCH-06). TC-SCH-01 … TC-SCH-06.</summary>
[TestFixture, Category("F-04"), Category("DoctorSchedules")]
public class DoctorScheduleTests : BaseTest
{
    private ScheduleFormPage Form => new(Page, BaseUrl);
    private DoctorSchedulesPage Schedules => new(Page, BaseUrl);

    /// <summary>Dr. Santos has no Saturday hours in the seed data, so Saturday is free for new blocks.</summary>
    private static DateTime Saturday => ClinicDates.Next(DayOfWeek.Saturday);

    private async Task<int> OpenNewScheduleAsAdminAsync()
    {
        var santos = await Db.DoctorIdAsync(Accounts.DrSantos.Email);
        await LoginAsAsync(Accounts.Admin);
        await Form.OpenCreateAsync(santos);
        return santos;
    }

    [Test, Description("F-04 · TC-SCH-01 · Valid: a new block is saved, shown on the weekly grid and generates the right slots.")]
    public async Task TC_SCH_01_AdminAddsScheduleBlock()
    {
        var santos = await OpenNewScheduleAsAdminAsync();

        await Form.FillAsync(DayOfWeek.Saturday, "08:00", "12:00", 30, santos);
        await Form.SaveAsync();

        await Expect(Schedules.Toast).ToContainTextAsync("Schedule added.");
        await Expect(Schedules.Block(DayOfWeek.Saturday, "8:00 AM – 12:00 PM")).ToContainTextAsync("30-min slots · Active");
        await Schedules.PreviewSlotsForAsync(Saturday);
        await Expect(Schedules.PreviewAvailableSlots).ToHaveCountAsync(8); // 8:00, 8:30 … 11:30
        await Expect(Schedules.PreviewSlots.First).ToHaveTextAsync("8:00 AM");
        await Expect(Schedules.PreviewSlots.Last).ToHaveTextAsync("11:30 AM");
    }


    [Test, Description("F-04 · TC-SCH-02 · Boundary: a block shorter than one slot is rejected.")]
    public async Task TC_SCH_02_BlockMustFitOneSlot()
    {
        var santos = await OpenNewScheduleAsAdminAsync();

        await Form.FillAsync(DayOfWeek.Saturday, "09:00", "09:20", 30, santos);
        await Form.SaveAsync();

        await Expect(Form.ValidationSummary).ToContainTextAsync("The schedule must be long enough for at least one appointment slot.");
        Assert.That(await Db.SchedulesAsync(santos, DayOfWeek.Saturday), Is.Empty);
    }

    [Test, Description("F-04 · TC-SCH-03 · Business rule: active blocks of the same doctor and day cannot overlap.")]
    public async Task TC_SCH_03_OverlappingBlockIsRejected()
    {
        var santos = await OpenNewScheduleAsAdminAsync();
        var mondayBlocksBefore = (await Db.SchedulesAsync(santos, DayOfWeek.Monday)).Count;

        await Form.FillAsync(DayOfWeek.Monday, "11:00", "14:00", 30, santos); // existing: 9:00–12:00 and 13:00–17:00
        await Form.SaveAsync();

        await Expect(Form.ValidationSummary).ToContainTextAsync("This overlaps an existing Monday schedule");
        Assert.That(await Db.SchedulesAsync(santos, DayOfWeek.Monday), Has.Count.EqualTo(mondayBlocksBefore));
    }

    [Test, Description("F-04 · TC-SCH-04 · Boundary: the page offers 15–60 minutes; the server accepts 15 and 60 and rejects 14 and 61.")]
    public async Task TC_SCH_04_SlotLengthLimits()
    {
        var santos = await OpenNewScheduleAsAdminAsync();
        await Expect(Form.SlotLengthOptions).ToHaveTextAsync(new[] { "15 minutes", "20 minutes", "30 minutes", "45 minutes", "60 minutes" });

        foreach (var invalid in new[] { 14, 61 })
        {
            await Form.OpenCreateAsync(santos);
            await Form.FillAsync(DayOfWeek.Saturday, "08:00", "12:00", invalid, santos);
            await Form.ForceSaveAsync();
            await Expect(Form.FieldError("SlotDurationMinutes")).ToContainTextAsync("Slot length must be between 15 and 60 minutes.");
        }
        Assert.That(await Db.SchedulesAsync(santos, DayOfWeek.Saturday), Is.Empty);

        await Form.OpenCreateAsync(santos);
        await Form.FillAsync(DayOfWeek.Saturday, "08:00", "12:00", 15, santos);
        await Form.ForceSaveAsync();
        await Expect(Schedules.Toast).ToContainTextAsync("Schedule added.");

        await Form.OpenCreateAsync(santos);
        await Form.FillAsync(DayOfWeek.Sunday, "08:00", "12:00", 60, santos);
        await Form.ForceSaveAsync();
        await Expect(Schedules.Toast).ToContainTextAsync("Schedule added.");

        Assert.That((await Db.SchedulesAsync(santos, DayOfWeek.Saturday)).Single().SlotDurationMinutes, Is.EqualTo(15));
        Assert.That((await Db.SchedulesAsync(santos, DayOfWeek.Sunday)).Single().SlotDurationMinutes, Is.EqualTo(60));
    }

    [Test, Description("F-04 · TC-SCH-05 · Business rule: a deactivated block shows as Inactive and no longer offers slots for booking.")]
    public async Task TC_SCH_05_DeactivatedBlockOffersNoSlots()
    {
        var santos = await Db.DoctorIdAsync(Accounts.DrSantos.Email);
        var wednesday = ClinicDates.Next(DayOfWeek.Wednesday); // Dr. Santos: only 9:00–12:00 on Wednesdays
        await LoginAsAsync(Accounts.Admin);
        await Schedules.OpenAsync(santos);

        await Schedules.DeactivateAsync(DayOfWeek.Wednesday, "9:00 AM – 12:00 PM");

        await Expect(Schedules.Block(DayOfWeek.Wednesday, "9:00 AM – 12:00 PM")).ToContainTextAsync("Inactive");
        await Schedules.PreviewSlotsForAsync(wednesday);
        await Expect(Schedules.PreviewSummary).ToHaveTextAsync("The doctor has no schedule on Wednesdays. Please pick another date.");
        Assert.That((await Db.SchedulesAsync(santos, DayOfWeek.Wednesday)).Single().Status, Is.EqualTo(RecordStatus.Inactive));

        // A patient trying to book that day gets no slots.
        var patient = await NewSessionAsync();
        await LoginAsAsync(Accounts.PatientMiguel, patient);
        var booking = new BookAppointmentPage(patient, BaseUrl);
        await booking.OpenAsync();
        await booking.SelectDoctorAsync(santos);
        await booking.SetDateAsync(wednesday);
        await Expect(booking.SlotMessage).ToHaveTextAsync("The doctor has no schedule on Wednesdays. Please pick another date.");
        await Expect(booking.SlotButtons).ToHaveCountAsync(0);
    }

    [Test, Description("F-04 · TC-SCH-06 · Prohibited: a doctor cannot edit another doctor's schedule.")]
    public async Task TC_SCH_06_DoctorCannotEditAnotherDoctorsSchedule()
    {
        var santos = await Db.DoctorIdAsync(Accounts.DrSantos.Email);
        var cruz = await Db.DoctorIdAsync(Accounts.DrCruz.Email);
        var cruzMonday = (await Db.SchedulesAsync(cruz, DayOfWeek.Monday)).First();
        var dashboard = await LoginAsAsync(Accounts.DrSantos);

        await Form.OpenEditAsync(cruzMonday.ScheduleId);
        await Expect(Form.AccessDeniedHeading).ToBeVisibleAsync();

        // Save the edit anyway, posting Dr. Santos's OWN doctor ID so only the ownership check on the block can stop it.
        await dashboard.OpenAsync(); // a page of their own, to get a valid anti-forgery token
        await dashboard.PostFormAsync($"/DoctorSchedules/Edit/{cruzMonday.ScheduleId}", new Dictionary<string, string>
        {
            ["ScheduleId"] = cruzMonday.ScheduleId.ToString(),
            ["DoctorId"] = santos.ToString(),
            ["AvailableDay"] = nameof(DayOfWeek.Sunday),
            ["StartTime"] = "08:00",
            ["EndTime"] = "10:00",
            ["SlotDurationMinutes"] = "60",
            ["Status"] = nameof(RecordStatus.Active)
        });
        await Expect(dashboard.AccessDeniedHeading).ToBeVisibleAsync();

        // Deactivate it directly.
        await dashboard.OpenAsync();
        await dashboard.PostFormAsync("/DoctorSchedules/ToggleStatus",
            new Dictionary<string, string> { ["id"] = cruzMonday.ScheduleId.ToString() });
        await Expect(dashboard.AccessDeniedHeading).ToBeVisibleAsync();

        var after = (await Db.SchedulesAsync(cruz, DayOfWeek.Monday)).SingleOrDefault(s => s.ScheduleId == cruzMonday.ScheduleId);
        Assert.That(after, Is.Not.Null, "The block must still belong to Dr. Cruz on Monday.");
        Assert.Multiple(() =>
        {
            Assert.That(after!.StartTime, Is.EqualTo(cruzMonday.StartTime));
            Assert.That(after.EndTime, Is.EqualTo(cruzMonday.EndTime));
            Assert.That(after.SlotDurationMinutes, Is.EqualTo(cruzMonday.SlotDurationMinutes));
            Assert.That(after.Status, Is.EqualTo(cruzMonday.Status));
        });
    }
}
