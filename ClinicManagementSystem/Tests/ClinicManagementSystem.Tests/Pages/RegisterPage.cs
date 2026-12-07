namespace ClinicManagementSystem.Tests.Pages;

public sealed record RegistrationData(
    string FirstName, string LastName, string Email, DateTime DateOfBirth, string Gender,
    string ContactNumber, string Password, string? ConfirmPassword = null);

/// <summary>/Account/Register – patient self-registration.</summary>
public sealed class RegisterPage : BasePage
{
    public RegisterPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public Task OpenAsync() => GotoAsync("/Account/Register");

    public async Task RegisterAsync(RegistrationData data)
    {
        await Page.Locator("#FirstName").FillAsync(data.FirstName);
        await Page.Locator("#LastName").FillAsync(data.LastName);
        await Page.Locator("#Email").FillAsync(data.Email);
        await Page.Locator("#DateOfBirth").FillAsync(data.DateOfBirth.ToString("yyyy-MM-dd"));
        await Page.Locator("#Gender").SelectOptionAsync(new SelectOptionValue { Label = data.Gender });
        await Page.Locator("#ContactNumber").FillAsync(data.ContactNumber);
        await Page.Locator("#Password").FillAsync(data.Password);
        await Page.Locator("#ConfirmPassword").FillAsync(data.ConfirmPassword ?? data.Password);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Create account" }).ClickAsync();
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    /// <summary>All validation messages currently shown (summary and field level).</summary>
    public ILocator Errors => Page.Locator(".validation-summary-errors li, span.field-validation-error");
}
