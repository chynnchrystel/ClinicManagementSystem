using System.Data;
using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Services;

public record TimeSlot(TimeSpan Time, bool IsAvailable)
{
    public string Value => Time.ToString(@"hh\:mm");
    public string Label => DateTime.Today.Add(Time).ToString("h:mm tt");
}

public interface IAppointmentService
{
    /// <summary>All slots generated from the doctor's active schedule for that date, flagged as free/taken.</summary>
    Task<IReadOnlyList<TimeSlot>> GetSlotsAsync(int doctorId, DateTime date, int? excludeAppointmentId = null);

    /// <summary>Server-side booking validation (past dates, availability, double booking).</summary>
    Task<ServiceResult> ValidateBookingAsync(int patientId, int doctorId, DateTime date, TimeSpan time, int? excludeAppointmentId = null);

    Task<ServiceResult<Appointment>> CreateAsync(int patientId, int doctorId, DateTime date, TimeSpan time,
        string reason, AppointmentStatus initialStatus, string actor);

    Task<ServiceResult> ChangeStatusAsync(int appointmentId, AppointmentStatus newStatus, string action, string? remarks, string actor);

    Task<ServiceResult> RescheduleAsync(int appointmentId, DateTime newDate, TimeSpan newTime, string? remarks, string actor);
}

/// <summary>
/// All appointment business rules live here (not in controllers or views) so that the web UI,
/// AJAX endpoints and the unit tests share exactly the same logic.
/// </summary>
public class AppointmentService : IAppointmentService
{
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _clock;
    private readonly IActivityLogService _activity;

