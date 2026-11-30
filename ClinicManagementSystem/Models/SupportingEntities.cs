using System.ComponentModel.DataAnnotations;

namespace ClinicManagementSystem.Models;

/// <summary>Audit trail of every status change / reschedule of an appointment.</summary>
public class AppointmentHistory
{
    public int AppointmentHistoryId { get; set; }

    public int AppointmentId { get; set; }
    public Appointment? Appointment { get; set; }

    /// <summary>Null when the appointment was just created.</summary>
    public AppointmentStatus? FromStatus { get; set; }
    public AppointmentStatus ToStatus { get; set; }

    [Required, StringLength(40)]
    public string Action { get; set; } = string.Empty; // Created, Approved, Rejected, Rescheduled, Cancelled, Completed

    [StringLength(500)]
    public string? Notes { get; set; }

    [StringLength(120)]
    public string ChangedBy { get; set; } = string.Empty;

    public DateTime ChangedAt { get; set; } = DateTime.Now;
}

/// <summary>System-wide activity feed shown on the administrator dashboard.</summary>
public class ActivityLog
{
    public int ActivityLogId { get; set; }

    [Required, StringLength(60)]
    public string Action { get; set; } = string.Empty;

    [Required, StringLength(300)]
    public string Description { get; set; } = string.Empty;

    [StringLength(120)]
    public string UserName { get; set; } = string.Empty;

    [StringLength(40)]
    public string? EntityType { get; set; }

    public int? EntityId { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.Now;
}

/// <summary>Messages submitted through the public Contact page.</summary>
public class ContactMessage
{
    public int ContactMessageId { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(150)]
    public string Subject { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string Message { get; set; } = string.Empty;

    public DateTime SubmittedAt { get; set; } = DateTime.Now;

    public bool IsRead { get; set; }
}
