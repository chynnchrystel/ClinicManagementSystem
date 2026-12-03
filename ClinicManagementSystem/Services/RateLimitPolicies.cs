namespace ClinicManagementSystem.Services;

/// <summary>Names of the rate-limit policies registered in Program.cs and used with [EnableRateLimiting].</summary>
public static class RateLimitPolicies
{
    /// <summary>Public contact form: 5 messages per 10 minutes per IP address.</summary>
    public const string ContactForm = "contact-form";
}
