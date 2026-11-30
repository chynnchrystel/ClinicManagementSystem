using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.ViewComponents;

/// <summary>Small badge in the sidebar showing how many requests are waiting for the front desk.</summary>
public class PendingCountViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _db;

    public PendingCountViewComponent(ApplicationDbContext db) => _db = db;

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var today = DateTime.Today;
        var count = await _db.Appointments.CountAsync(a => a.Status == AppointmentStatus.Pending && a.AppointmentDate >= today);
        return count == 0
            ? new ContentViewComponentResult(string.Empty)
            : new HtmlContentViewComponentResult(new Microsoft.AspNetCore.Html.HtmlString(
                $"<span class=\"nav-badge\" title=\"Requests waiting for approval\">{count}</span>"));
    }
}
