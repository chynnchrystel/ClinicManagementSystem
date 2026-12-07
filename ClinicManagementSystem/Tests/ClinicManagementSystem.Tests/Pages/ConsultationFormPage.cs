namespace ClinicManagementSystem.Tests.Pages;

public sealed record ConsultationData(
    string Diagnosis,
    string? TreatmentNotes = null,
    string? PrescriptionNotes = null,
    DateTime? FollowUpDate = null,
    string? PatientSummary = null,
    bool ReleaseToPatient = false,
    string Status = "Finalized");

/// <summary>/Consultations/Create?appointmentId=… and /Consultations/Edit/{id}.</summary>
public sealed class ConsultationFormPage : BasePage
{
    public ConsultationFormPage(IPage page, string baseUrl) : base(page, baseUrl) { }

    public ILocator Diagnosis => Page.Locator("#Diagnosis");
    public ILocator PatientSummary => Page.Locator("#PatientSummary");
    public ILocator ReleaseSwitch => Page.Locator("#IsReleasedToPatient");
    private ILocator CompleteSwitch => Page.Locator("input[type=checkbox]#CompleteAppointment");

    public Task OpenCreateAsync(int appointmentId) => GotoAsync($"/Consultations/Create?appointmentId={appointmentId}");
    public Task OpenEditAsync(int consultationId) => GotoAsync($"/Consultations/Edit/{consultationId}");

    public async Task FillAsync(ConsultationData data, bool completeAppointment = true)
    {
        await Diagnosis.FillAsync(data.Diagnosis);
        if (data.TreatmentNotes is not null) await Page.Locator("#TreatmentNotes").FillAsync(data.TreatmentNotes);
        if (data.PrescriptionNotes is not null) await Page.Locator("#PrescriptionNotes").FillAsync(data.PrescriptionNotes);
        if (data.FollowUpDate is not null) await Page.Locator("#FollowUpDate").FillAsync(data.FollowUpDate.Value.ToString("yyyy-MM-dd"));
        if (await Page.Locator("select#Status").CountAsync() > 0)
            await Page.Locator("select#Status").SelectOptionAsync(new SelectOptionValue { Label = data.Status });
        await PatientSummary.FillAsync(data.PatientSummary ?? string.Empty);
        await ReleaseSwitch.SetCheckedAsync(data.ReleaseToPatient);
        if (await CompleteSwitch.CountAsync() > 0 && await CompleteSwitch.IsEnabledAsync())
            await CompleteSwitch.SetCheckedAsync(completeAppointment);
    }

    /// <summary>
    /// Types into a clinical field even if it is read-only in the page (as a user editing the request
    /// would), to prove the server keeps a finalized record unchanged.
    /// </summary>
    public Task ForceValueAsync(string fieldId, string value) =>
        Page.EvaluateAsync("([id, v]) => { const el = document.getElementById(id); el.removeAttribute('readonly'); el.value = v; }",
            new[] { fieldId, value });

    /// <summary>Presses "Save consultation" / "Save changes".</summary>
    public async Task SaveAsync()
    {
        await Page.Locator("form[action*='/Consultations/'] button[type=submit]").ClickAsync();
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }
}
