using System.ComponentModel.DataAnnotations;
using ClinicManagementSystem.Models;

namespace ClinicManagementSystem.ViewModels;

public class UserListItemViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool IsLockedOut { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? LinkedProfile { get; set; }
}

public class UserListViewModel
{
    public List<UserListItemViewModel> Users { get; set; } = new();
    public string? Search { get; set; }
    public string? Role { get; set; }
}

public class ReceptionistListViewModel
{
    public PaginatedList<ApplicationUser> Receptionists { get; set; } = null!;
    public string? Search { get; set; }
    public RecordStatus? Status { get; set; }
}

public class UserCreateViewModel
{
    [Required, StringLength(60), Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60), Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = Roles.Receptionist;

    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Display(Name = "Confirm Password")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    /// <summary>True on the "Register Receptionist" page: the role is fixed to Receptionist (set by the server, never trusted from the form).</summary>
    public bool IsReceptionistForm { get; set; }
}

public class UserEditViewModel
{
    public string Id { get; set; } = string.Empty;

    [Required, StringLength(60), Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60), Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = string.Empty;

    [Display(Name = "Account active")]
    public bool IsActive { get; set; } = true;

    [StringLength(100, MinimumLength = 8), DataType(DataType.Password), Display(Name = "Reset Password (optional)")]
    public string? NewPassword { get; set; }

    public bool IsSelf { get; set; }
}

public class ContactViewModel
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(150, MinimumLength = 3)]
    public string Subject { get; set; } = string.Empty;

    [Required, StringLength(2000, MinimumLength = 10)]
    public string Message { get; set; } = string.Empty;
}

/// <summary>A question typed into the chat assistant.</summary>
public class AssistantRequest
{
    [Required, StringLength(500)]
    public string Message { get; set; } = string.Empty;
}
