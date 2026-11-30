using System.ComponentModel.DataAnnotations;

namespace ClinicManagementSystem.Models;

public class Patient
{
    [Display(Name = "Patient ID")]
    public int PatientId { get; set; }

    /// <summary>Linked Identity login when the patient self-registered (or was issued an account).</summary>
    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    [Required, StringLength(60), Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60), Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    [DataType(DataType.Date), Display(Name = "Date of Birth")]
    public DateTime DateOfBirth { get; set; }

    public Gender Gender { get; set; }

    [Required, Phone, StringLength(20), Display(Name = "Contact Number")]
    public string ContactNumber { get; set; } = string.Empty;

    [EmailAddress, StringLength(120)]
    public string? Email { get; set; }

    [StringLength(250)]
    public string? Address { get; set; }

    [StringLength(120), Display(Name = "Emergency Contact Name")]
    public string? EmergencyContactName { get; set; }

    [Phone, StringLength(20), Display(Name = "Emergency Contact Number")]
    public string? EmergencyContactNumber { get; set; }

    [Display(Name = "Registration Date")]
    public DateTime RegistrationDate { get; set; } = DateTime.Now;

    [Display(Name = "Account Status")]
    public RecordStatus AccountStatus { get; set; } = RecordStatus.Active;

    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();
    public ICollection<ConsultationRecord> ConsultationRecords { get; set; } = new List<ConsultationRecord>();

    public string FullName => $"{FirstName} {LastName}";

    public int Age
    {
        get
        {
            var today = DateTime.Today;
            var age = today.Year - DateOfBirth.Year;
            if (DateOfBirth.Date > today.AddYears(-age)) age--;
            return age;
        }
    }
}
