namespace ClinicManagementSystem.Tests.Pages;

/// <summary>/Patients/MyProfile – a patient edits their own contact details.</summary>
public sealed class MyProfilePage : BasePage
{
    public MyProfilePage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public ILocator ContactNumber => Page.Locator("#ContactNumber");

    /// <summary>Any input for a field the patient may NOT change (should not exist on this page).</summary>
    public ILocator LockedFieldInputs =>
        Page.Locator("form #FirstName, form #LastName, form #DateOfBirth, form #Gender, form #Email");

    /// <summary>The read-only value shown on the profile card, e.g. "Date of birth" or "Gender".</summary>
    public ILocator ReadOnlyValue(string label) =>
        Page.Locator(".summary-row").Filter(new() { Has = Page.Locator(".k", new() { HasTextString = label }) })
            .Locator(".v");

    public ILocator CardName => Page.Locator("h2.h5");

    public Task OpenAsync() => GotoAsync("/Patients/MyProfile");

    public async Task UpdateContactNumberAsync(string number)
    {
        await ContactNumber.FillAsync(number);
        await SubmitAsync(Page.GetByRole(AriaRole.Button, new() { Name = "Save changes" }));
    }
}
