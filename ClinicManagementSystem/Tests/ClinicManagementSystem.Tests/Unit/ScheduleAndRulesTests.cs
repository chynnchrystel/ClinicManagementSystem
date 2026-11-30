using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.Tests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClinicManagementSystem.Tests.Unit;

public class ScheduleServiceTests : IDisposable
{
    private readonly TestDatabase _t = new();
    public void Dispose() => _t.Dispose();

    private DoctorSchedule Block(int start, int end, DayOfWeek day = DayOfWeek.Monday) => new()
    {
        DoctorId = _t.Doctor.DoctorId, AvailableDay = day, StartTime = new(start, 0, 0), EndTime = new(end, 0, 0), SlotDurationMinutes = 30
    };

    [Fact(DisplayName = "TC-SCH-01 Overlapping schedule for the same doctor/day is rejected")]
    public async Task Overlap_IsRejected()
    {
        var result = await new ScheduleService(_t.Db).ValidateAsync(Block(11, 14)); // existing Monday 9–12
        Assert.False(result.Succeeded);
        Assert.Contains("overlaps", result.Error);
    }

    [Fact(DisplayName = "TC-SCH-02 Adjacent and other-day schedules are allowed")]
    public async Task Adjacent_IsAllowed()
    {
        var service = new ScheduleService(_t.Db);
        Assert.True((await service.ValidateAsync(Block(12, 15))).Succeeded);               // touches 12:00 but does not overlap
        Assert.True((await service.ValidateAsync(Block(9, 12, DayOfWeek.Tuesday))).Succeeded);
    }

    [Fact(DisplayName = "TC-SCH-03 End time must be after start time")]
    public async Task EndBeforeStart_IsRejected()
    {
        var result = await new ScheduleService(_t.Db).ValidateAsync(Block(15, 13, DayOfWeek.Friday));
        Assert.False(result.Succeeded);
    }

    [Fact(DisplayName = "TC-SCH-04 Editing a schedule does not clash with itself")]
    public async Task EditingSelf_IsAllowed()
    {
        var existing = _t.Db.DoctorSchedules.First(s => s.DoctorId == _t.Doctor.DoctorId);
        existing.EndTime = new(12, 30, 0);
        Assert.True((await new ScheduleService(_t.Db).ValidateAsync(existing)).Succeeded);
    }
}

public class AppointmentStatusRulesTests
{
    [Theory(DisplayName = "TC-RUL-01 Status transition matrix")]
    [InlineData(AppointmentStatus.Pending, AppointmentStatus.Approved, true)]
    [InlineData(AppointmentStatus.Pending, AppointmentStatus.Completed, false)]
    [InlineData(AppointmentStatus.Approved, AppointmentStatus.Completed, true)]
    [InlineData(AppointmentStatus.Approved, AppointmentStatus.Rescheduled, true)]
    [InlineData(AppointmentStatus.Rescheduled, AppointmentStatus.Approved, true)]
    [InlineData(AppointmentStatus.Completed, AppointmentStatus.Cancelled, false)]
    [InlineData(AppointmentStatus.Cancelled, AppointmentStatus.Approved, false)]
    public void Transitions(AppointmentStatus from, AppointmentStatus to, bool allowed) =>
        Assert.Equal(allowed, AppointmentStatusRules.CanTransition(from, to));

    [Fact(DisplayName = "TC-RUL-02 Patients may cancel only future active appointments")]
    public void PatientCancelEligibility()
    {
        var now = new DateTime(2030, 1, 7, 10, 0, 0);
        var future = new Appointment { AppointmentDate = now.Date, AppointmentTime = new(11, 0, 0), Status = AppointmentStatus.Approved };
        var past = new Appointment { AppointmentDate = now.Date, AppointmentTime = new(9, 0, 0), Status = AppointmentStatus.Approved };
        var completed = new Appointment { AppointmentDate = now.Date.AddDays(1), AppointmentTime = new(9, 0, 0), Status = AppointmentStatus.Completed };

        Assert.True(AppointmentStatusRules.PatientCanCancel(future, now));
        Assert.False(AppointmentStatusRules.PatientCanCancel(past, now));
        Assert.False(AppointmentStatusRules.PatientCanCancel(completed, now));
    }
}

public class AssistantServiceTests : IDisposable
{
    private readonly TestDatabase _t = new();
    public void Dispose() => _t.Dispose();

    private AssistantService Create() => new(_t.Db,
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Clinic:Hours"] = "Mon–Fri 8–6" }).Build(),
        NullLogger<AssistantService>.Instance);

    [Theory(DisplayName = "TC-AI-01 Assistant refuses to diagnose or prescribe")]
    [InlineData("What medicine should I take for my headache?")]
    [InlineData("Can you diagnose my rash?")]
    public async Task RefusesMedicalAdvice(string question)
    {
        var reply = await Create().AskAsync(question);
        Assert.Equal("FAQ", reply.Source); // no API key configured → FAQ fallback
        Assert.Contains("can't give medical advice", reply.Answer);
    }

    [Fact(DisplayName = "TC-AI-02 Assistant finds doctors by specialization from the database")]
    public async Task FindsDoctorsBySpecialization()
    {
        var reply = await Create().AskAsync("Who are your general medicine doctors?");
        Assert.Contains("Dr. Test Doctor", reply.Answer);
    }

    [Fact(DisplayName = "TC-AI-03 Assistant explains appointment statuses")]
    public async Task ExplainsStatuses()
    {
        var reply = await Create().AskAsync("What does pending status mean?");
        Assert.Contains("Pending", reply.Answer);
        Assert.Contains("Approved", reply.Answer);
    }
}
