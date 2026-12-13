using System.Globalization;
using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Controllers;

[Authorize]
public class DashboardController : AppController
{
    private readonly ApplicationDbContext _db;
    private readonly IUserContextService _me;
    private readonly TimeProvider _clock;

    public DashboardController(ApplicationDbContext db, IUserContextService me, TimeProvider clock)
    {
        _db = db;
        _me = me;
        _clock = clock;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;

    /// <summary>Role-based landing page: each role gets its own dashboard.</summary>
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole(Roles.Administrator) || User.IsInRole(Roles.Receptionist)) return await StaffDashboard();
        if (User.IsInRole(Roles.Doctor)) return await DoctorDashboard();
        if (User.IsInRole(Roles.Patient)) return await PatientDashboard();
        return RedirectToAction("AccessDenied", "Account");
    }

    private async Task<IActionResult> StaffDashboard()
    {
        var today = Now.Date;
        var monthStart = new DateTime(today.Year, today.Month, 1);

        // Status counts in one grouped query.
        var counts = await _db.Appointments.GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync();
        int C(AppointmentStatus s) => counts.FirstOrDefault(c => c.Status == s)?.Count ?? 0;

        // Monthly statistics for the last 12 months (grouped in memory after a date-range filter).
        var from = monthStart.AddMonths(-11);
        var monthly = await _db.Appointments.Where(a => a.AppointmentDate >= from)
            .Select(a => new { a.AppointmentDate, a.Status }).ToListAsync();
        var months = Enumerable.Range(0, 12).Select(i => from.AddMonths(i)).ToList();

        var vm = new AdminDashboardViewModel
        {
            IsAdmin = User.IsInRole(Roles.Administrator),
            TotalPatients = await _db.Patients.CountAsync(p => p.AccountStatus == RecordStatus.Active),
            TotalDoctors = await _db.Doctors.CountAsync(d => !d.IsArchived),
            TotalAppointments = counts.Sum(c => c.Count),
            Pending = C(AppointmentStatus.Pending),
            Approved = C(AppointmentStatus.Approved),
            Rescheduled = C(AppointmentStatus.Rescheduled),
            Completed = C(AppointmentStatus.Completed),
            Cancelled = C(AppointmentStatus.Cancelled),
            TodayCount = await _db.Appointments.CountAsync(a => a.AppointmentDate == today && a.Status != AppointmentStatus.Cancelled),
            NewPatientsThisMonth = await _db.Patients.CountAsync(p => p.RegistrationDate >= monthStart),
            // Front-desk work: every Pending request except doctor proposals (those wait for the patient).
            // Overdue requests from earlier days are included and sort first – they still need a new time.
            PendingRequests = await _db.Appointments.AsNoTracking()
                .Include(a => a.Patient).Include(a => a.Doctor).ThenInclude(d => d!.Specialization)
                .Where(a => a.Status == AppointmentStatus.Pending && !a.AwaitingPatientConfirmation)
                .OrderBy(a => a.AppointmentDate).ThenBy(a => a.AppointmentTime).Take(6).ToListAsync(),
            DeskRequestCount = await _db.Appointments.CountAsync(a => a.Status == AppointmentStatus.Pending && !a.AwaitingPatientConfirmation),
            Now = Now,
            RecentAppointments = await _db.Appointments.AsNoTracking()
                .Include(a => a.Patient).Include(a => a.Doctor)
                .OrderByDescending(a => a.CreatedDate).Take(6).ToListAsync(),
            UpcomingAppointments = await _db.Appointments.AsNoTracking()
                .Include(a => a.Patient).Include(a => a.Doctor)
                .Where(a => a.AppointmentDate >= today && AppointmentStatusRules.SlotBlockingStatuses.Contains(a.Status))
                .OrderBy(a => a.AppointmentDate).ThenBy(a => a.AppointmentTime).Take(6).ToListAsync(),
            RecentActivities = await _db.ActivityLogs.AsNoTracking()
                .OrderByDescending(l => l.Timestamp).Take(8).ToListAsync(),
            MonthLabels = months.Select(m => m.ToString("MMM yy", CultureInfo.InvariantCulture)).ToArray(),
            MonthlyTotals = months.Select(m => monthly.Count(a => a.AppointmentDate.Year == m.Year && a.AppointmentDate.Month == m.Month)).ToArray(),
            MonthlyCompleted = months.Select(m => monthly.Count(a => a.AppointmentDate.Year == m.Year && a.AppointmentDate.Month == m.Month
                                                                    && a.Status == AppointmentStatus.Completed)).ToArray()
        };
        return View("Index", vm);
    }

    private async Task<IActionResult> DoctorDashboard()
    {
        var doctorId = await _me.GetDoctorIdAsync(User);
        if (doctorId is null)
        {
            Toast("Your account is not linked to a doctor profile yet. Please contact the administrator.", "warning");
            return View("NoProfile");
        }
        var today = Now.Date;
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var mine = _db.Appointments.AsNoTracking().Where(a => a.DoctorId == doctorId);

        var vm = new DoctorDashboardViewModel
        {
            Now = Now,
            Doctor = await _db.Doctors.AsNoTracking().Include(d => d.Specialization).FirstAsync(d => d.DoctorId == doctorId),
            TodayAppointments = await mine.Include(a => a.Patient).Include(a => a.ConsultationRecord)
                .Where(a => a.AppointmentDate == today && a.Status != AppointmentStatus.Cancelled)
                .OrderBy(a => a.AppointmentTime).ToListAsync(),
            UpcomingAppointments = await mine.Include(a => a.Patient)
                .Where(a => a.AppointmentDate > today && AppointmentStatusRules.SlotBlockingStatuses.Contains(a.Status))
                .OrderBy(a => a.AppointmentDate).ThenBy(a => a.AppointmentTime).Take(8).ToListAsync(),
            // Confirmed visits from earlier days that were never completed – shown first, flagged Overdue.
            OverdueAppointments = await mine.Include(a => a.Patient).Include(a => a.ConsultationRecord)
                .Where(a => a.AppointmentDate < today
                            && (a.Status == AppointmentStatus.Approved || a.Status == AppointmentStatus.Rescheduled))
                .OrderBy(a => a.AppointmentDate).ThenBy(a => a.AppointmentTime).ToListAsync(),
            PendingCount = await mine.CountAsync(a => a.Status == AppointmentStatus.Pending && !a.AwaitingPatientConfirmation), // doctor proposals wait for the patient
            CompletedThisMonth = await mine.CountAsync(a => a.Status == AppointmentStatus.Completed && a.AppointmentDate >= monthStart),
            TotalPatients = await mine.Select(a => a.PatientId).Distinct().CountAsync(),
            DraftConsultations = await _db.ConsultationRecords.CountAsync(c => c.DoctorId == doctorId && c.Status == ConsultationStatus.Draft),
            Schedules = await _db.DoctorSchedules.AsNoTracking()
                .Where(s => s.DoctorId == doctorId && s.Status == RecordStatus.Active).ToListAsync()
        };
        return View("Doctor", vm);
    }

    private async Task<IActionResult> PatientDashboard()
    {
        var patientId = await _me.GetPatientIdAsync(User);
        if (patientId is null) return View("NoProfile");
        var today = Now.Date;
        var mine = _db.Appointments.AsNoTracking().Where(a => a.PatientId == patientId);

        var vm = new PatientDashboardViewModel
        {
            Patient = await _db.Patients.AsNoTracking().FirstAsync(p => p.PatientId == patientId),
            NextAppointment = await mine.Include(a => a.Doctor).ThenInclude(d => d!.Specialization)
                .Where(a => a.AppointmentDate >= today && AppointmentStatusRules.SlotBlockingStatuses.Contains(a.Status))
                .OrderBy(a => a.AppointmentDate).ThenBy(a => a.AppointmentTime).FirstOrDefaultAsync(),
            RecentAppointments = await mine.Include(a => a.Doctor)
                .OrderByDescending(a => a.AppointmentDate).ThenByDescending(a => a.AppointmentTime).Take(5).ToListAsync(),
            TotalAppointments = await mine.CountAsync(),
            PendingCount = await mine.CountAsync(a => a.Status == AppointmentStatus.Pending),
            CompletedCount = await mine.CountAsync(a => a.Status == AppointmentStatus.Completed),
            ReleasedSummaries = await _db.ConsultationRecords.CountAsync(c => c.PatientId == patientId && c.IsReleasedToPatient)
        };
        return View("Patient", vm);
    }

    /// <summary>Global search from the top bar. Results are filtered by what the role may see.</summary>
    public async Task<IActionResult> Search(string? q)
    {
        var vm = new GlobalSearchViewModel { Query = q?.Trim() ?? string.Empty };
        if (vm.Query.Length < 2) return View(vm);
        var term = vm.Query;

        vm.Doctors = await _db.Doctors.AsNoTracking().Include(d => d.Specialization)
            .Where(d => !d.IsArchived && ((d.FirstName + " " + d.LastName).Contains(term) || d.Specialization!.Name.Contains(term)))
            .Take(10).ToListAsync();

        if (User.IsInRole(Roles.Administrator) || User.IsInRole(Roles.Receptionist))
        {
            vm.Patients = await _db.Patients.AsNoTracking()
                .Where(p => (p.FirstName + " " + p.LastName).Contains(term) || p.ContactNumber.Contains(term) || (p.Email != null && p.Email.Contains(term)))
                .Take(10).ToListAsync();
            vm.Appointments = await _db.Appointments.AsNoTracking().Include(a => a.Patient).Include(a => a.Doctor)
                .Where(a => a.ReasonForVisit.Contains(term) || (a.Patient!.FirstName + " " + a.Patient.LastName).Contains(term))
                .OrderByDescending(a => a.AppointmentDate).Take(10).ToListAsync();
        }
        else if (User.IsInRole(Roles.Doctor))
        {
            var doctorId = await _me.GetDoctorIdAsync(User);
            vm.Appointments = await _db.Appointments.AsNoTracking().Include(a => a.Patient).Include(a => a.Doctor)
                .Where(a => a.DoctorId == doctorId && (a.ReasonForVisit.Contains(term) || (a.Patient!.FirstName + " " + a.Patient.LastName).Contains(term)))
                .OrderByDescending(a => a.AppointmentDate).Take(10).ToListAsync();
            vm.Patients = vm.Appointments.Select(a => a.Patient!).DistinctBy(p => p.PatientId).ToList();
        }
        else if (User.IsInRole(Roles.Patient))
        {
            var patientId = await _me.GetPatientIdAsync(User);
            vm.Appointments = await _db.Appointments.AsNoTracking().Include(a => a.Patient).Include(a => a.Doctor)
                .Where(a => a.PatientId == patientId && (a.ReasonForVisit.Contains(term) || (a.Doctor!.FirstName + " " + a.Doctor.LastName).Contains(term)))
                .OrderByDescending(a => a.AppointmentDate).Take(10).ToListAsync();
        }
        return View(vm);
    }
}
