namespace ClinicManagementSystem.Tests.Pages;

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
