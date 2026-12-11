using System.ComponentModel.DataAnnotations;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ClinicManagementSystem.ViewModels;

public class AppointmentCreateViewModel : IValidatableObject
{
    /// <summary>Staff choose the patient; for patients it is resolved from their login (never posted).</summary>
    [Display(Name = "Patient")]
    public int? PatientId { get; set; }

    [Display(Name = "Specialization")]
    public int? SpecializationId { get; set; }

    [Required(ErrorMessage = "Please select a doctor."), Display(Name = "Doctor")]
    public int? DoctorId { get; set; }

    [Required, DataType(DataType.Date), Display(Name = "Appointment Date")]
    public DateTime? AppointmentDate { get; set; }

    [Required(ErrorMessage = "Please choose an available time slot."), Display(Name = "Appointment Time")]
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Invalid time.")]
    public string? AppointmentTime { get; set; }

    [Required, StringLength(500, MinimumLength = 5), Display(Name = "Reason for Visit")]
    public string ReasonForVisit { get; set; } = string.Empty;

    public bool IsStaff { get; set; }
    public string? PatientName { get; set; }
    public IEnumerable<SelectListItem> Patients { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> Specializations { get; set; } = Enumerable.Empty<SelectListItem>();
    public IEnumerable<SelectListItem> Doctors { get; set; } = Enumerable.Empty<SelectListItem>();

    /// <summary>
    /// Converts the "HH:mm" slot value. A method (not a property) on purpose: MVC model validation
    /// reads every property, so a property would throw while AppointmentTime is still empty.
    /// Call only after ModelState.IsValid.
    /// </summary>
    public TimeSpan GetAppointmentTime() => TimeSpan.Parse(AppointmentTime!);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (AppointmentDate.HasValue && AppointmentDate.Value.Date < validationContext.ClinicToday())
            yield return new ValidationResult("Appointment date cannot be in the past.", new[] { nameof(AppointmentDate) });
    }
}

public class AppointmentFilterViewModel
{
    public string? Search { get; set; }
    public AppointmentStatus? Status { get; set; }
    public int? DoctorId { get; set; }
    [DataType(DataType.Date)] public DateTime? DateFrom { get; set; }
    [DataType(DataType.Date)] public DateTime? DateTo { get; set; }
    public int Page { get; set; } = 1;
    /// <summary>"upcoming" (default), "past" or "all".</summary>
    public string? When { get; set; }
}

public class AppointmentListViewModel
{
    public PaginatedList<Appointment> Appointments { get; set; } = null!;
    public AppointmentFilterViewModel Filter { get; set; } = new();
    public IEnumerable<SelectListItem> Doctors { get; set; } = Enumerable.Empty<SelectListItem>();
    public Dictionary<AppointmentStatus, int> StatusCounts { get; set; } = new();
    public string Role { get; set; } = string.Empty;
    public DateTime Now { get; set; }
}

public class AppointmentDetailsViewModel
{
    public Appointment Appointment { get; set; } = null!;
    public List<AppointmentHistory> History { get; set; } = new();
    public bool CanApprove { get; set; }
    public bool CanReject { get; set; }
    public bool CanReschedule { get; set; }
    public bool CanCancel { get; set; }
    /// <summary>Doctor on an overdue visit: may propose a new time, which goes to the front desk as a Pending request.</summary>
    public bool CanRequestReschedule { get; set; }
    /// <summary>Staff or the doctor, on a confirmed visit whose time passed: close it as a no-show.</summary>
    public bool CanMarkNoShow { get; set; }
    /// <summary>Patient: the doctor proposed a new time that waits for this patient's accept/decline.</summary>
    public bool CanAnswerNewTime { get; set; }
    public bool CanComplete { get; set; }
    public bool CanRecordConsultation { get; set; }
    public bool CanStartConsultationEarly { get; set; }
    public bool CanViewPatient { get; set; }
    public int? ConsultationId { get; set; }

    // Used by the "What happens next" panel
    public DateTime Now { get; set; }
    public bool IsStaff { get; set; }
    public bool IsDoctor { get; set; }
    public bool IsPatient { get; set; }
    public bool SummaryReleased { get; set; }
    /// <summary>Pending request whose time passed before it was approved (see AppointmentStatusRules.IsOverdue).</summary>
    public bool IsOverdue { get; set; }
    /// <summary>Confirmed visit whose time passed without being completed (see AppointmentStatusRules.IsConsultationOverdue).</summary>
    public bool IsConsultationOverdue { get; set; }
    /// <summary>The patient record is Inactive: the visit can be closed (cancel / no-show / complete) but not moved or approved.</summary>
    public bool PatientInactive { get; set; }
}

public class RescheduleViewModel : IValidatableObject
{
    public int AppointmentId { get; set; }
    public int DoctorId { get; set; }
    public string? PatientName { get; set; }
    public string? DoctorName { get; set; }
    public DateTime CurrentDate { get; set; }
    public TimeSpan CurrentTime { get; set; }
    /// <summary>Doctor proposing a new time (becomes a Pending request) rather than staff rescheduling directly.</summary>
    public bool IsDoctorRequest { get; set; }

    [Required, DataType(DataType.Date), Display(Name = "New Date")]
    public DateTime? NewDate { get; set; }

    [Required(ErrorMessage = "Please choose an available time slot."), Display(Name = "New Time")]
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Invalid time.")]
    public string? NewTime { get; set; }

    [StringLength(500)]
    public string? Remarks { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (NewDate.HasValue && NewDate.Value.Date < validationContext.ClinicToday())
            yield return new ValidationResult("The new date cannot be in the past.", new[] { nameof(NewDate) });
    }
}

/// <summary>Body of the AJAX status-update endpoint.</summary>
public class StatusUpdateRequest
{
    public int Id { get; set; }
    [Required] public string Action { get; set; } = string.Empty; // approve | reject | cancel | complete
    [StringLength(500)] public string? Remarks { get; set; }
}

public record CalendarEvent(int Id, string Title, string Date, string Time, string Status, string Color, string Url);
