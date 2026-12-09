using ClinicManagementSystem.Tests.TestData;
using ClinicManagementSystem.Tests.Utils;

namespace ClinicManagementSystem.Tests.Pages;

/// <summary>The data a staff member types into the Register Patient form.</summary>
public sealed record PatientData(
    string FirstName, string LastName, DateTime? DateOfBirth, string Gender, string ContactNumber,
    string? Email = null, string? Address = null);

/// <summary>/Patients/Create – staff register a patient (Views/Patients/_PatientForm.cshtml).</summary>
public sealed class PatientFormPage : BasePage
{
    public PatientFormPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    private ILocator Form => Page.Locator("form[action='/Patients/Create']");
    private ILocator SubmitButton => Page.GetByRole(AriaRole.Button, new() { Name = "Register patient" });

    public Task OpenAsync() => GotoAsync("/Patients/Create");

    public ILocator FirstNameInput => Page.Locator("#FirstName");

    public async Task FillAsync(PatientData data)
    {
        // The browser enforces some limits itself (maxlength on the names, max = today on the date picker).
        // Remove them so the value under test reaches the server, as section 4.5 of the test plan describes
        // for values the UI would block.
        await Page.Locator("#FirstName, #LastName").EvaluateAllAsync<bool>("els => { els.forEach(e => e.removeAttribute('maxlength')); return true; }");
        await Page.Locator("#DateOfBirth").EvaluateAsync("el => el.removeAttribute('max')");
        await Page.Locator("#FirstName").FillAsync(data.FirstName);
        await Page.Locator("#LastName").FillAsync(data.LastName);
        await Page.Locator("#DateOfBirth").FillAsync(data.DateOfBirth?.Iso() ?? "");
        await Page.Locator("#Gender").SelectOptionAsync(new SelectOptionValue { Label = data.Gender });
        await Page.Locator("#ContactNumber").FillAsync(data.ContactNumber);
        await Page.Locator("#Email").FillAsync(data.Email ?? "");
        await Page.Locator("#Address").FillAsync(data.Address ?? "");
    }

    /// <summary>Clicks "Register patient" as a user would (client-side validation runs first).</summary>
    public Task SaveAsync() => SubmitAsync(SubmitButton);

    /// <summary>
    /// Submits the form without the browser's client-side checks, so the SERVER validation is what
    /// answers (required field, length, date-of-birth range, unique e-mail).
    /// </summary>
    public async Task ForceSaveAsync()
    {
        await Page.RunAndWaitForPageLoadAsync(() =>
            Form.EvaluateAsync("f => HTMLFormElement.prototype.submit.call(f)"));
    }

    public async Task RegisterAsync(PatientData data)
    {
        await OpenAsync();
        await FillAsync(data);
        await SaveAsync();
    }
}
