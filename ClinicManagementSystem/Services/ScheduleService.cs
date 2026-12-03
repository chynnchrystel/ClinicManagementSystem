using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Services;

public interface IScheduleService
{
    /// <summary>Validates a schedule block: time order, slot fit and overlap with the doctor's other active blocks.</summary>
    Task<ServiceResult> ValidateAsync(DoctorSchedule schedule);

    /// <summary>
    /// Upcoming active appointments of a doctor that no longer fit: the doctor is archived / not
    /// available, or the booked time is outside every active schedule block. Used to warn staff after
    /// a schedule or availability change, since existing appointments are never moved automatically.
    /// </summary>
    Task<int> CountAppointmentsOutsideScheduleAsync(int doctorId);
}

public class ScheduleService : IScheduleService
{
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _clock;

    public ScheduleService(ApplicationDbContext db, TimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<int> CountAppointmentsOutsideScheduleAsync(int doctorId)
    {
        var doctor = await _db.Doctors.AsNoTracking().FirstOrDefaultAsync(d => d.DoctorId == doctorId);
        if (doctor is null) return 0;

        var now = _clock.GetLocalNow().DateTime;
        var today = now.Date;
        var upcoming = (await _db.Appointments.AsNoTracking()
                .Where(a => a.DoctorId == doctorId && a.AppointmentDate >= today
                            && AppointmentStatusRules.SlotBlockingStatuses.Contains(a.Status))
                .Select(a => new { a.AppointmentDate, a.AppointmentTime })
                .ToListAsync())
            .Where(a => a.AppointmentDate + a.AppointmentTime > now)
            .ToList();

        if (doctor.IsArchived || doctor.AvailabilityStatus != AvailabilityStatus.Available) return upcoming.Count;

        var blocks = await _db.DoctorSchedules.AsNoTracking()
            .Where(s => s.DoctorId == doctorId && s.Status == RecordStatus.Active)
            .ToListAsync();
        return upcoming.Count(a => !blocks.Any(b => b.AvailableDay == a.AppointmentDate.DayOfWeek
                                                   && b.StartTime <= a.AppointmentTime && a.AppointmentTime < b.EndTime));
    }

    public async Task<ServiceResult> ValidateAsync(DoctorSchedule schedule)
    {
        if (schedule.EndTime <= schedule.StartTime)
            return ServiceResult.Fail("End time must be later than start time.");

        if ((schedule.EndTime - schedule.StartTime).TotalMinutes < schedule.SlotDurationMinutes)
            return ServiceResult.Fail("The schedule must be long enough for at least one appointment slot.");

        if (schedule.Status != RecordStatus.Active) return ServiceResult.Ok(); // inactive blocks never clash

        // Load the doctor's other active blocks for that day and compare in memory
        // (at most a handful of rows) – keeps the TimeSpan logic provider-independent.
        var others = await _db.DoctorSchedules.AsNoTracking()
            .Where(s => s.DoctorId == schedule.DoctorId && s.AvailableDay == schedule.AvailableDay
                        && s.Status == RecordStatus.Active && s.ScheduleId != schedule.ScheduleId)
            .ToListAsync();

        // Two intervals [a,b) and [c,d) overlap when a < d and c < b.
        var clash = others.FirstOrDefault(o => schedule.StartTime < o.EndTime && o.StartTime < schedule.EndTime);
        if (clash is not null)
            return ServiceResult.Fail(
                $"This overlaps an existing {clash.AvailableDay} schedule " +
                $"({DateTime.Today.Add(clash.StartTime):h:mm tt} – {DateTime.Today.Add(clash.EndTime):h:mm tt}).");

        return ServiceResult.Ok();
    }
}
