using ClinicManagementSystem.Tests.Config;

namespace ClinicManagementSystem.Tests.TestData;

/// <summary>
/// Dates used by the tests, all worked out from the frozen clinic clock (TestSettings.ClinicNow,
/// Tuesday 8 January 2030, 07:00 by default). Seeded doctors work Mon–Fri 9:00–12:00 and
/// 13:00–17:00 (no afternoon on Wednesday), 30-minute slots.
/// </summary>
public static class ClinicDates
{
    public static DateTime Now => TestSettings.Current.ClinicNow;
    public static DateTime Today => Now.Date;
    public static DateTime Yesterday => Today.AddDays(-1);

    /// <summary>The first given weekday strictly after today.</summary>
    public static DateTime Next(DayOfWeek day)
    {
        var d = Today.AddDays(1);
        while (d.DayOfWeek != day) d = d.AddDays(1);
        return d;
    }

    /// <summary>The first Monday–Friday strictly after today.</summary>
    public static DateTime NextWeekday()
    {
        var d = Today.AddDays(1);
        while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) d = d.AddDays(1);
        return d;
    }

    /// <summary>The last day a booking is allowed (today + 6 months).</summary>
    public static DateTime BookingLimit => Today.AddMonths(6);

    /// <summary>Format used by &lt;input type="date"&gt;.</summary>
    public static string Iso(this DateTime date) => date.ToString("yyyy-MM-dd");
}
