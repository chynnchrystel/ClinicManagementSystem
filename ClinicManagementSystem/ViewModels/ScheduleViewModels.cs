using System.ComponentModel.DataAnnotations;
using ClinicManagementSystem.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ClinicManagementSystem.ViewModels;

public class ScheduleFormViewModel
{
    public int ScheduleId { get; set; }

    [Required(ErrorMessage = "Please select a doctor."), Display(Name = "Doctor")]
    public int? DoctorId { get; set; }

    [Required, Display(Name = "Available Day")]
    public DayOfWeek? AvailableDay { get; set; }

    [Required, DataType(DataType.Time), Display(Name = "Start Time")]
    public TimeSpan? StartTime { get; set; }

    [Required, DataType(DataType.Time), Display(Name = "End Time")]
    public TimeSpan? EndTime { get; set; }

    [Range(15, 60, ErrorMessage = "Slot length must be between 15 and 60 minutes."), Display(Name = "Slot Length (minutes)")]
    public int SlotDurationMinutes { get; set; } = 30;

    [Display(Name = "Schedule Status")]
    public RecordStatus Status { get; set; } = RecordStatus.Active;

    /// <summary>Doctors only see themselves; admins choose any doctor.</summary>
    public bool CanChooseDoctor { get; set; }
    public string? DoctorName { get; set; }
    public IEnumerable<SelectListItem> Doctors { get; set; } = Enumerable.Empty<SelectListItem>();
}

public class WeeklyScheduleViewModel
{
    public int? SelectedDoctorId { get; set; }
    public IEnumerable<SelectListItem> Doctors { get; set; } = Enumerable.Empty<SelectListItem>();
    public List<DoctorSchedule> Schedules { get; set; } = new();
    public bool CanManage { get; set; }
    public bool CanChooseDoctor { get; set; }

    public static readonly DayOfWeek[] WeekOrder =
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    };
}
