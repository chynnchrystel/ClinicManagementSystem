using ClinicManagementSystem.Tests.TestData;

namespace ClinicManagementSystem.Tests.Pages;

/// <summary>/Account/Login – role tabs, e-mail, password.</summary>
public sealed class LoginPage : BasePage
{
    public LoginPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    private ILocator Email => Page.Locator("#Email");
    private ILocator Password => Page.Locator("#Password");
    private ILocator SignInButton => Page.Locator("form button[type=submit]");

    public Task OpenAsync() => GotoAsync("/Account/Login");

    public ILocator RoleTab(LoginRole role) => Page.Locator($".role-tab[data-role='{role}']");

    /// <summary>Choosing a tab clears the e-mail field (login page script), so pick the tab first.</summary>
    public Task SelectRoleAsync(LoginRole role) => RoleTab(role).ClickAsync();

    /// <summary>Fills in the form and presses Sign in. Does not assume the login succeeds.</summary>
    public async Task LoginAsync(string email, string password, LoginRole role)
    {
        await SelectRoleAsync(role);
        await Email.FillAsync(email);
        await Password.FillAsync(password);
        await SubmitAsync(SignInButton);
    }
}
