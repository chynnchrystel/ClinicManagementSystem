using System.ComponentModel.DataAnnotations;

namespace ClinicManagementSystem.Models;

/// <summary>Role names used by ASP.NET Core Identity and [Authorize(Roles = ...)].</summary>
public static class Roles
{
    public const string Administrator = "Administrator";
    public const string Receptionist = "Receptionist";
    public const string Doctor = "Doctor";
    public const string Patient = "Patient";

    // Convenience combinations for [Authorize(Roles = ...)]
    public const string Staff = Administrator + "," + Receptionist;
    public const string AdminOrDoctor = Administrator + "," + Doctor;
    public const string Clinical = Administrator + "," + Receptionist + "," + Doctor;

    public static readonly string[] All = { Administrator, Receptionist, Doctor, Patient };
}

public enum Gender
{
    Male = 1,
    Female = 2,
    Other = 3,
    [Display(Name = "Prefer not to say")] PreferNotToSay = 4
}

/// <summary>Generic Active/Inactive status used by patients, specializations and schedules.</summary>
public enum RecordStatus
{
    Active = 1,
    Inactive = 0
}

public enum AvailabilityStatus
{
    Available = 1,
    [Display(Name = "On Leave")] OnLeave = 2,
    Unavailable = 3
}

public enum AppointmentStatus
{
    Pending = 1,
    Approved = 2,
    Rescheduled = 3,
    Completed = 4,
    Cancelled = 5
}

public enum ConsultationStatus
{
    Draft = 1,
    Finalized = 2
}
