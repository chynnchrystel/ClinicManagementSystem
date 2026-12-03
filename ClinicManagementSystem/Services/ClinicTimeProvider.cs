namespace ClinicManagementSystem.Services;

/// <summary>
/// The single clock of the application. "Local" time means the CLINIC's time zone (setting
/// <c>Clinic:TimeZone</c>, e.g. "Asia/Manila"), not the server's, so bookings, "today" and
/// "in the past" checks stay correct when the app is hosted on a server that runs in UTC.
/// Code should read the time through <see cref="TimeProvider.GetLocalNow"/> instead of DateTime.Now.
/// </summary>
public sealed class ClinicTimeProvider : TimeProvider
{
    private readonly TimeZoneInfo _zone;

    public ClinicTimeProvider(TimeZoneInfo zone) => _zone = zone;

    public override TimeZoneInfo LocalTimeZone => _zone;

    /// <summary>Uses Clinic:TimeZone when set (IANA or Windows id); otherwise the server's time zone.</summary>
    public static ClinicTimeProvider FromConfiguration(IConfiguration config, ILogger? logger = null)
    {
        var id = config["Clinic:TimeZone"];
        if (string.IsNullOrWhiteSpace(id)) return new ClinicTimeProvider(TimeZoneInfo.Local);
        try
        {
            return new ClinicTimeProvider(TimeZoneInfo.FindSystemTimeZoneById(id));
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            logger?.LogWarning("Unknown Clinic:TimeZone '{TimeZone}'; using the server time zone.", id);
            return new ClinicTimeProvider(TimeZoneInfo.Local);
        }
    }
}

/// <summary>Shortcuts so callers read the clinic's date and time the same way everywhere.</summary>
public static class ClinicClockExtensions
{
    public static DateTime Now(this TimeProvider clock) => clock.GetLocalNow().DateTime;
    public static DateTime Today(this TimeProvider clock) => clock.GetLocalNow().Date;

    /// <summary>The clinic's date for view-model validation (IValidatableObject has no constructor injection).</summary>
    public static DateTime ClinicToday(this System.ComponentModel.DataAnnotations.ValidationContext context) =>
        (context.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System).Today();
}
