using ClinicManagementSystem.Tests.Config;

namespace ClinicManagementSystem.Tests.TestData;

/// <summary>The role tab chosen on the login page.</summary>
public enum LoginRole
{
    Clinical, // doctors and receptionists
    Admin,
    Patient
}

public sealed record Account(string Email, LoginRole Tab, string FullName)
{
    public string Password => TestSettings.Current.DemoPassword;
}

/// <summary>The demo accounts created by the app's seeder (Data/DbInitializer.cs).</summary>
public static class Accounts
{
    public static readonly Account Admin = new("admin@clinic.local", LoginRole.Admin, "System Administrator");
    public static readonly Account Receptionist = new("reception@clinic.local", LoginRole.Clinical, "Rachel Reyes");
    public static readonly Account DrSantos = new("dr.santos@clinic.local", LoginRole.Clinical, "Elena Santos");  // General Medicine
    public static readonly Account DrCruz = new("dr.cruz@clinic.local", LoginRole.Clinical, "Marco Cruz");        // Pediatrics
    public static readonly Account PatientMiguel = new("patient@clinic.local", LoginRole.Patient, "Miguel Torres");
    public static readonly Account PatientAna = new("ana.reyes@clinic.local", LoginRole.Patient, "Ana Reyes");
}
