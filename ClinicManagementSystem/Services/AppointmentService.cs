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

    /// <param name="allowEarly">Completing before the appointment date is allowed only when the doctor
    /// explicitly chose "Start consultation early".</param>
    Task<ServiceResult> ChangeStatusAsync(int appointmentId, AppointmentStatus newStatus, string action, string? remarks, string actor, bool allowEarly = false);

    /// <param name="asRequest">
    /// True when a doctor proposes the new time: the appointment moves to the new slot as Pending,
    /// so the PATIENT accepts or declines it (AwaitingPatientConfirmation). False (staff) confirms it as Rescheduled.
    /// </param>
    Task<ServiceResult> RescheduleAsync(int appointmentId, DateTime newDate, TimeSpan newTime, string? remarks, string actor, bool asRequest = false);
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

    /// <summary>How many Pending (not yet approved) future requests one patient may have at the same time.</summary>
    public const int MaxPendingRequestsPerPatient = 5;

    private const string SlotJustTakenMessage =
        "That time slot was just taken by another booking. Please choose another slot.";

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

        // Start times already held by active appointments for this doctor on that day.
        var takenStarts = await _db.Appointments.AsNoTracking()
            .Where(a => a.DoctorId == doctorId && a.AppointmentDate == day
                        && AppointmentStatusRules.SlotBlockingStatuses.Contains(a.Status)
                        && (excludeAppointmentId == null || a.AppointmentId != excludeAppointmentId))
            .Select(a => a.AppointmentTime)
            .ToListAsync();

        var now = Now;
        var slots = new List<TimeSlot>();
        foreach (var schedule in schedules.OrderBy(s => s.StartTime))
        {
            var step = TimeSpan.FromMinutes(schedule.SlotDurationMinutes);
            // A slot is offered only if it fits entirely inside the schedule block.
            for (var t = schedule.StartTime; t + step <= schedule.EndTime; t += step)
            {
                var inPast = day + t <= now;
                var overlapsBooking = takenStarts.Any(start =>
                    Overlaps(t, t + step, start, start + BookedDuration(start, schedules, step)));
                slots.Add(new TimeSlot(t, !inPast && !overlapsBooking));
            }
        }
        return slots.DistinctBy(s => s.Time).OrderBy(s => s.Time).ToList();
    }

    /// <summary>Two intervals [a,b) and [c,d) overlap when a &lt; d and c &lt; b.</summary>
    private static bool Overlaps(TimeSpan aStart, TimeSpan aEnd, TimeSpan bStart, TimeSpan bEnd) =>
        aStart < bEnd && bStart < aEnd;

    /// <summary>
    /// How long an existing booking occupies the doctor. Appointments do not store a duration, so it is
    /// taken from the active schedule block the booking falls in. If the schedule was edited and the
    /// booking no longer falls in any block, the slot length being checked is used instead.
    /// Comparing time ranges (not just start times) means a 9:30 booking still blocks a 9:20 or 9:40
    /// slot after the slot length is changed from 30 to 20 minutes.
    /// </summary>
    private static TimeSpan BookedDuration(TimeSpan start, IEnumerable<DoctorSchedule> schedules, TimeSpan fallback)
    {
        var block = schedules.FirstOrDefault(s => s.StartTime <= start && start < s.EndTime);
        return block is null ? fallback : TimeSpan.FromMinutes(block.SlotDurationMinutes);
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
            return ServiceResult.Fail($"This patient record is inactive. Reactivate {patient.FullName} under Patients first.");

        var doctor = await _db.Doctors.AsNoTracking().Include(d => d.Specialization).FirstOrDefaultAsync(d => d.DoctorId == doctorId);
        if (doctor is null || doctor.IsArchived) return ServiceResult.Fail("Doctor not found.");
        if (doctor.AvailabilityStatus != AvailabilityStatus.Available)
            return ServiceResult.Fail($"{doctor.FullName} is not currently accepting appointments.");
        // Turning a specialization off hides its doctors from patients; staff bookings must respect it too.
        if (doctor.Specialization is { Status: not RecordStatus.Active })
            return ServiceResult.Fail($"{doctor.Specialization.Name} is not currently offered, so {doctor.FullName} cannot be booked.");

        var slots = await GetSlotsAsync(doctorId, day, excludeAppointmentId);
        var slot = slots.FirstOrDefault(s => s.Time == time);
        if (slot is null)
            return ServiceResult.Fail("The selected time is outside the doctor's available schedule.");
        if (!slot.IsAvailable)
            return ServiceResult.Fail("The selected time slot is already booked. Please choose another slot.");

        // A patient cannot be in two places at once. Compare time RANGES, not just start times:
        // a 9:00–9:30 visit with one doctor must also block 9:15 with another doctor.
        if (await PatientHasOverlapAsync(patientId, doctorId, day, time, excludeAppointmentId))
            return ServiceResult.Fail("The patient already has another appointment at this date and time.");

        return ServiceResult.Ok();
    }

    private async Task<bool> PatientHasOverlapAsync(int patientId, int doctorId, DateTime day, TimeSpan time, int? excludeAppointmentId)
    {
        var others = await _db.Appointments.AsNoTracking()
            .Where(a => a.PatientId == patientId && a.AppointmentDate == day
                        && AppointmentStatusRules.SlotBlockingStatuses.Contains(a.Status)
                        && (excludeAppointmentId == null || a.AppointmentId != excludeAppointmentId))
            .Select(a => new { a.DoctorId, a.AppointmentTime })
            .ToListAsync();
        if (others.Count == 0) return false;

        // Appointments store no duration: it comes from the schedule block of the doctor seen.
        var doctorIds = others.Select(o => o.DoctorId).Append(doctorId).Distinct().ToList();
        var schedules = await _db.DoctorSchedules.AsNoTracking()
            .Where(s => doctorIds.Contains(s.DoctorId) && s.AvailableDay == day.DayOfWeek && s.Status == RecordStatus.Active)
            .ToListAsync();

        var newLength = BookedDuration(time, schedules.Where(s => s.DoctorId == doctorId), TimeSpan.FromMinutes(30));
        return others.Any(o =>
        {
            var length = BookedDuration(o.AppointmentTime, schedules.Where(s => s.DoctorId == o.DoctorId), newLength);
            return Overlaps(time, time + newLength, o.AppointmentTime, o.AppointmentTime + length);
        });
    }

    public async Task<ServiceResult<Appointment>> CreateAsync(int patientId, int doctorId, DateTime date, TimeSpan time,
        string reason, AppointmentStatus initialStatus, string actor)
    {
        if (initialStatus is not (AppointmentStatus.Pending or AppointmentStatus.Approved))
            return ServiceResult<Appointment>.Fail("New appointments must start as Pending or Approved.");

        return await WithConflictRetryAsync(
            () => CreateInTransactionAsync(patientId, doctorId, date, time, reason, initialStatus, actor),
            ServiceResult<Appointment>.Fail(SlotJustTakenMessage));
    }

    private async Task<ServiceResult<Appointment>> CreateInTransactionAsync(int patientId, int doctorId, DateTime date, TimeSpan time,
        string reason, AppointmentStatus initialStatus, string actor)
    {
        // Serializable transaction: the availability check and the insert happen atomically,
        // so two simultaneous requests cannot both grab the same slot.
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        // Patient requests hold a slot while Pending, so cap how many one patient can have open at once.
        // Staff bookings (Approved) are not limited.
        if (initialStatus == AppointmentStatus.Pending)
        {
            var openRequests = await _db.Appointments.CountAsync(a =>
                a.PatientId == patientId && a.Status == AppointmentStatus.Pending && a.AppointmentDate >= Now.Date
                && !a.AwaitingPatientConfirmation); // a time the doctor proposed is not the patient's own request
            if (openRequests >= MaxPendingRequestsPerPatient)
                return ServiceResult<Appointment>.Fail(
                    $"You already have {openRequests} appointment requests waiting for approval. " +
                    "Please wait for the clinic to confirm them, or cancel one, before requesting another.");
        }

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

    public async Task<ServiceResult> ChangeStatusAsync(int appointmentId, AppointmentStatus newStatus, string action, string? remarks, string actor, bool allowEarly = false)
    {
        (ServiceResult Result, AppointmentStatus From) outcome;
        if (_db.Database.CurrentTransaction is not null)
        {
            // The caller already runs a transaction (e.g. saving a consultation and completing the
            // appointment together), so the change simply joins it.
            outcome = await ChangeStatusCoreAsync(appointmentId, newStatus, action, remarks, actor, allowEarly);
        }
        else
        {
            // Serializable: the status is read and written atomically. If two people change the same
            // appointment at the same moment (e.g. one approves while another cancels), only one wins;
            // the other is retried, sees the new status and gets the normal "cannot be changed" message.
            outcome = await WithConflictRetryAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
                var r = await ChangeStatusCoreAsync(appointmentId, newStatus, action, remarks, actor, allowEarly);
                if (r.Result.Succeeded) await tx.CommitAsync();
                return r;
            }, (ServiceResult.Fail(ChangedByOtherUserMessage), default(AppointmentStatus)));
        }

        if (outcome.Result.Succeeded)
            await _activity.LogAsync($"Appointment {action}", $"Appointment #{appointmentId}: {outcome.From} → {newStatus}",
                "Appointment", appointmentId, actor);
        return outcome.Result;
    }

    /// <summary>Appointment.Remarks and AppointmentHistory.Notes hold at most this many characters.</summary>
    private const int MaxNoteLength = 500;

    private const string HasConsultationMessage =
        "The doctor has already recorded a consultation for this visit, so it can no longer be cancelled, moved or marked as a no-show.";

    private static string? FitNote(string? text)
    {
        text = text?.Trim();
        return text?.Length > MaxNoteLength ? text[..MaxNoteLength] : text;
    }

    private Task<bool> HasConsultationAsync(int appointmentId) =>
        _db.ConsultationRecords.AnyAsync(c => c.AppointmentId == appointmentId);

    private const string ChangedByOtherUserMessage =
        "This appointment was just changed by someone else. Please refresh the page and try again.";

    private async Task<(ServiceResult Result, AppointmentStatus From)> ChangeStatusCoreAsync(int appointmentId,
        AppointmentStatus newStatus, string action, string? remarks, string actor, bool allowEarly)
    {
        var appointment = await _db.Appointments.FirstOrDefaultAsync(a => a.AppointmentId == appointmentId);
        if (appointment is null) return (ServiceResult.Fail("Appointment not found."), default);

        if (!AppointmentStatusRules.CanTransition(appointment.Status, newStatus))
            return (ServiceResult.Fail($"An appointment that is {appointment.Status} cannot be changed to {newStatus}."), appointment.Status);

        if (newStatus == AppointmentStatus.Completed && appointment.AppointmentDate.Date > Now.Date && !allowEarly)
            return (ServiceResult.Fail("An appointment cannot be completed before its scheduled date."), appointment.Status);

        // Notes prove the patient was seen: the visit may only be completed from here.
        if (newStatus == AppointmentStatus.Cancelled && await HasConsultationAsync(appointmentId))
            return (ServiceResult.Fail(HasConsultationMessage), appointment.Status);

        // Callers may add a prefix ("Cancelled by patient: …") to a reason that is already at the limit.
        remarks = FitNote(remarks);

        var from = appointment.Status;
        appointment.Status = newStatus;
        appointment.AwaitingPatientConfirmation = false; // any status change settles a pending doctor proposal
        appointment.UpdatedDate = Now;
        if (!string.IsNullOrWhiteSpace(remarks)) appointment.Remarks = remarks;

        _db.AppointmentHistories.Add(new AppointmentHistory
        {
            AppointmentId = appointmentId,
            FromStatus = from,
            ToStatus = newStatus,
            Action = action,
            Notes = remarks,
            ChangedBy = actor,
            ChangedAt = Now
        });
        await _db.SaveChangesAsync();
        return (ServiceResult.Ok(), from);
    }

    public Task<ServiceResult> RescheduleAsync(int appointmentId, DateTime newDate, TimeSpan newTime, string? remarks, string actor, bool asRequest = false) =>
        WithConflictRetryAsync(
            () => RescheduleInTransactionAsync(appointmentId, newDate, newTime, remarks, actor, asRequest),
            ServiceResult.Fail(SlotJustTakenMessage));

    private async Task<ServiceResult> RescheduleInTransactionAsync(int appointmentId, DateTime newDate, TimeSpan newTime, string? remarks, string actor, bool asRequest)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var appointment = await _db.Appointments.FirstOrDefaultAsync(a => a.AppointmentId == appointmentId);
        if (appointment is null) return ServiceResult.Fail("Appointment not found.");
        if (asRequest)
        {
            // A doctor's reschedule request only applies to a confirmed visit; it becomes a new Pending
            // request at the proposed time (the one deliberate step back from confirmed to Pending).
            if (appointment.Status is not (AppointmentStatus.Approved or AppointmentStatus.Rescheduled))
                return ServiceResult.Fail($"A {appointment.Status} appointment cannot be sent back for rescheduling.");
        }
        else if (!AppointmentStatusRules.CanTransition(appointment.Status, AppointmentStatus.Rescheduled))
            return ServiceResult.Fail($"A {appointment.Status} appointment cannot be rescheduled.");
        if (await HasConsultationAsync(appointmentId)) return ServiceResult.Fail(HasConsultationMessage);
        var newStatus = asRequest ? AppointmentStatus.Pending : AppointmentStatus.Rescheduled;
        if (appointment.AppointmentDate == newDate.Date && appointment.AppointmentTime == newTime)
            return ServiceResult.Fail("Please choose a different date or time.");

        // Exclude the appointment itself so its current slot does not count as "taken".
        var validation = await ValidateBookingAsync(appointment.PatientId, appointment.DoctorId, newDate, newTime, appointmentId);
        if (!validation.Succeeded) return validation;

        var oldText = $"{appointment.AppointmentDate:MMM d, yyyy} {DateTime.Today.Add(appointment.AppointmentTime):h:mm tt}";
        var from = appointment.Status;
        appointment.AppointmentDate = newDate.Date;
        appointment.AppointmentTime = newTime;
        appointment.Status = newStatus;
        appointment.AwaitingPatientConfirmation = asRequest; // doctor proposal: the patient must accept it
        appointment.UpdatedDate = Now;
        if (!string.IsNullOrWhiteSpace(remarks)) appointment.Remarks = remarks.Trim();

        var note = (asRequest ? "Doctor requested a new time: " : "")
                   + $"Moved from {oldText} to {newDate:MMM d, yyyy} {DateTime.Today.Add(newTime):h:mm tt}."
                   + (string.IsNullOrWhiteSpace(remarks) ? "" : " " + remarks.Trim());
        _db.AppointmentHistories.Add(new AppointmentHistory
        {
            AppointmentId = appointmentId,
            FromStatus = from,
            ToStatus = newStatus,
            Action = asRequest ? "Reschedule requested" : "Rescheduled",
            Notes = FitNote(note),
            ChangedBy = actor,
            ChangedAt = Now
        });
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await _activity.LogAsync(asRequest ? "Reschedule Requested" : "Appointment Rescheduled", $"Appointment #{appointmentId} moved to {newDate:MMM d}",
            "Appointment", appointmentId, actor);
        return ServiceResult.Ok();
    }

    // ------------------------------------------------------------------ lock conflicts
    /// <summary>
    /// When two people book the same slot at the same moment, MySQL lets one serializable transaction
    /// win and aborts the other with a deadlock / lock-wait error. Instead of an error page, the loser
    /// retries once: the second attempt sees the winner's booking and returns the normal
    /// "already booked" message. If it conflicts again, a friendly message is returned.
    /// </summary>
    private async Task<T> WithConflictRetryAsync<T>(Func<Task<T>> operation, T conflictResult)
    {
        const int maxAttempts = 2;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (Exception ex) when (IsLockConflict(ex))
            {
                // The transaction was rolled back; forget the entities it was about to save.
                _db.ChangeTracker.Clear();
                if (attempt >= maxAttempts) return conflictResult;
            }
        }
    }

    /// <summary>MySQL error 1213 (deadlock) or 1205 (lock wait timeout), possibly wrapped by EF Core.</summary>
    private static bool IsLockConflict(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
        {
            if (e is MySql.Data.MySqlClient.MySqlException { Number: 1213 or 1205 }) return true;
        }
        return false;
    }
}
