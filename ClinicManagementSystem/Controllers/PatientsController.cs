using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Controllers;

[Authorize]
public class PatientsController : AppController
{
    private readonly ApplicationDbContext _db;
    private readonly IActivityLogService _activity;
    private readonly IUserContextService _me;
    private readonly TimeProvider _clock;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IAppointmentService _appointments;

    public PatientsController(ApplicationDbContext db, IActivityLogService activity, IUserContextService me, TimeProvider clock,
        UserManager<ApplicationUser> users, IAppointmentService appointments)
    {
        _db = db;
        _activity = activity;
        _me = me;
        _clock = clock;
        _users = users;
        _appointments = appointments;
    }

    /// <summary>
    /// List with search, filters and pagination. When called via AJAX (live search) only the
    /// table partial is returned, so the page updates without a full reload.
    /// </summary>
    [Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Index(string? search, RecordStatus? status, Gender? gender, int page = 1)
    {
        var query = _db.Patients.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            // Numeric search also matches the Patient ID.
            var isId = int.TryParse(term, out var id);
            query = query.Where(p => p.FirstName.Contains(term) || p.LastName.Contains(term)
                                     || (p.FirstName + " " + p.LastName).Contains(term)
                                     || p.ContactNumber.Contains(term) || (p.Email != null && p.Email.Contains(term))
                                     || (isId && p.PatientId == id));
        }
        if (status.HasValue) query = query.Where(p => p.AccountStatus == status);
        if (gender.HasValue) query = query.Where(p => p.Gender == gender);

        var vm = new PatientListViewModel
        {
            Search = search,
            Status = status,
            Gender = gender,
            Patients = await PaginatedList<Patient>.CreateAsync(
                query.OrderByDescending(p => p.RegistrationDate).ThenBy(p => p.LastName), page, PageSize)
        };

        if (IsAjaxRequest) return PartialView("_PatientTable", vm);
        return View(vm);
    }

    [Authorize(Roles = Roles.Clinical)]
    public async Task<IActionResult> Details(int id)
    {
        var patient = await _db.Patients.AsNoTracking().FirstOrDefaultAsync(p => p.PatientId == id);
        if (patient is null) return NotFound();

        var appointments = _db.Appointments.AsNoTracking().Include(a => a.Doctor).Where(a => a.PatientId == id);

        // Ownership check: a doctor may only open patients they have (had) an appointment with.
        // A request that ended Cancelled/rejected without ever being confirmed does not count.
        if (User.IsInRole(Roles.Doctor) && !User.IsInRole(Roles.Administrator) && !User.IsInRole(Roles.Receptionist))
        {
            var doctorId = await _me.GetDoctorIdAsync(User);
            if (doctorId is null || !await appointments.AnyAsync(a => a.DoctorId == doctorId && a.Status != AppointmentStatus.Cancelled))
                return Forbid();
            appointments = appointments.Where(a => a.DoctorId == doctorId);
        }

        var vm = new PatientDetailsViewModel
        {
            Patient = patient,
            Appointments = await appointments.OrderByDescending(a => a.AppointmentDate).ThenByDescending(a => a.AppointmentTime).Take(20).ToListAsync(),
            ConsultationCount = await _db.ConsultationRecords.CountAsync(c => c.PatientId == id),
            CanEdit = User.IsInRole(Roles.Administrator) || User.IsInRole(Roles.Receptionist),
            CanViewConsultations = User.IsInRole(Roles.Administrator) || User.IsInRole(Roles.Doctor)
        };
        return View(vm);
    }

    [Authorize(Roles = Roles.Staff), HttpGet]
    public IActionResult Create() => View(new PatientFormViewModel());

    [Authorize(Roles = Roles.Staff), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PatientFormViewModel model)
    {
        await ValidateUniqueEmail(model);
        if (!ModelState.IsValid) return View(model);

        var patient = new Patient { RegistrationDate = _clock.Now() };
        model.ApplyTo(patient);
        _db.Patients.Add(patient);
        await _db.SaveChangesAsync();

        await _activity.LogAsync("Patient Registered", $"Patient {patient.FullName} (#{patient.PatientId}) was registered.", "Patient", patient.PatientId);
        Toast($"Patient {patient.FullName} registered successfully.");
        return RedirectToAction(nameof(Details), new { id = patient.PatientId });
    }

    [Authorize(Roles = Roles.Staff), HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var patient = await _db.Patients.FindAsync(id);
        if (patient is null) return NotFound();
        return View(PatientFormViewModel.From(patient));
    }

