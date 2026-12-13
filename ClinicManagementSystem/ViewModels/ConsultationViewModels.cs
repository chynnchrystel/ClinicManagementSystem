using System.ComponentModel.DataAnnotations;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;

namespace ClinicManagementSystem.ViewModels;

public class ConsultationFormViewModel : IValidatableObject
{
    public int ConsultationId { get; set; }
    public int AppointmentId { get; set; }

    // Read-only context shown on the form
    public string? PatientName { get; set; }
    public int PatientId { get; set; }
    public string? DoctorName { get; set; }
    public DateTime AppointmentDate { get; set; }
    public TimeSpan AppointmentTime { get; set; }
    public string? ReasonForVisit { get; set; }

    /// <summary>Started before the appointment date ("Start consultation early"). Re-checked by the server.</summary>
    public bool Early { get; set; }

    [Required, DataType(DataType.Date), Display(Name = "Consultation Date")]
    public DateTime? ConsultationDate { get; set; } // pre-filled by the controller from the clinic clock

    [Required, StringLength(1000)]
    public string Diagnosis { get; set; } = string.Empty;

    [StringLength(4000), Display(Name = "Treatment Notes")]
    public string? TreatmentNotes { get; set; }

    [StringLength(2000), Display(Name = "Prescription Notes")]
    public string? PrescriptionNotes { get; set; }

    [DataType(DataType.Date), Display(Name = "Follow-up Date")]
    public DateTime? FollowUpDate { get; set; }

    [Display(Name = "Consultation Status")]
    public ConsultationStatus Status { get; set; } = ConsultationStatus.Draft;

    [StringLength(2000), Display(Name = "Summary for Patient")]
    public string? PatientSummary { get; set; }

    [Display(Name = "Release summary to patient")]
    public bool IsReleasedToPatient { get; set; }

    [Display(Name = "Mark appointment as Completed")]
    public bool CompleteAppointment { get; set; } = true;

    public bool AppointmentAlreadyCompleted { get; set; }

    /// <summary>
    /// The saved record is Finalized: clinical fields are read-only (the server ignores them);
    /// only the patient summary and its release can still change.
    /// </summary>
    public bool IsLocked { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FollowUpDate.HasValue && ConsultationDate.HasValue && FollowUpDate.Value.Date <= ConsultationDate.Value.Date)
            yield return new ValidationResult("Follow-up date must be after the consultation date.", new[] { nameof(FollowUpDate) });
        if (ConsultationDate > validationContext.ClinicToday())
            yield return new ValidationResult("Consultation date cannot be in the future.", new[] { nameof(ConsultationDate) });
        if (IsReleasedToPatient && string.IsNullOrWhiteSpace(PatientSummary))
            yield return new ValidationResult("Write a patient summary before releasing it.", new[] { nameof(PatientSummary) });
    }
}

public class ConsultationListViewModel
{
    public PaginatedList<ConsultationRecord> Records { get; set; } = null!;
    public string? Search { get; set; }
    public ConsultationStatus? Status { get; set; }
    public bool IsDoctor { get; set; }
}

public class PatientHistoryViewModel
{
    public Patient Patient { get; set; } = null!;
    public List<ConsultationRecord> Records { get; set; } = new();
}
