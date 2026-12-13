namespace ClinicManagementSystem.Tests.Pages;

/// <summary>"/" – each role gets its own dashboard (staff overview, doctor day view, patient home).</summary>
public sealed class DashboardPage : BasePage
{
    public DashboardPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public Task OpenAsync() => GotoAsync("/");

    /// <summary>Waits until the browser is on the dashboard after signing in.</summary>
    public async Task WaitUntilLoadedAsync()
    {
        await Assertions.Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex($"^{System.Text.RegularExpressions.Regex.Escape(BaseUrl)}/?(Dashboard)?$"));
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    /// <summary>The signed-in user's name in the top bar account menu.</summary>
    public ILocator SignedInUser(string fullName) => Page.Locator("header, nav, .topbar").GetByText(fullName).First;
}
