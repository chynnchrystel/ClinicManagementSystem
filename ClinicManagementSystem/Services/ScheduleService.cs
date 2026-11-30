using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Services;

public interface IScheduleService
{
    /// <summary>Validates a schedule block: time order, slot fit and overlap with the doctor's other active blocks.</summary>
    Task<ServiceResult> ValidateAsync(DoctorSchedule schedule);
}

public class ScheduleService : IScheduleService
{
    private readonly ApplicationDbContext _db;

    public ScheduleService(ApplicationDbContext db) => _db = db;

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
