using System.ComponentModel.DataAnnotations;

namespace ClinicManagementSystem.Models;

public class Specialization
{
    [Display(Name = "Specialization ID")]
    public int SpecializationId { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Specialization Name")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    public RecordStatus Status { get; set; } = RecordStatus.Active;

    public ICollection<Doctor> Doctors { get; set; } = new List<Doctor>();
}
