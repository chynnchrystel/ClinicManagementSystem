namespace ClinicManagementSystem.Tests.Utils;

public static class PageExtensions
{
    /// <summary>
    /// Runs an action that submits a form and waits until the browser has loaded the next page –
    /// also when the server answers with the same URL (a form redisplayed with errors).
    /// Playwright marks RunAndWaitForNavigationAsync obsolete in favour of WaitForURLAsync, but that
    /// cannot detect a reload of the same URL, which is exactly what a failed form post produces.
    /// </summary>
    public static async Task<IResponse?> RunAndWaitForPageLoadAsync(this IPage page, Func<Task> action)
    {
#pragma warning disable CS0612
        var response = await page.RunAndWaitForNavigationAsync(action);
#pragma warning restore CS0612
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        return response;
    }
}
