namespace ClinicManagementSystem.Tests.Pages;

/// <summary>/Users/Edit/{id} – administrator edits a user account (role, active flag, password).</summary>
public sealed class UserEditPage : BasePage
{
    public UserEditPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public Task OpenAsync(string userId) => GotoAsync($"/Users/Edit/{userId}");

    public async Task SetActiveAsync(bool active)
    {
        await Page.Locator("#IsActive").SetCheckedAsync(active);
        await SubmitAsync(Page.GetByRole(AriaRole.Button, new() { Name = "Save changes" }));
    }
}

/// <summary>/Specializations/Edit/{id} – administrator edits a specialization.</summary>
public sealed class SpecializationEditPage : BasePage
{
    public SpecializationEditPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public Task OpenAsync(int specializationId) => GotoAsync($"/Specializations/Edit/{specializationId}");

    public async Task SetStatusAsync(string status)
    {
        await Page.Locator("#Status").SelectOptionAsync(new SelectOptionValue { Label = status });
        await SubmitAsync(Page.GetByRole(AriaRole.Button, new() { Name = "Save changes" }));
    }
}
