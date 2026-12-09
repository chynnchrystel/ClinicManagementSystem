using System.ComponentModel.DataAnnotations;
using ClinicManagementSystem.Models;

namespace ClinicManagementSystem.ViewModels;

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, RegularExpression("^(Clinical|Admin|Patient)$", ErrorMessage = "Choose a valid sign-in role.")]
    public string SelectedRole { get; set; } = "Clinical";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    // Letters (including accented ones such as ñ), spaces, apostrophes, periods and hyphens only.
    // Written with explicit ranges instead of \p{L} so the browser-side check works too.
    private const string NamePattern = @"^[A-Za-zÀ-ÖØ-öø-ÿ][A-Za-zÀ-ÖØ-öø-ÿ .'\-]*$";

    [Required(ErrorMessage = "First name is required.")]
    [StringLength(60, ErrorMessage = "First name can be at most {1} characters.")]
    [RegularExpression(NamePattern, ErrorMessage = "First name can only contain letters, spaces, hyphens and apostrophes.")]
    [Display(Name = "First Name")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Last name is required.")]
    [StringLength(60, ErrorMessage = "Last name can be at most {1} characters.")]
    [RegularExpression(NamePattern, ErrorMessage = "Last name can only contain letters, spaces, hyphens and apostrophes.")]
    [Display(Name = "Last Name")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email address is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(120, ErrorMessage = "Email can be at most {1} characters.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Date of birth is required.")]
    [DataType(DataType.Date)]
    [Display(Name = "Date of Birth")]
    public DateTime? DateOfBirth { get; set; }

    [Required(ErrorMessage = "Please select your gender.")]
    public Gender? Gender { get; set; }

    [Required(ErrorMessage = "Contact number is required.")]
    [Phone(ErrorMessage = "Enter a valid contact number.")]
    [StringLength(20, ErrorMessage = "Contact number can be at most {1} characters.")]
    [Display(Name = "Contact Number")]
    public string ContactNumber { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must contain at least {2} characters.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm your password.")]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm Password")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ForgotPasswordViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;
}

public class ResetPasswordViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter a new password.")]
    [MinLength(8, ErrorMessage = "New password must contain at least 8 characters.")]
    [DataType(DataType.Password), Display(Name = "New Password")]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Display(Name = "Confirm Password")]
    [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class ChangePasswordViewModel 
{
    [Required, DataType(DataType.Password), Display(Name = "Current Password")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 8), DataType(DataType.Password), Display(Name = "New Password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Display(Name = "Confirm New Password")]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

/// <summary>Shown on the confirmation page when no e-mail service is configured (development only).</summary>
public class ForgotPasswordConfirmationViewModel
{
    public string? DevelopmentResetLink { get; set; }
}
