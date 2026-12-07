namespace ClinicManagementSystem.Tests.Core;

/// <summary>
/// Replaces the app's clock with one frozen at a known moment (TestSettings.ClinicNow), so rules such as
/// "no bookings in the past", "at most 6 months ahead" and "overdue" behave the same on every run.
/// The clinic's local time zone is UTC, so the clinic's local time equals the configured value.
/// </summary>
public sealed class FixedClinicClock : TimeProvider
{
    private readonly DateTimeOffset _now;

    public FixedClinicClock(DateTime clinicNow) => _now = new DateTimeOffset(DateTime.SpecifyKind(clinicNow, DateTimeKind.Unspecified), TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
