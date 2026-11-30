using System.ComponentModel.DataAnnotations;

namespace ClinicManagementSystem.Models;

public class Doctor
{
    [Display(Name = "Doctor ID")]
    public int DoctorId { get; set; }

    /// <summary>Linked Identity login (nullable: a profile may exist before an account is issued).</summary>
    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    [Required, StringLength(60), Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60), Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [Required, Phone, StringLength(20), Display(Name = "Contact Number")]
    public string ContactNumber { get; set; } = string.Empty;

    [Display(Name = "Specialization")]
    public int SpecializationId { get; set; }
    public Specialization? Specialization { get; set; }

    [StringLength(1000), Display(Name = "Professional Description")]
    public string? ProfessionalDescription { get; set; }

    [Required, StringLength(40), Display(Name = "License Number")]
    public string LicenseNumber { get; set; } = string.Empty;

    [Display(Name = "Availability Status")]
    public AvailabilityStatus AvailabilityStatus { get; set; } = AvailabilityStatus.Available;

    /// <summary>Relative web path under wwwroot/uploads/doctors, or null for the default avatar.</summary>
    [StringLength(260), Display(Name = "Profile Image")]
    public string? ProfileImagePath { get; set; }

    /// <summary>Soft-delete flag: doctors with appointment history are archived, not deleted.</summary>
    public bool IsArchived { get; set; }

    public ICollection<DoctorSchedule> Schedules { get; set; } = new List<DoctorSchedule>();
    public ICollection<Appointment> Appointments { get; set; } = new List<Appointment>();

    public string FullName => $"Dr. {FirstName} {LastName}";
}
