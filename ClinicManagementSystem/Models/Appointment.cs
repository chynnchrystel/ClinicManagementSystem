using System.ComponentModel.DataAnnotations;

namespace ClinicManagementSystem.Models;

public class Appointment
{
    [Display(Name = "Appointment ID")]
    public int AppointmentId { get; set; }

    [Display(Name = "Patient")]
    public int PatientId { get; set; }
    public Patient? Patient { get; set; }

    [Display(Name = "Doctor")]
    public int DoctorId { get; set; }
    public Doctor? Doctor { get; set; }

    [DataType(DataType.Date), Display(Name = "Appointment Date")]
    public DateTime AppointmentDate { get; set; }

    [DataType(DataType.Time), Display(Name = "Appointment Time")]
    public TimeSpan AppointmentTime { get; set; }

    [Required, StringLength(500), Display(Name = "Reason for Visit")]
    public string ReasonForVisit { get; set; } = string.Empty;

    [Display(Name = "Status")]
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;

    [Display(Name = "Created Date")]
    public DateTime CreatedDate { get; set; } = DateTime.Now;

    public DateTime? UpdatedDate { get; set; }

    [StringLength(500)]
    public string? Remarks { get; set; }

    public ConsultationRecord? ConsultationRecord { get; set; }
    public ICollection<AppointmentHistory> History { get; set; } = new List<AppointmentHistory>();

    /// <summary>Combined date + time, handy for sorting and display.</summary>
    public DateTime ScheduledAt => AppointmentDate.Date + AppointmentTime;
}
