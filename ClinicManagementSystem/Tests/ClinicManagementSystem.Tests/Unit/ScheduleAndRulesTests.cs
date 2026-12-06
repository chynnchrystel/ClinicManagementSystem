using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.Tests.Infrastructure;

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
        var result = await new ScheduleService(_t.Db, _t.Clock).ValidateAsync(Block(11, 14)); // existing Monday 9–12
        Assert.False(result.Succeeded);
        Assert.Contains("overlaps", result.Error);
    }

    [Fact(DisplayName = "TC-SCH-02 Adjacent and other-day schedules are allowed")]
    public async Task Adjacent_IsAllowed()
    {
        var service = new ScheduleService(_t.Db, _t.Clock);
        Assert.True((await service.ValidateAsync(Block(12, 15))).Succeeded);               // touches 12:00 but does not overlap
        Assert.True((await service.ValidateAsync(Block(9, 12, DayOfWeek.Tuesday))).Succeeded);
    }

    [Fact(DisplayName = "TC-SCH-03 End time must be after start time")]
    public async Task EndBeforeStart_IsRejected()
    {
        var result = await new ScheduleService(_t.Db, _t.Clock).ValidateAsync(Block(15, 13, DayOfWeek.Friday));
        Assert.False(result.Succeeded);
    }

    [Fact(DisplayName = "TC-SCH-04 Editing a schedule does not clash with itself")]
    public async Task EditingSelf_IsAllowed()
    {
        var existing = _t.Db.DoctorSchedules.First(s => s.DoctorId == _t.Doctor.DoctorId);
        existing.EndTime = new(12, 30, 0);
        Assert.True((await new ScheduleService(_t.Db, _t.Clock).ValidateAsync(existing)).Succeeded);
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

    [Fact(DisplayName = "TC-RUL-03 A pending request becomes overdue once its time passes")]
    public void OverdueDetection()
    {
        var now = new DateTime(2030, 1, 7, 10, 0, 0);
        var pendingPast = new Appointment { AppointmentDate = now.Date, AppointmentTime = new(9, 0, 0), Status = AppointmentStatus.Pending };
        var pendingFuture = new Appointment { AppointmentDate = now.Date, AppointmentTime = new(11, 0, 0), Status = AppointmentStatus.Pending };
        var approvedPast = new Appointment { AppointmentDate = now.Date, AppointmentTime = new(9, 0, 0), Status = AppointmentStatus.Approved };

        Assert.True(AppointmentStatusRules.IsOverdue(pendingPast, now));
        Assert.False(AppointmentStatusRules.IsOverdue(pendingFuture, now));
        Assert.False(AppointmentStatusRules.IsOverdue(approvedPast, now));
    }

    [Fact(DisplayName = "TC-RUL-04 A confirmed visit becomes an overdue consultation once its time passes")]
    public void ConsultationOverdueDetection()
    {
        var now = new DateTime(2030, 1, 7, 10, 0, 0);
        var approvedPast = new Appointment { AppointmentDate = now.Date.AddDays(-1), AppointmentTime = new(9, 0, 0), Status = AppointmentStatus.Approved };
        var rescheduledPast = new Appointment { AppointmentDate = now.Date, AppointmentTime = new(9, 0, 0), Status = AppointmentStatus.Rescheduled };
        var approvedFuture = new Appointment { AppointmentDate = now.Date, AppointmentTime = new(11, 0, 0), Status = AppointmentStatus.Approved };
        var completedPast = new Appointment { AppointmentDate = now.Date.AddDays(-1), AppointmentTime = new(9, 0, 0), Status = AppointmentStatus.Completed };

        Assert.True(AppointmentStatusRules.IsConsultationOverdue(approvedPast, now));
        Assert.True(AppointmentStatusRules.IsConsultationOverdue(rescheduledPast, now));
        Assert.False(AppointmentStatusRules.IsConsultationOverdue(approvedFuture, now));
        Assert.False(AppointmentStatusRules.IsConsultationOverdue(completedPast, now));
    }
}
