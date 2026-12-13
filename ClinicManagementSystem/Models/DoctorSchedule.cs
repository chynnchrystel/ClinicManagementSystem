using System.ComponentModel.DataAnnotations;

namespace ClinicManagementSystem.Models;

/// <summary>A weekly recurring availability block, e.g. Monday 09:00–12:00 in 30-minute slots.</summary>
public class DoctorSchedule
{
    [Display(Name = "Schedule ID")]
    public int ScheduleId { get; set; }

    [Display(Name = "Doctor")]
    public int DoctorId { get; set; }
    public Doctor? Doctor { get; set; }

    [Display(Name = "Available Day")]
    public DayOfWeek AvailableDay { get; set; }

    [DataType(DataType.Time), Display(Name = "Start Time")]
    public TimeSpan StartTime { get; set; }

    [DataType(DataType.Time), Display(Name = "End Time")]
    public TimeSpan EndTime { get; set; }

    [Range(15, 60, ErrorMessage = "Slot length must be between 15 and 60 minutes."), Display(Name = "Slot Length (minutes)")]
    public int SlotDurationMinutes { get; set; } = 30;

    [Display(Name = "Schedule Status")]
    public RecordStatus Status { get; set; } = RecordStatus.Active;
}
