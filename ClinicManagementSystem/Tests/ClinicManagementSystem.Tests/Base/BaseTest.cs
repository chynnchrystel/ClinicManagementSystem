using ClinicManagementSystem.Tests.Config;
using ClinicManagementSystem.Tests.Core;
using ClinicManagementSystem.Tests.Pages;
using ClinicManagementSystem.Tests.TestData;
using ClinicManagementSystem.Tests.Utils;
using Microsoft.Playwright.NUnit;
using NUnit.Framework.Interfaces;

namespace ClinicManagementSystem.Tests.Base;

/// <summary>
/// Base class of every UI test.
///  * Playwright's <see cref="PageTest"/> gives each test a fresh browser context and page.
///  * Before each test a private copy of the app is started (<see cref="ClinicAppHost"/>) and the
///    browser clock is frozen at the same moment as the server clock.
///  * On failure a screenshot and a Playwright trace are saved and attached to the test result.
/// </summary>
public abstract class BaseTest : PageTest
{
    protected ClinicAppHost App { get; private set; } = null!;
    protected DbHelper Db { get; private set; } = null!;
    protected string BaseUrl => App.BaseUrl;

    private readonly List<IBrowserContext> _extraContexts = new();

    public override BrowserNewContextOptions ContextOptions() => new()
    {
        Locale = "en-US",
        TimezoneId = "UTC", // same zone as the frozen clinic clock
        ViewportSize = new ViewportSize { Width = 1366, Height = 900 }
    };

    [SetUp]
    public async Task StartAppAndBrowserAsync()
    {
        App = new ClinicAppHost();
        App.Start();
        Db = new DbHelper(App);
        await Db.ClearUpcomingAppointmentsAsync();
        await PrepareAsync(Context, Page);
    }

    [TearDown]
    public async Task SaveArtifactsAndStopAppAsync()
    {
        var failed = TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed;
        var settings = TestSettings.Current;
        var dir = Path.Combine(TestContext.CurrentContext.WorkDirectory, settings.ArtifactsDirectory);
        var name = string.Concat(TestContext.CurrentContext.Test.Name.Split(Path.GetInvalidFileNameChars()));

        try
        {
            if (failed && settings.ScreenshotOnFailure)
            {
                Directory.CreateDirectory(dir);
                var shot = Path.Combine(dir, name + ".png");
                await Page.ScreenshotAsync(new PageScreenshotOptions { Path = shot, FullPage = true });
                TestContext.AddTestAttachment(shot, "Screenshot at failure");
            }
            if (settings.TraceOnFailure)
            {
                string? trace = null;
                if (failed)
                {
                    Directory.CreateDirectory(dir);
                    trace = Path.Combine(dir, name + ".trace.zip");
                }
                await Context.Tracing.StopAsync(new TracingStopOptions { Path = trace });
                if (trace is not null)
                    TestContext.AddTestAttachment(trace, "Playwright trace (open with: pwsh bin/Debug/net10.0/playwright.ps1 show-trace <file>)");
            }
        }
        finally
        {
            foreach (var c in _extraContexts) await c.CloseAsync();
            _extraContexts.Clear();
            await App.DisposeAsync();
        }
    }

    /// <summary>
    /// A second, independent browser session (its own cookies), for tests where two users act at the
    /// same time, e.g. two patients competing for one slot.
    /// </summary>
    protected async Task<IPage> NewSessionAsync()
    {
        var context = await Browser.NewContextAsync(ContextOptions());
        _extraContexts.Add(context);
        var page = await context.NewPageAsync();
        await PrepareAsync(context, page, trace: false);
        return page;
    }

    /// <summary>Opens the login page in <paramref name="page"/> and signs in.</summary>
    protected async Task<DashboardPage> LoginAsAsync(Account account, IPage? page = null)
    {
        var login = new LoginPage(page ?? Page, BaseUrl);
        await login.OpenAsync();
        await login.LoginAsync(account.Email, account.Password, account.Tab);
        var dashboard = new DashboardPage(page ?? Page, BaseUrl);
        await dashboard.WaitUntilLoadedAsync();
        return dashboard;
    }

    private async Task PrepareAsync(IBrowserContext context, IPage page, bool trace = true)
    {
        context.SetDefaultTimeout(TestSettings.Current.DefaultTimeoutMs);
        // Freeze the browser's Date at the clinic's "now" (UTC) so page scripts agree with the server.
        await page.Clock.SetFixedTimeAsync(DateTime.SpecifyKind(TestSettings.Current.ClinicNow, DateTimeKind.Utc));
        if (trace && TestSettings.Current.TraceOnFailure)
            await context.Tracing.StartAsync(new TracingStartOptions { Screenshots = true, Snapshots = true, Sources = true });
    }
}