    public AppointmentService(ApplicationDbContext db, TimeProvider clock, IActivityLogService activity)
    {
        _db = db;
        _clock = clock;
        _activity = activity;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;

    public async Task<IReadOnlyList<TimeSlot>> GetSlotsAsync(int doctorId, DateTime date, int? excludeAppointmentId = null)
    {
        var day = date.Date;

        var schedules = await _db.DoctorSchedules.AsNoTracking()
            .Where(s => s.DoctorId == doctorId && s.AvailableDay == day.DayOfWeek && s.Status == RecordStatus.Active)
            .ToListAsync();
        if (schedules.Count == 0) return Array.Empty<TimeSlot>();

        // Times already held by active appointments for this doctor on that day.
        var taken = (await _db.Appointments.AsNoTracking()
                .Where(a => a.DoctorId == doctorId && a.AppointmentDate == day
                            && AppointmentStatusRules.SlotBlockingStatuses.Contains(a.Status)
                            && (excludeAppointmentId == null || a.AppointmentId != excludeAppointmentId))
                .Select(a => a.AppointmentTime)
                .ToListAsync())
            .ToHashSet();

        var now = Now;
        var slots = new List<TimeSlot>();
        foreach (var schedule in schedules.OrderBy(s => s.StartTime))
        {
            var step = TimeSpan.FromMinutes(schedule.SlotDurationMinutes);
            // A slot is offered only if it fits entirely inside the schedule block.
            for (var t = schedule.StartTime; t + step <= schedule.EndTime; t += step)
            {
                var inPast = day + t <= now;
                slots.Add(new TimeSlot(t, !inPast && !taken.Contains(t)));
            }
        }
        return slots.DistinctBy(s => s.Time).OrderBy(s => s.Time).ToList();
    }

    public async Task<ServiceResult> ValidateBookingAsync(int patientId, int doctorId, DateTime date, TimeSpan time, int? excludeAppointmentId = null)
    {
        var day = date.Date;
        if (day + time <= Now)
            return ServiceResult.Fail("Appointments cannot be booked in the past.");
        if (day > Now.Date.AddMonths(6))
            return ServiceResult.Fail("Appointments can be booked at most 6 months in advance.");

        var patient = await _db.Patients.AsNoTracking().FirstOrDefaultAsync(p => p.PatientId == patientId);
        if (patient is null) return ServiceResult.Fail("Patient not found.");
        if (patient.AccountStatus != RecordStatus.Active)
            return ServiceResult.Fail("This patient record is inactive.");

        var doctor = await _db.Doctors.AsNoTracking().FirstOrDefaultAsync(d => d.DoctorId == doctorId);
        if (doctor is null || doctor.IsArchived) return ServiceResult.Fail("Doctor not found.");
        if (doctor.AvailabilityStatus != AvailabilityStatus.Available)
            return ServiceResult.Fail($"{doctor.FullName} is not currently accepting appointments.");

        var slots = await GetSlotsAsync(doctorId, day, excludeAppointmentId);
        var slot = slots.FirstOrDefault(s => s.Time == time);
        if (slot is null)
            return ServiceResult.Fail("The selected time is outside the doctor's available schedule.");
        if (!slot.IsAvailable)
            return ServiceResult.Fail("The selected time slot is already booked. Please choose another slot.");

        // A patient cannot be in two places at once.
        var patientClash = await _db.Appointments.AnyAsync(a =>
            a.PatientId == patientId && a.AppointmentDate == day && a.AppointmentTime == time
            && AppointmentStatusRules.SlotBlockingStatuses.Contains(a.Status)
            && (excludeAppointmentId == null || a.AppointmentId != excludeAppointmentId));
        if (patientClash)
            return ServiceResult.Fail("The patient already has another appointment at this date and time.");

        return ServiceResult.Ok();
    }

    public async Task<ServiceResult<Appointment>> CreateAsync(int patientId, int doctorId, DateTime date, TimeSpan time,
        string reason, AppointmentStatus initialStatus, string actor)
    {
        if (initialStatus is not (AppointmentStatus.Pending or AppointmentStatus.Approved))
            return ServiceResult<Appointment>.Fail("New appointments must start as Pending or Approved.");

        // Serializable transaction: the availability check and the insert happen atomically,
        // so two simultaneous requests cannot both grab the same slot.
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var validation = await ValidateBookingAsync(patientId, doctorId, date, time);
        if (!validation.Succeeded) return ServiceResult<Appointment>.Fail(validation.Error!);

        var appointment = new Appointment
        {
            PatientId = patientId,
            DoctorId = doctorId,
            AppointmentDate = date.Date,
            AppointmentTime = time,
            ReasonForVisit = reason.Trim(),
            Status = initialStatus,
            CreatedDate = Now
        };
        appointment.History.Add(new AppointmentHistory
        {
            ToStatus = initialStatus,
            Action = initialStatus == AppointmentStatus.Pending ? "Requested" : "Created",
            ChangedBy = actor,
            ChangedAt = Now
        });

        _db.Appointments.Add(appointment);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await _activity.LogAsync(appointment.Status == AppointmentStatus.Pending ? "Appointment Requested" : "Appointment Created",
            $"Appointment #{appointment.AppointmentId} for {date:MMM d, yyyy} at {DateTime.Today.Add(time):h:mm tt}",
            "Appointment", appointment.AppointmentId, actor);

        return ServiceResult<Appointment>.Ok(appointment);
    }

    public async Task<ServiceResult> ChangeStatusAsync(int appointmentId, AppointmentStatus newStatus, string action, string? remarks, string actor)
    {
        var appointment = await _db.Appointments.FirstOrDefaultAsync(a => a.AppointmentId == appointmentId);
        if (appointment is null) return ServiceResult.Fail("Appointment not found.");

        if (!AppointmentStatusRules.CanTransition(appointment.Status, newStatus))
            return ServiceResult.Fail($"An appointment that is {appointment.Status} cannot be changed to {newStatus}.");

        if (newStatus == AppointmentStatus.Completed && appointment.AppointmentDate.Date > Now.Date)
            return ServiceResult.Fail("An appointment cannot be completed before its scheduled date.");

        var from = appointment.Status;
        appointment.Status = newStatus;
        appointment.UpdatedDate = Now;
        if (!string.IsNullOrWhiteSpace(remarks)) appointment.Remarks = remarks.Trim();

        _db.AppointmentHistories.Add(new AppointmentHistory
        {
            AppointmentId = appointmentId,
            FromStatus = from,
            ToStatus = newStatus,
            Action = action,
            Notes = remarks?.Trim(),
            ChangedBy = actor,
            ChangedAt = Now
        });
        await _db.SaveChangesAsync();
        await _activity.LogAsync($"Appointment {action}", $"Appointment #{appointmentId}: {from} → {newStatus}",
            "Appointment", appointmentId, actor);
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult> RescheduleAsync(int appointmentId, DateTime newDate, TimeSpan newTime, string? remarks, string actor)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var appointment = await _db.Appointments.FirstOrDefaultAsync(a => a.AppointmentId == appointmentId);
        if (appointment is null) return ServiceResult.Fail("Appointment not found.");
        if (!AppointmentStatusRules.CanTransition(appointment.Status, AppointmentStatus.Rescheduled))
            return ServiceResult.Fail($"A {appointment.Status} appointment cannot be rescheduled.");
        if (appointment.AppointmentDate == newDate.Date && appointment.AppointmentTime == newTime)
            return ServiceResult.Fail("Please choose a different date or time.");

        // Exclude the appointment itself so its current slot does not count as "taken".
        var validation = await ValidateBookingAsync(appointment.PatientId, appointment.DoctorId, newDate, newTime, appointmentId);
        if (!validation.Succeeded) return validation;

        var oldText = $"{appointment.AppointmentDate:MMM d, yyyy} {DateTime.Today.Add(appointment.AppointmentTime):h:mm tt}";
        var from = appointment.Status;
        appointment.AppointmentDate = newDate.Date;
        appointment.AppointmentTime = newTime;
        appointment.Status = AppointmentStatus.Rescheduled;
        appointment.UpdatedDate = Now;
        if (!string.IsNullOrWhiteSpace(remarks)) appointment.Remarks = remarks.Trim();

        var note = $"Moved from {oldText} to {newDate:MMM d, yyyy} {DateTime.Today.Add(newTime):h:mm tt}."
                   + (string.IsNullOrWhiteSpace(remarks) ? "" : " " + remarks.Trim());
        _db.AppointmentHistories.Add(new AppointmentHistory
        {
            AppointmentId = appointmentId,
            FromStatus = from,
            ToStatus = AppointmentStatus.Rescheduled,
            Action = "Rescheduled",
            Notes = note.Length > 500 ? note[..500] : note,
            ChangedBy = actor,
            ChangedAt = Now
        });
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await _activity.LogAsync("Appointment Rescheduled", $"Appointment #{appointmentId} moved to {newDate:MMM d}",
            "Appointment", appointmentId, actor);
        return ServiceResult.Ok();
    }
}
