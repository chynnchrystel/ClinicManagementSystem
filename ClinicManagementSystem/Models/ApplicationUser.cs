using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace ClinicManagementSystem.Models;

/// <summary>
/// Identity user (table AspNetUsers). Passwords are hashed by ASP.NET Core Identity;
/// no custom password storage exists anywhere in the system.
/// </summary>
public class ApplicationUser : IdentityUser
{
    [Required, StringLength(60)]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string LastName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>Administrators can disable an account without deleting it.</summary>
    public bool IsActive { get; set; } = true;

    public string FullName => $"{FirstName} {LastName}";

    /// <summary>
    /// Lockout end used to block a deactivated account "for good". Not DateTimeOffset.MaxValue: MySQL's
    /// datetime column has no fractions of a second, so MaxValue (…23:59:59.9999999) rounds up to year
    /// 10000 and the save fails with "datetime field overflow".
    /// </summary>
    public static readonly DateTimeOffset LockedIndefinitely = new(2999, 12, 31, 0, 0, 0, TimeSpan.Zero);
}
