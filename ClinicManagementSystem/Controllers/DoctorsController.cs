using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Controllers;

[Authorize]
public class DoctorsController : AppController
{
    private readonly ApplicationDbContext _db;
    private readonly IImageUploadService _images;
    private readonly IActivityLogService _activity;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IScheduleService _schedules;
    private readonly TimeProvider _clock;

    public DoctorsController(ApplicationDbContext db, IImageUploadService images, IActivityLogService activity,
        UserManager<ApplicationUser> users, IScheduleService schedules, TimeProvider clock)
    {
        _db = db;
        _images = images;
        _activity = activity;
        _users = users;
        _schedules = schedules;
        _clock = clock;
    }

    private DateTime Today => _clock.GetLocalNow().Date;

    private bool IsAdmin => User.IsInRole(Roles.Administrator);

    /// <summary>Doctor directory (profile cards) – every signed-in role may browse it.</summary>
    public async Task<IActionResult> Index(string? search, int? specializationId, AvailabilityStatus? availability,
        bool showArchived = false, int page = 1)
    {
        var query = _db.Doctors.AsNoTracking().Include(d => d.Specialization).AsQueryable();
        query = IsAdmin && showArchived ? query.Where(d => d.IsArchived) : query.Where(d => !d.IsArchived);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(d => d.FirstName.Contains(term) || d.LastName.Contains(term)
                                     || (d.FirstName + " " + d.LastName).Contains(term)
                                     || d.LicenseNumber.Contains(term) || d.Specialization!.Name.Contains(term));
        }
        if (specializationId.HasValue) query = query.Where(d => d.SpecializationId == specializationId);
        if (availability.HasValue) query = query.Where(d => d.AvailabilityStatus == availability);

        ViewBag.ShowArchived = showArchived && IsAdmin;
        var vm = new DoctorListViewModel
        {
            Search = search,
            SpecializationId = specializationId,
            Availability = availability,
            CanManage = IsAdmin,
            Specializations = await SpecializationOptions(specializationId, includeInactive: true),
            Doctors = await PaginatedList<Doctor>.CreateAsync(query.OrderBy(d => d.LastName).ThenBy(d => d.FirstName), page, 9)
        };
        if (IsAjaxRequest) return PartialView("_DoctorCards", vm);
        return View(vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        var doctor = await _db.Doctors.AsNoTracking().Include(d => d.Specialization).FirstOrDefaultAsync(d => d.DoctorId == id);
        if (doctor is null || (doctor.IsArchived && !IsAdmin)) return NotFound();

        var today = Today;
        var vm = new DoctorDetailsViewModel
        {
            Doctor = doctor,
            CanManage = IsAdmin,
            CanBook = (User.IsInRole(Roles.Patient) || User.IsInRole(Roles.Receptionist) || IsAdmin)
                      && doctor.AvailabilityStatus == AvailabilityStatus.Available && !doctor.IsArchived
                      && doctor.Specialization?.Status != RecordStatus.Inactive,
            Schedules = await _db.DoctorSchedules.AsNoTracking()
                .Where(s => s.DoctorId == id && s.Status == RecordStatus.Active).ToListAsync(),
            UpcomingAppointments = await _db.Appointments.CountAsync(a => a.DoctorId == id && a.AppointmentDate >= today
                && AppointmentStatusRules.SlotBlockingStatuses.Contains(a.Status)),
            CompletedAppointments = await _db.Appointments.CountAsync(a => a.DoctorId == id && a.Status == AppointmentStatus.Completed)
        };
        return View(vm);
    }

    [Authorize(Roles = Roles.Administrator), HttpGet]
    public async Task<IActionResult> Create() =>
        View(new DoctorFormViewModel { Specializations = await SpecializationOptions(null) });

