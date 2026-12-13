using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Controllers;

/// <summary>User-account management (Administrator only).</summary>
[Authorize(Roles = Roles.Administrator)]
public class UsersController : AppController
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;
    private readonly IActivityLogService _activity;
    private readonly TimeProvider _clock;

    public UsersController(UserManager<ApplicationUser> users, ApplicationDbContext db, IActivityLogService activity, TimeProvider clock)
    {
        _users = users;
        _db = db;
        _activity = activity;
        _clock = clock;
    }

    public async Task<IActionResult> Index(string? search, string? role)
    {
        var query = _users.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var t = search.Trim();
            query = query.Where(u => (u.FirstName + " " + u.LastName).Contains(t) || u.Email!.Contains(t));
        }
        var users = await query.OrderBy(u => u.LastName).ToListAsync();

        // Role lookup in one query (UserRoles join Roles).
        var roleMap = await (from ur in _db.UserRoles
                             join r in _db.Roles on ur.RoleId equals r.Id
                             select new { ur.UserId, r.Name }).ToListAsync();
        var doctorLinks = await _db.Doctors.Where(d => d.UserId != null).Select(d => new { d.UserId, d.DoctorId }).ToListAsync();
        var patientLinks = await _db.Patients.Where(p => p.UserId != null).Select(p => new { p.UserId, p.PatientId }).ToListAsync();

        var items = users.Select(u => new UserListItemViewModel
        {
            Id = u.Id,
            FullName = u.FullName,
            Email = u.Email ?? "",
            IsActive = u.IsActive,
            CreatedAt = u.CreatedAt,
            IsLockedOut = u.LockoutEnd.HasValue && u.LockoutEnd > DateTimeOffset.UtcNow,
            Role = roleMap.FirstOrDefault(r => r.UserId == u.Id)?.Name ?? "—",
            LinkedProfile = doctorLinks.FirstOrDefault(d => d.UserId == u.Id) is { } d ? $"Doctor #{d.DoctorId}"
                : patientLinks.FirstOrDefault(p => p.UserId == u.Id) is { } p ? $"Patient #{p.PatientId}" : null
        });
        if (!string.IsNullOrEmpty(role)) items = items.Where(i => i.Role == role);

        return View(new UserListViewModel { Users = items.ToList(), Search = search, Role = role });
    }

    /// <summary>Receptionist directory: the Receptionist accounts as cards, in the same layout as the Doctors page.</summary>
    public async Task<IActionResult> Receptionists(string? search, RecordStatus? status, int page = 1)
    {
        var query = from u in _users.Users.AsNoTracking()
                    join ur in _db.UserRoles on u.Id equals ur.UserId
                    join r in _db.Roles on ur.RoleId equals r.Id
                    where r.Name == Roles.Receptionist
                    select u;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var t = search.Trim();
            query = query.Where(u => (u.FirstName + " " + u.LastName).Contains(t) || u.Email!.Contains(t));
        }
        if (status.HasValue)
        {
            var active = status == RecordStatus.Active;
            query = query.Where(u => u.IsActive == active);
        }

        var vm = new ReceptionistListViewModel
        {
            Search = search,
            Status = status,
            Receptionists = await PaginatedList<ApplicationUser>.CreateAsync(
                query.OrderBy(u => u.LastName).ThenBy(u => u.FirstName).ThenBy(u => u.Id), page, 9)
        };
        if (IsAjaxRequest) return PartialView("_ReceptionistCards", vm);
        return View(vm);
    }

    [HttpGet]
    public IActionResult Create() => View(new UserCreateViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Create(UserCreateViewModel model)
    {
        model.IsReceptionistForm = false;
        return CreateAccountAsync(model);
    }

    /// <summary>Shortcut page for the front desk: same as Create, but the role is always Receptionist.</summary>
    [HttpGet]
    public IActionResult RegisterReceptionist() =>
        View(nameof(Create), new UserCreateViewModel { Role = Roles.Receptionist, IsReceptionistForm = true });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> RegisterReceptionist(UserCreateViewModel model)
    {
        model.Role = Roles.Receptionist;
        model.IsReceptionistForm = true;
        return CreateAccountAsync(model);
    }

    private async Task<IActionResult> CreateAccountAsync(UserCreateViewModel model)
    {
        if (!Roles.All.Contains(model.Role)) ModelState.AddModelError(nameof(model.Role), "Invalid role.");
        if (!ModelState.IsValid) return View(nameof(Create), model);

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            EmailConfirmed = true,
            CreatedAt = _clock.Now(),
            FirstName = model.FirstName.Trim(),
            LastName = model.LastName.Trim()
        };
        await using var tx = await _db.Database.BeginTransactionAsync();
        var result = await _users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(nameof(Create), model);
        }
        var addRole = await _users.AddToRoleAsync(user, model.Role);
        if (!addRole.Succeeded)
        {
            // Returning without a commit rolls back the new login as well.
            foreach (var e in addRole.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(nameof(Create), model);
        }
        var profileWarning = await LinkProfileAsync(user, model.Role);
        await tx.CommitAsync();

        await _activity.LogAsync("User Created", $"{model.Role} account created for {user.Email}.");
        if (profileWarning is not null) Toast($"{model.Role} account created. {profileWarning}", "warning");
        else Toast($"{model.Role} account created for {user.Email}.");
        return model.IsReceptionistForm
            ? RedirectToAction(nameof(Receptionists))
            : RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Patient and Doctor logins need a matching profile record, otherwise their pages have nothing to show.
    ///  * Patient: link an unlinked patient with the same e-mail, or create a basic patient record.
    ///  * Doctor: link an unlinked doctor profile with the same e-mail, if one exists.
    /// Returns a warning for the admin when the profile still needs attention, otherwise null.
    /// </summary>
    private async Task<string?> LinkProfileAsync(ApplicationUser user, string role)
    {
        if (role == Roles.Patient && !await _db.Patients.AnyAsync(p => p.UserId == user.Id))
        {
            var existing = await _db.Patients.FirstOrDefaultAsync(p => p.Email == user.Email && p.UserId == null);
            if (existing is not null)
            {
                existing.UserId = user.Id;
                await _db.SaveChangesAsync();
                return null;
            }
            _db.Patients.Add(new Patient
            {
                UserId = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email,
                ContactNumber = "N/A",
                DateOfBirth = new DateTime(2000, 1, 1),
                Gender = Gender.PreferNotToSay,
                RegistrationDate = _clock.Now()
            });
            await _db.SaveChangesAsync();
            return "A basic patient record was created – please complete the patient's date of birth, gender and contact number under Patients.";
        }

        if (role == Roles.Doctor && !await _db.Doctors.AnyAsync(d => d.UserId == user.Id))
        {
            var doctor = await _db.Doctors.FirstOrDefaultAsync(d => d.Email == user.Email && d.UserId == null);
            if (doctor is null)
                return "No doctor profile with this email exists yet – create one under Doctors so the account can be linked.";
            doctor.UserId = user.Id;
            await _db.SaveChangesAsync();
        }
        return null;
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id, bool fromReceptionists = false)
    {
        ViewBag.FromReceptionists = fromReceptionists;
        var user = await _users.FindByIdAsync(id);
        if (user is null) return NotFound();
        var roles = await _users.GetRolesAsync(user);
        return View(new UserEditViewModel
        {
            Id = user.Id,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email ?? "",
            Role = roles.FirstOrDefault() ?? Roles.Patient,
            IsActive = user.IsActive,
            IsSelf = user.Id == _users.GetUserId(User)
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, UserEditViewModel model, bool fromReceptionists = false)
    {
        ViewBag.FromReceptionists = fromReceptionists;
        if (id != model.Id) return BadRequest();
        var user = await _users.FindByIdAsync(id);
        if (user is null) return NotFound();
        model.Email = user.Email ?? "";
        model.IsSelf = user.Id == _users.GetUserId(User);

        if (!Roles.All.Contains(model.Role)) ModelState.AddModelError(nameof(model.Role), "Invalid role.");
        // Prevent administrators from locking themselves out.
        if (model.IsSelf && (!model.IsActive || model.Role != Roles.Administrator))
            ModelState.AddModelError(string.Empty, "You cannot deactivate your own account or remove your own administrator role.");
        // A login that was switched off because its patient record is Inactive or its doctor is archived is
        // switched back on from the Patients / Doctors page only, so the two never disagree.
        if (!user.IsActive && model.IsActive)
        {
            if (await _db.Patients.AnyAsync(p => p.UserId == user.Id && p.AccountStatus != RecordStatus.Active))
                ModelState.AddModelError(string.Empty,
                    "This patient record is inactive. Reactivate the patient under Patients first; that also reactivates this login.");
            if (await _db.Doctors.AnyAsync(d => d.UserId == user.Id && d.IsArchived))
                ModelState.AddModelError(string.Empty,
                    "This doctor is archived. Restore the doctor under Doctors first; that also reactivates this login.");
        }
        // Check the new password BEFORE saving anything, so a rejected password never leaves a half-saved edit.
        if (!string.IsNullOrWhiteSpace(model.NewPassword))
        {
            foreach (var validator in _users.PasswordValidators)
            {
                var check = await validator.ValidateAsync(_users, user, model.NewPassword);
                foreach (var e in check.Errors) ModelState.AddModelError(nameof(model.NewPassword), e.Description);
            }
        }
        if (!ModelState.IsValid) return View(model);

        // All changes below are saved together or not at all.
        await using var tx = await _db.Database.BeginTransactionAsync();

        user.FirstName = model.FirstName.Trim();
        user.LastName = model.LastName.Trim();
        var wasActive = user.IsActive;
        user.IsActive = model.IsActive;
        if (wasActive && !model.IsActive)
        {
            // Block sign-in immediately and invalidate existing cookies.
            await _users.SetLockoutEndDateAsync(user, ApplicationUser.LockedIndefinitely);
            await _users.UpdateSecurityStampAsync(user);
        }
        else if (!wasActive && model.IsActive)
        {
            await _users.SetLockoutEndDateAsync(user, null);
        }
        await _users.UpdateAsync(user);

        string? profileWarning = null;
        var currentRoles = await _users.GetRolesAsync(user);
        if (!currentRoles.Contains(model.Role))
        {
            var removed = await _users.RemoveFromRolesAsync(user, currentRoles);
            var added = removed.Succeeded ? await _users.AddToRoleAsync(user, model.Role) : removed;
            if (!added.Succeeded)
            {
                // Rolls back every change above (the transaction is disposed without a commit).
                foreach (var e in added.Errors) ModelState.AddModelError(nameof(model.Role), e.Description);
                return View(model);
            }
            await _users.UpdateSecurityStampAsync(user);
            profileWarning = await LinkProfileAsync(user, model.Role);
        }

        if (!string.IsNullOrWhiteSpace(model.NewPassword))
        {
            var token = await _users.GeneratePasswordResetTokenAsync(user);
            var reset = await _users.ResetPasswordAsync(user, token, model.NewPassword);
            if (!reset.Succeeded)
            {
                // Rolls back every change above (the transaction is disposed without a commit).
                foreach (var e in reset.Errors) ModelState.AddModelError(nameof(model.NewPassword), e.Description);
                return View(model);
            }
        }
        await tx.CommitAsync();

        await _activity.LogAsync("User Updated", $"Account {user.Email} updated (role {model.Role}, {(user.IsActive ? "active" : "inactive")}).");
        if (profileWarning is not null) Toast($"User account updated. {profileWarning}", "warning");
        else Toast("User account updated.");
        return BackToList(fromReceptionists);
    }

    /// <summary>Clears a lockout caused by too many failed logins.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unlock(string id, bool fromReceptionists = false)
    {
        var user = await _users.FindByIdAsync(id);
        if (user is null) return NotFound();
        if (!user.IsActive)
        {
            Toast("Activate the account first.", "warning");
            return BackToList(fromReceptionists);
        }
        await _users.SetLockoutEndDateAsync(user, null);
        await _users.ResetAccessFailedCountAsync(user);
        Toast($"{user.Email} was unlocked.");
        return BackToList(fromReceptionists);
    }

    /// <summary>Returns the admin to the list the action was opened from.</summary>
    private IActionResult BackToList(bool fromReceptionists) =>
        RedirectToAction(fromReceptionists ? nameof(Receptionists) : nameof(Index));
}
