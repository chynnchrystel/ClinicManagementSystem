using System.Net;
using System.Text.RegularExpressions;
using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ClinicManagementSystem.Tests.Infrastructure;

/// <summary>
/// Boots the real application (all controllers, filters, Identity, anti-forgery) in memory.
/// Only the database is swapped: MySQL → SQLite in-memory, seeded with the same demo data.
/// </summary>
public class ClinicWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string Password = "Test@12345";
    public const string Admin = "admin@clinic.local";
    public const string Receptionist = "reception@clinic.local";
    public const string DoctorSantos = "dr.santos@clinic.local";
    public const string DoctorLim = "dr.lim@clinic.local";
    public const string PatientMiguel = "patient@clinic.local";
    public const string PatientAna = "ana.reyes@clinic.local";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();
        builder.UseEnvironment("Testing");
        builder.UseSetting("Seed:DemoPassword", Password);
        builder.UseSetting("Seed:DemoData", "true");
        builder.UseSetting("Clinic:TimeZone", "");          // app clock = test machine clock, so DateTime.Today in tests agrees
        builder.ConfigureServices(services =>
        {
            services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        });
    }

    public HttpClient CreateBrowserClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    /// <summary>Runs a query against the application's database.</summary>
    public async Task<T> WithDbAsync<T>(Func<ApplicationDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}

public static class HttpTestExtensions
{
    private static readonly Regex TokenRegex = new("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"", RegexOptions.Compiled);

    /// <summary>Loads a page and returns the anti-forgery token rendered in it.</summary>
    public static async Task<string> GetAntiForgeryTokenAsync(this HttpClient client, string url)
    {
        var html = await client.GetStringAsync(url);
        var match = TokenRegex.Match(html);
        if (!match.Success) throw new InvalidOperationException($"No anti-forgery token on {url}");
        return match.Groups[1].Value;
    }

    public static async Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password = ClinicWebApplicationFactory.Password)
    {
        var token = await client.GetAntiForgeryTokenAsync("/Account/Login");
        return await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email, ["Password"] = password, ["__RequestVerificationToken"] = token
        }));
    }

    /// <summary>POSTs a form with a fresh token taken from <paramref name="tokenPage"/>.</summary>
    public static async Task<HttpResponseMessage> PostFormAsync(this HttpClient client, string url, Dictionary<string, string> fields, string tokenPage = "/Dashboard")
    {
        fields["__RequestVerificationToken"] = await client.GetAntiForgeryTokenAsync(tokenPage);
        return await client.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    public static bool IsRedirectTo(this HttpResponseMessage response, string pathFragment) =>
        response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found &&
        response.Headers.Location?.OriginalString.Contains(pathFragment, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>The dashboard is the default route, so "redirect to dashboard" is a redirect to "/".</summary>
    public static bool IsRedirectToDashboard(this HttpResponseMessage response) =>
        response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found &&
        response.Headers.Location?.OriginalString is "/" or "/Dashboard";

    /// <summary>The next weekday (Mon–Fri) at least <paramref name="daysAhead"/> days from today.</summary>
    public static DateTime NextWeekday(int daysAhead)
    {
        var d = DateTime.Today.AddDays(daysAhead);
        while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) d = d.AddDays(1);
        return d;
    }
}
