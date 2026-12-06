using ClinicManagementSystem.Models;

namespace ClinicManagementSystem.Services;

/// <summary>
/// The appointment state machine. Every status change in the system goes through
/// <see cref="CanTransition"/>, so invalid jumps (e.g. Cancelled -> Approved) are impossible.
///
///   Pending ──approve──> Approved ──complete──> Completed
///      │                   │  ▲
///      │               reschedule│
///      │                   ▼  │approve
///      └──reschedule──> Rescheduled ──complete──> Completed
///   Pending / Approved / Rescheduled ──cancel or reject──> Cancelled
/// </summary>
public static class AppointmentStatusRules
{
    /// <summary>Statuses that occupy a doctor's time slot.</summary>
    public static readonly AppointmentStatus[] SlotBlockingStatuses =
    {
        AppointmentStatus.Pending, AppointmentStatus.Approved, AppointmentStatus.Rescheduled
    };

    private static readonly Dictionary<AppointmentStatus, AppointmentStatus[]> Allowed = new()
    {
        [AppointmentStatus.Pending] = new[] { AppointmentStatus.Approved, AppointmentStatus.Rescheduled, AppointmentStatus.Cancelled },
        [AppointmentStatus.Approved] = new[] { AppointmentStatus.Rescheduled, AppointmentStatus.Completed, AppointmentStatus.Cancelled },
        [AppointmentStatus.Rescheduled] = new[] { AppointmentStatus.Approved, AppointmentStatus.Rescheduled, AppointmentStatus.Completed, AppointmentStatus.Cancelled },
        [AppointmentStatus.Completed] = Array.Empty<AppointmentStatus>(),
        [AppointmentStatus.Cancelled] = Array.Empty<AppointmentStatus>()
    };

    public static bool CanTransition(AppointmentStatus from, AppointmentStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    public static bool IsFinal(AppointmentStatus status) =>
        status is AppointmentStatus.Completed or AppointmentStatus.Cancelled;

    /// <summary>
    /// Patients may cancel their own appointment while it is still active and has not started yet.
    /// </summary>
    public static bool PatientCanCancel(Appointment appointment, DateTime now) =>
        SlotBlockingStatuses.Contains(appointment.Status) && appointment.ScheduledAt > now;

    /// <summary>A doctor can complete an approved/rescheduled appointment on or after its date.</summary>
    public static bool CanComplete(Appointment appointment, DateTime now) =>
        CanTransition(appointment.Status, AppointmentStatus.Completed) && appointment.AppointmentDate.Date <= now.Date;

    /// <summary>
    /// A doctor may start the consultation of a confirmed (Approved/Rescheduled) appointment before its
    /// date, e.g. when the patient arrives early. Pending requests must be approved by the clinic first.
    /// </summary>
    public static bool CanStartEarly(Appointment appointment, DateTime now) =>
        appointment.Status is AppointmentStatus.Approved or AppointmentStatus.Rescheduled
        && appointment.AppointmentDate.Date > now.Date;

    /// <summary>
    /// A Pending request whose scheduled time has passed without being approved. "Overdue" is not a
    /// stored status – it is derived from Pending + time – so nothing has to update the database when
    /// the clock passes the slot. Overdue requests can no longer be approved or declined; staff must
    /// reschedule them to a new time instead.
    /// </summary>
    public static bool IsOverdue(Appointment appointment, DateTime now) =>
        appointment.Status == AppointmentStatus.Pending && appointment.ScheduledAt <= now;

    /// <summary>
    /// A confirmed (Approved/Rescheduled) appointment whose scheduled time has passed but which has not
    /// been completed yet – the doctor still owes the consultation. Also derived, never stored.
    /// </summary>
    public static bool IsConsultationOverdue(Appointment appointment, DateTime now) =>
        appointment.Status is AppointmentStatus.Approved or AppointmentStatus.Rescheduled && appointment.ScheduledAt <= now;

    /// <summary>Either kind of overdue: an unapproved request or an unfinished consultation.</summary>
    public static bool IsAnyOverdue(Appointment appointment, DateTime now) =>
        IsOverdue(appointment, now) || IsConsultationOverdue(appointment, now);

    public const string OverdueLabel = "Overdue";
    public const string OverdueBadgeClass = "badge-soft-overdue";
    public const string OverdueColorHex = "#EA580C";

    public static string BadgeClass(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "badge-soft-warning",
        AppointmentStatus.Approved => "badge-soft-primary",
        AppointmentStatus.Rescheduled => "badge-soft-info",
        AppointmentStatus.Completed => "badge-soft-success",
        AppointmentStatus.Cancelled => "badge-soft-danger",
        _ => "badge-soft-secondary"
    };

    public static string ColorHex(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "#F59E0B",
        AppointmentStatus.Approved => "#2563EB",
        AppointmentStatus.Rescheduled => "#0D9488",
        AppointmentStatus.Completed => "#16A34A",
        AppointmentStatus.Cancelled => "#DC2626",
        _ => "#64748B"
    };
}