    [Authorize(Roles = Roles.Administrator), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DoctorFormViewModel model)
    {
        await ValidateDoctorAsync(model);
        if (model.CreateAccount)
        {
            if (string.IsNullOrWhiteSpace(model.InitialPassword))
                ModelState.AddModelError(nameof(model.InitialPassword), "An initial password is required to create a login account.");
            else if (await _users.FindByEmailAsync(model.Email) is not null)
                ModelState.AddModelError(nameof(model.Email), "A user account with this email already exists.");
        }
        if (!ModelState.IsValid)
        {
            model.Specializations = await SpecializationOptions(model.SpecializationId);
            return View(model);
        }

        var doctor = new Doctor();
        Apply(model, doctor);

        if (model.ProfileImage is not null)
        {
            var upload = await _images.SaveDoctorImageAsync(model.ProfileImage);
            if (!upload.Succeeded)
            {
                ModelState.AddModelError(nameof(model.ProfileImage), upload.Error!);
                model.Specializations = await SpecializationOptions(model.SpecializationId);
                return View(model);
            }
            doctor.ProfileImagePath = upload.Value;
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        if (model.CreateAccount)
        {
            var user = new ApplicationUser
            {
                UserName = doctor.Email,
                Email = doctor.Email,
                EmailConfirmed = true,
                CreatedAt = _clock.Now(),
                FirstName = doctor.FirstName,
                LastName = doctor.LastName,
                PhoneNumber = doctor.ContactNumber
            };
            var result = await _users.CreateAsync(user, model.InitialPassword!);
            if (!result.Succeeded)
            {
                _images.Delete(doctor.ProfileImagePath);
                foreach (var e in result.Errors) ModelState.AddModelError(nameof(model.InitialPassword), e.Description);
                model.Specializations = await SpecializationOptions(model.SpecializationId);
                return View(model);
            }
            var role = await _users.AddToRoleAsync(user, Roles.Doctor);
            if (!role.Succeeded)
            {
                // Returning without a commit rolls back the new login as well.
                _images.Delete(doctor.ProfileImagePath);
                foreach (var e in role.Errors) ModelState.AddModelError(string.Empty, e.Description);
                model.Specializations = await SpecializationOptions(model.SpecializationId);
                return View(model);
            }
            doctor.UserId = user.Id;
        }
        _db.Doctors.Add(doctor);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await _activity.LogAsync("Doctor Added", $"{doctor.FullName} was added to the directory.", "Doctor", doctor.DoctorId);
        Toast($"{doctor.FullName} was added. Next, set up their weekly schedule.");
        return RedirectToAction(nameof(Details), new { id = doctor.DoctorId });
    }

    [Authorize(Roles = Roles.Administrator), HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var d = await _db.Doctors.FindAsync(id);
        if (d is null) return NotFound();
        return View(new DoctorFormViewModel
        {
            DoctorId = d.DoctorId,
            FirstName = d.FirstName,
            LastName = d.LastName,
            Email = d.Email,
            ContactNumber = d.ContactNumber,
            SpecializationId = d.SpecializationId,
            ProfessionalDescription = d.ProfessionalDescription,
            LicenseNumber = d.LicenseNumber,
            AvailabilityStatus = d.AvailabilityStatus,
            ExistingImagePath = d.ProfileImagePath,
            HasAccount = d.UserId is not null,
            Specializations = await SpecializationOptions(d.SpecializationId)
        });
    }

    [Authorize(Roles = Roles.Administrator), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, DoctorFormViewModel model)
    {
        if (id != model.DoctorId) return BadRequest();
        var doctor = await _db.Doctors.FindAsync(id);
        if (doctor is null) return NotFound();

        await ValidateDoctorAsync(model);

        // The login account must follow the profile e-mail, so the new e-mail must not belong to another account.
        var account = doctor.UserId is null ? null : await _users.FindByIdAsync(doctor.UserId);
        var newEmail = model.Email.Trim();
        if (account is not null && !string.Equals(account.Email, newEmail, StringComparison.OrdinalIgnoreCase)
            && await _users.FindByEmailAsync(newEmail) is { } other && other.Id != account.Id)
            ModelState.AddModelError(nameof(model.Email), "Another user account already uses this email.");

        if (!ModelState.IsValid)
        {
            model.ExistingImagePath = doctor.ProfileImagePath;
            model.HasAccount = doctor.UserId is not null;
            model.Specializations = await SpecializationOptions(model.SpecializationId);
            return View(model);
        }

        // Photo files are only deleted once the database save has succeeded (see below): until then the
        // old photo stays on disk, so a failed save never leaves the profile pointing at a deleted file.
        var oldImage = doctor.ProfileImagePath;
        if (model.ProfileImage is not null)
        {
            var upload = await _images.SaveDoctorImageAsync(model.ProfileImage);
            if (!upload.Succeeded)
            {
                ModelState.AddModelError(nameof(model.ProfileImage), upload.Error!);
                model.ExistingImagePath = doctor.ProfileImagePath;
                model.HasAccount = doctor.UserId is not null;
                model.Specializations = await SpecializationOptions(model.SpecializationId);
                return View(model);
            }
            doctor.ProfileImagePath = upload.Value;
        }
        else if (model.RemoveImage)
        {
            doctor.ProfileImagePath = null;
        }
        var newImage = doctor.ProfileImagePath != oldImage ? doctor.ProfileImagePath : null;

        Apply(model, doctor);

        // Profile and login account are saved together, so the doctor always signs in with the profile e-mail.
        await using (var tx = await _db.Database.BeginTransactionAsync())
        {
            if (account is not null)
            {
                var emailChanged = !string.Equals(account.Email, doctor.Email, StringComparison.OrdinalIgnoreCase);
                account.Email = doctor.Email;
                account.UserName = doctor.Email;
                account.FirstName = doctor.FirstName;
                account.LastName = doctor.LastName;
                account.PhoneNumber = doctor.ContactNumber;
                var update = await _users.UpdateAsync(account); // also refreshes the normalized e-mail / user name
                if (!update.Succeeded)
                {
                    foreach (var e in update.Errors) ModelState.AddModelError(nameof(model.Email), e.Description);
                    _images.Delete(newImage); // discard the just-uploaded photo; the old one is untouched
                    model.ExistingImagePath = oldImage;
                    model.HasAccount = true;
                    model.Specializations = await SpecializationOptions(model.SpecializationId);
                    return View(model);
                }
                if (emailChanged) await _users.UpdateSecurityStampAsync(account); // sign out sessions using the old e-mail
            }
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        if (oldImage != doctor.ProfileImagePath) _images.Delete(oldImage); // replaced or removed – now safe to delete
        await _activity.LogAsync("Doctor Updated", $"{doctor.FullName}'s profile was updated.", "Doctor", id);

        // Putting a doctor on leave / unavailable does not cancel their bookings – flag them for staff.
        var stranded = await _schedules.CountAppointmentsOutsideScheduleAsync(id);
        if (stranded == 0) Toast("Doctor profile updated.");
        else Toast($"Doctor profile updated. {doctor.FullName} still has {stranded} upcoming appointment(s) that no longer fit " +
                   "(the doctor is not available, or the time is outside their schedule). Open Appointments, filter by this doctor, and reschedule or cancel them.", "warning");
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = Roles.Administrator), HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var doctor = await _db.Doctors.AsNoTracking().Include(d => d.Specialization).FirstOrDefaultAsync(d => d.DoctorId == id);
        if (doctor is null) return NotFound();
        ViewBag.AppointmentCount = await _db.Appointments.CountAsync(a => a.DoctorId == id);
        return View(doctor);
    }

    /// <summary>
    /// Doctors without any appointments are deleted. Doctors with history are archived instead
    /// (FK Restrict would block deletion anyway) so that medical records stay intact.
    /// </summary>
    [Authorize(Roles = Roles.Administrator), HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var doctor = await _db.Doctors.Include(d => d.Schedules).FirstOrDefaultAsync(d => d.DoctorId == id);
        if (doctor is null) return NotFound();

        var hasHistory = await _db.Appointments.AnyAsync(a => a.DoctorId == id)
                         || await _db.ConsultationRecords.AnyAsync(c => c.DoctorId == id);
        if (hasHistory)
        {
            var today = Today;
            var activeFuture = await _db.Appointments.CountAsync(a => a.DoctorId == id && a.AppointmentDate >= today
                                                                  && AppointmentStatusRules.SlotBlockingStatuses.Contains(a.Status));
            if (activeFuture > 0)
            {
                Toast($"{doctor.FullName} still has {activeFuture} upcoming appointment(s). Reschedule or cancel them first.", "danger");
                return RedirectToAction(nameof(Delete), new { id });
            }
            await using (var tx = await _db.Database.BeginTransactionAsync())
            {
                doctor.IsArchived = true;
                doctor.AvailabilityStatus = AvailabilityStatus.Unavailable;
                foreach (var s in doctor.Schedules) s.Status = RecordStatus.Inactive;
                // An archived doctor must not keep access to patient records: block their login too.
                await SetAccountActiveAsync(doctor.UserId, active: false);
                await _db.SaveChangesAsync();
                await tx.CommitAsync();
            }
            await _activity.LogAsync("Doctor Archived", $"{doctor.FullName} was archived (has appointment history).", "Doctor", id);
            Toast($"{doctor.FullName} has appointment history, so the profile was archived instead of deleted." +
                  (doctor.UserId is null ? "" : " Their login account was deactivated."), "warning");
        }
        else
        {
            await using (var tx = await _db.Database.BeginTransactionAsync())
            {
                // No history to keep, so the login account goes too (otherwise it would block re-adding this e-mail).
                var account = doctor.UserId is null ? null : await _users.FindByIdAsync(doctor.UserId);
                _db.Doctors.Remove(doctor); // schedules cascade
                await _db.SaveChangesAsync();
                if (account is not null)
                {
                    var removed = await _users.DeleteAsync(account);
                    if (!removed.Succeeded)
                    {
                        Toast($"{doctor.FullName} could not be deleted: {string.Join(" ", removed.Errors.Select(e => e.Description))}", "danger");
                        return RedirectToAction(nameof(Delete), new { id });
                    }
                }
                await tx.CommitAsync();
            }
            _images.Delete(doctor.ProfileImagePath); // only after the delete is committed
            await _activity.LogAsync("Doctor Deleted", $"{doctor.FullName} was deleted.", "Doctor", id);
            Toast($"{doctor.FullName} was deleted." + (doctor.UserId is null ? "" : " Their login account was removed too."));
        }
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Administrator), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var doctor = await _db.Doctors.FindAsync(id);
        if (doctor is null) return NotFound();
        await using (var tx = await _db.Database.BeginTransactionAsync())
        {
            doctor.IsArchived = false;
            await SetAccountActiveAsync(doctor.UserId, active: true);
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        await _activity.LogAsync("Doctor Restored", $"{doctor.FullName} was restored from the archive.", "Doctor", id);
        Toast($"{doctor.FullName} was restored" + (doctor.UserId is null ? "" : " and can sign in again") +
              ". Set their availability and schedules to accept bookings.");
        return RedirectToAction(nameof(Edit), new { id });
    }

    // ------------------------------------------------------------------ helpers
    /// <summary>
    /// Deactivates (locks out and signs out) or reactivates the doctor's login account, the same way
    /// User Accounts does. Does nothing when the doctor has no account.
    /// </summary>
    private async Task SetAccountActiveAsync(string? userId, bool active)
    {
        if (userId is null || await _users.FindByIdAsync(userId) is not { } user) return;
        user.IsActive = active;
        await _users.SetLockoutEndDateAsync(user, active ? null : ApplicationUser.LockedIndefinitely);
        if (!active) await _users.UpdateSecurityStampAsync(user); // invalidates cookies already issued
        await _users.UpdateAsync(user);
    }

    private async Task ValidateDoctorAsync(DoctorFormViewModel model)
    {
        // Licenses are saved upper-case (see Apply), so compare the upper-case form.
        var license = model.LicenseNumber.Trim().ToUpperInvariant();
        if (await _db.Doctors.AnyAsync(d => d.LicenseNumber == license && d.DoctorId != model.DoctorId))
            ModelState.AddModelError(nameof(model.LicenseNumber), "This license number is already registered.");
        // One email per doctor: login accounts are linked to the doctor profile by email.
        var email = model.Email?.Trim() ?? string.Empty;
        if (email.Length > 0 && await _db.Doctors.AnyAsync(d => d.Email == email && d.DoctorId != model.DoctorId))
            ModelState.AddModelError(nameof(model.Email), "Another doctor already uses this email address.");
        if (model.SpecializationId.HasValue)
        {
            var spec = await _db.Specializations.AsNoTracking().FirstOrDefaultAsync(s => s.SpecializationId == model.SpecializationId);
            // An inactive specialization is only kept when the doctor already has it (the form offers it only then).
            var currentSpecId = model.DoctorId == 0 ? (int?)null
                : await _db.Doctors.Where(d => d.DoctorId == model.DoctorId).Select(d => (int?)d.SpecializationId).FirstOrDefaultAsync();
            if (spec is null)
                ModelState.AddModelError(nameof(model.SpecializationId), "Invalid specialization.");
            else if (spec.Status != RecordStatus.Active && spec.SpecializationId != currentSpecId)
                ModelState.AddModelError(nameof(model.SpecializationId), $"{spec.Name} is inactive and cannot be assigned.");
        }
        if (model.ProfileImage is { Length: > ImageUploadService.MaxBytes })
            ModelState.AddModelError(nameof(model.ProfileImage), "Profile images must be 2 MB or smaller.");
    }

    private static void Apply(DoctorFormViewModel m, Doctor d)
    {
        d.FirstName = m.FirstName.Trim();
        d.LastName = m.LastName.Trim();
        d.Email = m.Email.Trim();
        d.ContactNumber = m.ContactNumber.Trim();
        d.SpecializationId = m.SpecializationId!.Value;
        d.ProfessionalDescription = m.ProfessionalDescription?.Trim();
        d.LicenseNumber = m.LicenseNumber.Trim().ToUpperInvariant();
        d.AvailabilityStatus = m.AvailabilityStatus;
    }

    private async Task<IEnumerable<SelectListItem>> SpecializationOptions(int? selected, bool includeInactive = false) =>
        await _db.Specializations.AsNoTracking()
            .Where(s => includeInactive || s.Status == RecordStatus.Active || s.SpecializationId == selected)
            .OrderBy(s => s.Name)
            .Select(s => new SelectListItem(s.Name + (s.Status == RecordStatus.Inactive ? " (inactive)" : ""),
                s.SpecializationId.ToString(), s.SpecializationId == selected))
            .ToListAsync();
}
