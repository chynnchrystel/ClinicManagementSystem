using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using ClinicManagementSystem.Services;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.ViewComponents;

/// <summary>Small badge in the sidebar showing how many requests are waiting for the front desk.</summary>
public class PendingCountViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _clock;

    public PendingCountViewComponent(ApplicationDbContext db, TimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        // Doctor-proposed times wait for the patient, so they are not front-desk work.
        // Same rule as the dashboard: overdue requests from earlier days still need the desk (a new time).
        var count = await _db.Appointments.CountAsync(a => a.Status == AppointmentStatus.Pending && !a.AwaitingPatientConfirmation);
        return count == 0
            ? new ContentViewComponentResult(string.Empty)
            : new HtmlContentViewComponentResult(new Microsoft.AspNetCore.Html.HtmlString(
                $"<span class=\"nav-badge\" title=\"Requests waiting for approval\">{count}</span>"));
    }
}
