using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.ViewComponents;

/// <summary>Bell-icon dropdown in the top bar. Content depends on the signed-in role.</summary>
public class NotificationsViewComponent : ViewComponent
{
    private readonly ApplicationDbContext _db;
    private readonly IUserContextService _me;
    private readonly TimeProvider _clock;

    public NotificationsViewComponent(ApplicationDbContext db, IUserContextService me, TimeProvider clock)
    {
        _db = db;
        _me = me;
        _clock = clock;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var items = new List<NotificationItem>();
        var user = HttpContext.User;
        var today = _clock.Today();

        if (user.IsInRole(Roles.Administrator) || user.IsInRole(Roles.Receptionist))
        {
            var pending = await _db.Appointments.Include(a => a.Patient)
                .Where(a => a.Status == AppointmentStatus.Pending && a.AppointmentDate >= today
                            && !a.AwaitingPatientConfirmation) // doctor proposals wait for the patient, not the desk
                .OrderBy(a => a.AppointmentDate).Take(5).ToListAsync();
            items.AddRange(pending.Select(a => new NotificationItem("bi-hourglass-split", "warning",
                $"{a.Patient!.FullName} requested {a.AppointmentDate:MMM d}", $"/Appointments/Details/{a.AppointmentId}", a.CreatedDate)));
            var unread = await _db.ContactMessages.CountAsync(m => !m.IsRead);
            if (unread > 0)
                items.Add(new NotificationItem("bi-envelope", "primary", $"{unread} unread contact message(s)", "/Contact/Messages", null));
        }
        else if (user.IsInRole(Roles.Doctor))
        {
            var doctorId = await _me.GetDoctorIdAsync(user);
            var upcoming = await _db.Appointments.Include(a => a.Patient)
                .Where(a => a.DoctorId == doctorId && a.AppointmentDate >= today && a.AppointmentDate <= today.AddDays(2)
                            && (a.Status == AppointmentStatus.Approved || a.Status == AppointmentStatus.Rescheduled))
                .OrderBy(a => a.AppointmentDate).ThenBy(a => a.AppointmentTime).Take(5).ToListAsync();
            items.AddRange(upcoming.Select(a => new NotificationItem("bi-calendar-check", "primary",
                $"{a.Patient!.FullName} · {a.AppointmentDate:ddd MMM d} {DateTime.Today.Add(a.AppointmentTime):h:mm tt}",
                $"/Appointments/Details/{a.AppointmentId}", null)));
        }
        else if (user.IsInRole(Roles.Patient))
        {
            var patientId = await _me.GetPatientIdAsync(user);
            var since = _clock.Now().AddDays(-14);
            var changes = await _db.AppointmentHistories.Include(h => h.Appointment)
                .Where(h => h.Appointment!.PatientId == patientId && h.ChangedAt >= since && h.Action != "Requested")
                .OrderByDescending(h => h.ChangedAt).Take(5).ToListAsync();
            items.AddRange(changes.Select(h => new NotificationItem("bi-bell", "info",
                h.Action == "Reschedule requested" ? $"Your doctor proposed a new time for appointment #{h.AppointmentId} – please answer"
                    : h.Action == "No-show" ? $"Appointment #{h.AppointmentId} was closed: you did not attend"
                    : $"Appointment #{h.AppointmentId} was {h.Action.ToLower()}", $"/Appointments/Details/{h.AppointmentId}", h.ChangedAt)));
        }
        return View(items);
    }
}
