using System.ComponentModel.DataAnnotations;
using ClinicManagementSystem.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ClinicManagementSystem.ViewModels;

public class DoctorFormViewModel
{
    public int DoctorId { get; set; }

    [Required, StringLength(60), Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60), Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [Required, RegularExpression(@"^\d{1,11}$", ErrorMessage = "Contact number must contain numbers only and be at most 11 digits."), Display(Name = "Contact Number")]
    public string ContactNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a specialization."), Display(Name = "Specialization")]
    public int? SpecializationId { get; set; }

    [StringLength(1000), Display(Name = "Professional Description")]
    public string? ProfessionalDescription { get; set; }

    [Required, StringLength(40), Display(Name = "License Number")]
    [RegularExpression(@"^[A-Za-z0-9\-]+$", ErrorMessage = "Letters, digits and dashes only.")]
    public string LicenseNumber { get; set; } = string.Empty;

    [Display(Name = "Availability Status")]
    public AvailabilityStatus AvailabilityStatus { get; set; } = AvailabilityStatus.Available;

    [Display(Name = "Profile Image")]
    public IFormFile? ProfileImage { get; set; }

    public string? ExistingImagePath { get; set; }

    [Display(Name = "Remove current image")]
    public bool RemoveImage { get; set; }

    // Optional login account creation (Create only).
    [Display(Name = "Create a login account for this doctor")]
    public bool CreateAccount { get; set; }

    [StringLength(100, MinimumLength = 8), DataType(DataType.Password), Display(Name = "Initial Password")]
    public string? InitialPassword { get; set; }

    public bool HasAccount { get; set; }

    public IEnumerable<SelectListItem> Specializations { get; set; } = Enumerable.Empty<SelectListItem>();
}

public class DoctorListViewModel
{
    public PaginatedList<Doctor> Doctors { get; set; } = null!;
    public string? Search { get; set; }
    public int? SpecializationId { get; set; }
    public AvailabilityStatus? Availability { get; set; }
    public IEnumerable<SelectListItem> Specializations { get; set; } = Enumerable.Empty<SelectListItem>();
    public bool CanManage { get; set; }
}

public class DoctorDetailsViewModel
{
    public Doctor Doctor { get; set; } = null!;
    public List<DoctorSchedule> Schedules { get; set; } = new();
    public int UpcomingAppointments { get; set; }
    public int CompletedAppointments { get; set; }
    public bool CanManage { get; set; }
    public bool CanBook { get; set; }
}
