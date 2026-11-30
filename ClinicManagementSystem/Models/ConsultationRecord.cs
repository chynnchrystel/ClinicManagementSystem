using System.ComponentModel.DataAnnotations;

namespace ClinicManagementSystem.Models;

public class ConsultationRecord
{
    [Display(Name = "Consultation ID")]
    public int ConsultationId { get; set; }

    [Display(Name = "Appointment")]
    public int AppointmentId { get; set; }
    public Appointment? Appointment { get; set; }

    public int PatientId { get; set; }
    public Patient? Patient { get; set; }

    public int DoctorId { get; set; }
    public Doctor? Doctor { get; set; }

    [DataType(DataType.Date), Display(Name = "Consultation Date")]
    public DateTime ConsultationDate { get; set; } = DateTime.Today;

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

    /// <summary>Plain-language summary written by the doctor for the patient.</summary>
    [StringLength(2000), Display(Name = "Patient Summary")]
    public string? PatientSummary { get; set; }

    /// <summary>Patients can only see <see cref="PatientSummary"/> once the doctor releases it.</summary>
    [Display(Name = "Released to Patient")]
    public bool IsReleasedToPatient { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.Now;
    public DateTime? UpdatedDate { get; set; }
}