    [Authorize(Roles = Roles.Staff), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, PatientFormViewModel model)
    {
        if (id != model.PatientId) return BadRequest();
        var patient = await _db.Patients.FindAsync(id);
        if (patient is null) return NotFound();

        await ValidateUniqueEmail(model);
        if (!ModelState.IsValid) return View(model);

        var oldStatus = patient.AccountStatus;
        model.ApplyTo(patient);
        await _db.SaveChangesAsync();
        await _activity.LogAsync("Patient Updated", $"Patient #{id} details were updated.", "Patient", id);
        var cancelled = oldStatus == patient.AccountStatus ? 0 : await ApplyAccountStatusAsync(patient);
        Toast("Patient information updated." + CancelledNote(cancelled), cancelled > 0 ? "warning" : "success");
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Deactivate / reactivate. Patients are never hard-deleted (medical history must remain).</summary>
    [Authorize(Roles = Roles.Staff), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var patient = await _db.Patients.FindAsync(id);
        if (patient is null) return NotFound();

        patient.AccountStatus = patient.AccountStatus == RecordStatus.Active ? RecordStatus.Inactive : RecordStatus.Active;
        await _db.SaveChangesAsync();
        var cancelled = await ApplyAccountStatusAsync(patient);

        var verb = patient.AccountStatus == RecordStatus.Active ? "reactivated" : "deactivated";
        await _activity.LogAsync($"Patient {(patient.AccountStatus == RecordStatus.Active ? "Reactivated" : "Deactivated")}",
            $"Patient {patient.FullName} (#{id}) was {verb}.", "Patient", id);
        Toast($"Patient {patient.FullName} was {verb}." + CancelledNote(cancelled), patient.AccountStatus == RecordStatus.Active ? "success" : "warning");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------------------------------------------------------------- Patient self-service
    [Authorize(Roles = Roles.Patient), HttpGet]
    public async Task<IActionResult> MyProfile()
    {
        var patientId = await _me.GetPatientIdAsync(User);
        if (patientId is null) return NoProfile();
        var patient = await _db.Patients.AsNoTracking().FirstAsync(p => p.PatientId == patientId);
        ViewBag.Patient = patient;
        return View(new PatientSelfProfileViewModel
        {
            ContactNumber = patient.ContactNumber,
            Address = patient.Address,
            EmergencyContactName = patient.EmergencyContactName,
            EmergencyContactNumber = patient.EmergencyContactNumber
        });
    }

    [Authorize(Roles = Roles.Patient), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MyProfile(PatientSelfProfileViewModel model)
    {
        // The record is always resolved from the login – a patient can never edit someone else.
        var patientId = await _me.GetPatientIdAsync(User);
        if (patientId is null) return NoProfile();
        var patient = await _db.Patients.FirstAsync(p => p.PatientId == patientId);

        if (!ModelState.IsValid)
        {
            ViewBag.Patient = patient;
            return View(model);
        }
        patient.ContactNumber = model.ContactNumber.Trim();
        patient.Address = model.Address?.Trim();
        patient.EmergencyContactName = model.EmergencyContactName?.Trim();
        patient.EmergencyContactNumber = model.EmergencyContactNumber?.Trim();
        await _db.SaveChangesAsync();
        await _activity.LogAsync("Profile Updated", $"Patient #{patientId} updated their contact details.", "Patient", patientId);
        Toast("Your profile has been updated.");
        return RedirectToAction(nameof(MyProfile));
    }

    /// <summary>
    /// Makes the rest of the system follow the patient's Active/Inactive status:
    ///  * the linked login is blocked while inactive (sign-in cookies already issued stop working too)
    ///    and unblocked again on reactivation;
    ///  * on deactivation, upcoming Pending/Approved/Rescheduled appointments are cancelled, so they free
    ///    the doctor's slots and cannot be approved later. Reactivation does not bring them back.
    /// Returns how many appointments were cancelled.
    /// </summary>
    private async Task<int> ApplyAccountStatusAsync(Patient patient)
    {
        var active = patient.AccountStatus == RecordStatus.Active;
        if (patient.UserId is not null && await _users.FindByIdAsync(patient.UserId) is { } user)
        {
            user.IsActive = active;
            await _users.SetLockoutEndDateAsync(user, active ? null : DateTimeOffset.MaxValue);
            if (!active) await _users.UpdateSecurityStampAsync(user);
            await _users.UpdateAsync(user);
        }
        if (active) return 0;

        var now = _clock.Now();
        var upcoming = (await _db.Appointments.AsNoTracking()
                .Where(a => a.PatientId == patient.PatientId && a.AppointmentDate >= now.Date
                            && AppointmentStatusRules.SlotBlockingStatuses.Contains(a.Status))
                .Select(a => new { a.AppointmentId, a.AppointmentDate, a.AppointmentTime })
                .ToListAsync())
            .Where(a => a.AppointmentDate.Date + a.AppointmentTime > now)
            .ToList();

        var cancelled = 0;
        foreach (var a in upcoming)
        {
            var result = await _appointments.ChangeStatusAsync(a.AppointmentId, AppointmentStatus.Cancelled, "Cancelled",
                "Cancelled because the patient record was deactivated.", Actor);
            if (result.Succeeded) cancelled++;
        }
        return cancelled;
    }

    private static string CancelledNote(int cancelled) =>
        cancelled == 0 ? "" : $" {cancelled} upcoming appointment(s) were cancelled.";

    private async Task ValidateUniqueEmail(PatientFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Email)) return;
        var email = model.Email.Trim();
        if (await _db.Patients.AnyAsync(p => p.Email == email && p.PatientId != model.PatientId))
            ModelState.AddModelError(nameof(model.Email), "Another patient already uses this email address.");
    }
}
