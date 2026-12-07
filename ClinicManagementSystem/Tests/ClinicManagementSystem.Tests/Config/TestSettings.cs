using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace ClinicManagementSystem.Tests.Config;

/// <summary>
/// Settings for the test run, read from appsettings.test.json. Any value can be overridden with an
/// environment variable, e.g. <c>TestSettings__DefaultTimeoutMs=30000</c>.
/// Browser options (which browser, headless, slow-mo) live in test.runsettings.
/// </summary>
public sealed class TestSettings
{
    private static readonly Lazy<TestSettings> Lazy = new(Load);
    public static TestSettings Current => Lazy.Value;

    /// <summary>The clinic's "now" during the tests. Frozen so date rules give the same result every run.</summary>
    public DateTime ClinicNow { get; init; }

    /// <summary>Password given to every seeded demo account in the test database.</summary>
    public string DemoPassword { get; init; } = "Test@12345";

    public int DefaultTimeoutMs { get; init; } = 15000;
    public bool TraceOnFailure { get; init; } = true;
    public bool ScreenshotOnFailure { get; init; } = true;
    public string ArtifactsDirectory { get; init; } = "TestResults/artifacts";

    private static TestSettings Load()
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.test.json", optional: false)
            .AddEnvironmentVariables()
            .Build()
            .GetSection("TestSettings");

        return new TestSettings
        {
            ClinicNow = DateTime.Parse(config["ClinicNow"] ?? "2030-01-08T07:00:00", CultureInfo.InvariantCulture),
            DemoPassword = config["DemoPassword"] ?? "Test@12345",
            DefaultTimeoutMs = int.Parse(config["DefaultTimeoutMs"] ?? "15000", CultureInfo.InvariantCulture),
            TraceOnFailure = bool.Parse(config["TraceOnFailure"] ?? "true"),
            ScreenshotOnFailure = bool.Parse(config["ScreenshotOnFailure"] ?? "true"),
            ArtifactsDirectory = config["ArtifactsDirectory"] ?? "TestResults/artifacts"
        };
    }
}
