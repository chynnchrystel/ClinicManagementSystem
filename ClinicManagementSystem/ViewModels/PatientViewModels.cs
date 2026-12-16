using System.ComponentModel.DataAnnotations;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;

namespace ClinicManagementSystem.ViewModels;

/// <summary>
/// Create/Edit form. Using a dedicated view model (instead of binding the entity) prevents
/// over-posting of fields such as UserId or RegistrationDate.
/// </summary>
public class PatientFormViewModel : IValidatableObject
{
    public int PatientId { get; set; }

    [Required, StringLength(60), Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60), Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    [Required, DataType(DataType.Date), Display(Name = "Date of Birth")]
    public DateTime? DateOfBirth { get; set; }

    [Required]
    public Gender? Gender { get; set; }

    [Required, RegularExpression(@"^\d{1,11}$", ErrorMessage = "Contact number must contain numbers only and be at most 11 digits.")]
    [Display(Name = "Contact Number")]
    public string ContactNumber { get; set; } = string.Empty;

    [EmailAddress, StringLength(120)]
    public string? Email { get; set; }

    [StringLength(250)]
    public string? Address { get; set; }

    [StringLength(120), Display(Name = "Emergency Contact Name")]
    public string? EmergencyContactName { get; set; }

    [RegularExpression(@"^\d{1,11}$", ErrorMessage = "Emergency contact number must contain numbers only and be at most 11 digits."), Display(Name = "Emergency Contact Number")]
    public string? EmergencyContactNumber { get; set; }

    [Display(Name = "Account Status")]
    public RecordStatus AccountStatus { get; set; } = RecordStatus.Active;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var today = validationContext.ClinicToday();
        if (DateOfBirth > today)
            yield return new ValidationResult("Date of birth cannot be in the future.", new[] { nameof(DateOfBirth) });
        if (DateOfBirth < today.AddYears(-120))
            yield return new ValidationResult("Please enter a valid date of birth.", new[] { nameof(DateOfBirth) });
    }

    public static PatientFormViewModel From(Patient p) => new()
    {
        PatientId = p.PatientId,
        FirstName = p.FirstName,
        LastName = p.LastName,
        DateOfBirth = p.DateOfBirth,
        Gender = p.Gender,
        ContactNumber = p.ContactNumber,
        Email = p.Email,
        Address = p.Address,
        EmergencyContactName = p.EmergencyContactName,
        EmergencyContactNumber = p.EmergencyContactNumber,
        AccountStatus = p.AccountStatus
    };

    public void ApplyTo(Patient p)
    {
        p.FirstName = FirstName.Trim();
        p.LastName = LastName.Trim();
        p.DateOfBirth = DateOfBirth!.Value.Date;
        p.Gender = Gender!.Value;
        p.ContactNumber = ContactNumber.Trim();
        p.Email = Email?.Trim();
        p.Address = Address?.Trim();
        p.EmergencyContactName = EmergencyContactName?.Trim();
        p.EmergencyContactNumber = EmergencyContactNumber?.Trim();
        p.AccountStatus = AccountStatus;
    }
}

/// <summary>Fields a patient may change about themselves.</summary>
public class PatientSelfProfileViewModel
{
    [Required, RegularExpression(@"^\d{1,11}$", ErrorMessage = "Contact number must contain numbers only and be at most 11 digits.")]
    [Display(Name = "Contact Number")]
    public string ContactNumber { get; set; } = string.Empty;

    [StringLength(250)]
    public string? Address { get; set; }

    [StringLength(120), Display(Name = "Emergency Contact Name")]
    public string? EmergencyContactName { get; set; }

    [RegularExpression(@"^\d{1,11}$", ErrorMessage = "Emergency contact number must contain numbers only and be at most 11 digits."), Display(Name = "Emergency Contact Number")]
    public string? EmergencyContactNumber { get; set; }
}

public class PatientListViewModel
{
    public PaginatedList<Patient> Patients { get; set; } = null!;
    public string? Search { get; set; }
    public RecordStatus? Status { get; set; }
    public Gender? Gender { get; set; }
}

public class PatientDetailsViewModel
{
    public Patient Patient { get; set; } = null!;
    public List<Appointment> Appointments { get; set; } = new();
    public int ConsultationCount { get; set; }
    public bool CanEdit { get; set; }
    public bool CanViewConsultations { get; set; }
}
