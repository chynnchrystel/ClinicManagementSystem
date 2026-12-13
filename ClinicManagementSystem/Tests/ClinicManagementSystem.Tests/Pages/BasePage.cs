using ClinicManagementSystem.Tests.Utils;
namespace ClinicManagementSystem.Tests.Pages;

/// <summary>
/// Common parts of every page: navigation, the toast messages, the validation summary,
/// the shared confirmation dialog and the Access Denied page.
/// </summary>
public abstract class BasePage
{
    protected BasePage(IPage page, string baseUrl)
    {
        Page = page;
        BaseUrl = baseUrl;
    }

    public IPage Page { get; }
    protected string BaseUrl { get; }

    /// <summary>Toast notification(s) at the top right (server TempData toasts and AJAX toasts).</summary>
    public ILocator Toast => Page.Locator("#toastContainer .toast-body");

    /// <summary>Form-level errors shown by asp-validation-summary.</summary>
    public ILocator ValidationSummary => Page.Locator(".validation-summary-errors");

    /// <summary>The error message under one form field.</summary>
    public ILocator FieldError(string field) => Page.Locator($"span[data-valmsg-for='{field}']");

    public ILocator Heading => Page.Locator("h1").First;

    public ILocator AccessDeniedHeading => Page.GetByRole(AriaRole.Heading, new() { Name = "Access denied" });

    public async Task GotoAsync(string path)
    {
        await Page.GotoAsync(BaseUrl + path);
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    /// <summary>
    /// Answers the shared confirmation dialog (site.js / _ConfirmModal) with its OK button,
    /// optionally typing remarks first.
    /// </summary>
    public async Task ConfirmDialogAsync(string? remarks = null)
    {
        var modal = Page.Locator("#confirmModal");
        await Assertions.Expect(modal).ToBeVisibleAsync();
        if (remarks is not null) await Page.Locator("#confirmRemarks").FillAsync(remarks);
        await Page.Locator("#confirmModalOk").ClickAsync();
    }

    /// <summary>Clicks a button that submits a form through the confirmation dialog and waits for the next page.</summary>
    protected async Task ClickAndConfirmAsync(ILocator button, string? remarks = null)
    {
        await button.ClickAsync();
        await Page.RunAndWaitForPageLoadAsync(() => ConfirmDialogAsync(remarks));
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    /// <summary>
    /// Sends a POST the page does not offer a button for (with the page's own anti-forgery token),
    /// like a user crafting the request by hand. Used to prove the SERVER blocks forbidden actions.
    /// </summary>
    public async Task<IResponse?> PostFormAsync(string path, IDictionary<string, string> fields)
    {
        var response = await Page.RunAndWaitForPageLoadAsync(() => Page.EvaluateAsync(@"([action, fields]) => {
            const token = document.querySelector('input[name=__RequestVerificationToken]').value;
            const f = document.createElement('form');
            f.method = 'post'; f.action = action;
            for (const [k, v] of Object.entries({ ...fields, __RequestVerificationToken: token })) {
                const i = document.createElement('input'); i.type = 'hidden'; i.name = k; i.value = v; f.appendChild(i);
            }
            document.body.appendChild(f);
            HTMLFormElement.prototype.submit.call(f);
        }", new object[] { path, fields }));
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        return response;
    }

    /// <summary>Clicks a normal submit button and waits for the response page.</summary>
    protected async Task SubmitAsync(ILocator button)
    {
        await Page.RunAndWaitForPageLoadAsync(() => button.ClickAsync());
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }
}
