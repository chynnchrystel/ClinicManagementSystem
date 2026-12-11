using ClinicManagementSystem.Data;
using ClinicManagementSystem.Tests.Config;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ClinicManagementSystem.Tests.Core;

/// <summary>
/// Runs the real Paayo Clinic web application on a free local port so a browser can reach it.
/// Everything is the production code (controllers, views, Identity, anti-forgery, business rules);
/// only two things are swapped for the test:
///   * the database: MySQL → a private in-memory SQLite database seeded with the demo data;
///   * the clock: frozen at TestSettings.ClinicNow.
/// Every test gets its own host, so no test can see data changed by another.
/// </summary>
public sealed class ClinicAppHost : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public FixedClinicClock Clock { get; } = new(TestSettings.Current.ClinicNow);

    /// <summary>The address the app listens on, e.g. http://127.0.0.1:53124.</summary>
    public string BaseUrl { get; private set; } = string.Empty;

    public ClinicAppHost()
    {
        UseKestrel(0); // 0 = any free port
        // Dates and times on the pages ("Wednesday, January 9, 2030", "9:00 AM") use US formatting on every machine.
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = new System.Globalization.CultureInfo("en-US");
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = new System.Globalization.CultureInfo("en-US");
    }

    /// <summary>Starts the app (migrations + seeding run on startup) and returns its address.</summary>
    public string Start()
    {
        StartServer();
        var addresses = Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
        BaseUrl = addresses.First().Replace("[::]", "127.0.0.1").Replace("localhost", "127.0.0.1").TrimEnd('/');
        return BaseUrl;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();
        builder.UseEnvironment("Testing"); // Program.cs skips MySQL and HTTPS redirection in this environment
        builder.UseSetting("Seed:DemoPassword", TestSettings.Current.DemoPassword);
        builder.UseSetting("Seed:DemoData", "true");
        builder.UseSetting("Clinic:TimeZone", "");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "Warning");
        builder.ConfigureServices(services =>
        {
            services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    /// <summary>Runs code against the app's database (to arrange test data or check what was saved).</summary>
    public async Task<T> WithDbAsync<T>(Func<ApplicationDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    public Task WithDbAsync(Func<ApplicationDbContext, Task> action) =>
        WithDbAsync(async db => { await action(db); return true; });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _connection.Dispose();
    }
}
