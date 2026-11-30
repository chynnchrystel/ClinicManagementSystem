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

    public UsersController(UserManager<ApplicationUser> users, ApplicationDbContext db, IActivityLogService activity)
    {
        _users = users;
        _db = db;
        _activity = activity;
    }

    public async Task<IActionResult> Index(string? search, string? role)
    {
        var query = _users.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var t = search.Trim();
            query = query.Where(u => u.FirstName.Contains(t) || u.LastName.Contains(t) || u.Email!.Contains(t));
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
            Id = u.Id, FullName = u.FullName, Email = u.Email ?? "", IsActive = u.IsActive, CreatedAt = u.CreatedAt,
            IsLockedOut = u.LockoutEnd.HasValue && u.LockoutEnd > DateTimeOffset.UtcNow,
            Role = roleMap.FirstOrDefault(r => r.UserId == u.Id)?.Name ?? "—",
            LinkedProfile = doctorLinks.FirstOrDefault(d => d.UserId == u.Id) is { } d ? $"Doctor #{d.DoctorId}"
                : patientLinks.FirstOrDefault(p => p.UserId == u.Id) is { } p ? $"Patient #{p.PatientId}" : null
        });
        if (!string.IsNullOrEmpty(role)) items = items.Where(i => i.Role == role);

        return View(new UserListViewModel { Users = items.ToList(), Search = search, Role = role });
    }

    [HttpGet]
    public IActionResult Create() => View(new UserCreateViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserCreateViewModel model)
    {
        if (!Roles.All.Contains(model.Role)) ModelState.AddModelError(nameof(model.Role), "Invalid role.");
        if (!ModelState.IsValid) return View(model);

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(), Email = model.Email.Trim(), EmailConfirmed = true,
            FirstName = model.FirstName.Trim(), LastName = model.LastName.Trim()
        };
        await using var tx = await _db.Database.BeginTransactionAsync();
        var result = await _users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }
        await _users.AddToRoleAsync(user, model.Role);

        // A Patient login needs a matching patient record; link an existing one by e-mail or create a stub.
        if (model.Role == Roles.Patient)
        {
            var existing = await _db.Patients.FirstOrDefaultAsync(p => p.Email == user.Email && p.UserId == null);
            if (existing is not null) existing.UserId = user.Id;
            else _db.Patients.Add(new Patient
            {
                UserId = user.Id, FirstName = user.FirstName, LastName = user.LastName, Email = user.Email,
                ContactNumber = "N/A", DateOfBirth = new DateTime(2000, 1, 1), Gender = Gender.PreferNotToSay
            });
            await _db.SaveChangesAsync();
        }
        // A Doctor login is linked to an existing doctor profile with the same e-mail, if any.
        if (model.Role == Roles.Doctor)
        {
            var doctor = await _db.Doctors.FirstOrDefaultAsync(d => d.Email == user.Email && d.UserId == null);
            if (doctor is not null)
            {
                doctor.UserId = user.Id;
                await _db.SaveChangesAsync();
            }
            else Toast("Doctor account created. Note: no doctor profile with this email exists yet – create one under Doctors.", "warning");
        }
        await tx.CommitAsync();

        await _activity.LogAsync("User Created", $"{model.Role} account created for {user.Email}.");
        if (TempData["ToastMessage"] is null) Toast($"{model.Role} account created for {user.Email}.");
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var user = await _users.FindByIdAsync(id);
        if (user is null) return NotFound();
        var roles = await _users.GetRolesAsync(user);
        return View(new UserEditViewModel
        {
            Id = user.Id, FirstName = user.FirstName, LastName = user.LastName, Email = user.Email ?? "",
            Role = roles.FirstOrDefault() ?? Roles.Patient, IsActive = user.IsActive,
            IsSelf = user.Id == _users.GetUserId(User)
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, UserEditViewModel model)
    {
        if (id != model.Id) return BadRequest();
        var user = await _users.FindByIdAsync(id);
        if (user is null) return NotFound();
        model.Email = user.Email ?? "";
        model.IsSelf = user.Id == _users.GetUserId(User);

        if (!Roles.All.Contains(model.Role)) ModelState.AddModelError(nameof(model.Role), "Invalid role.");
        // Prevent administrators from locking themselves out.
        if (model.IsSelf && (!model.IsActive || model.Role != Roles.Administrator))
            ModelState.AddModelError(string.Empty, "You cannot deactivate your own account or remove your own administrator role.");
        if (!ModelState.IsValid) return View(model);

        user.FirstName = model.FirstName.Trim();
        user.LastName = model.LastName.Trim();
        var wasActive = user.IsActive;
        user.IsActive = model.IsActive;
        if (wasActive && !model.IsActive)
        {
            // Block sign-in immediately and invalidate existing cookies.
            await _users.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            await _users.UpdateSecurityStampAsync(user);
        }
        else if (!wasActive && model.IsActive)
        {
            await _users.SetLockoutEndDateAsync(user, null);
        }
        await _users.UpdateAsync(user);

        var currentRoles = await _users.GetRolesAsync(user);
        if (!currentRoles.Contains(model.Role))
        {
            await _users.RemoveFromRolesAsync(user, currentRoles);
            await _users.AddToRoleAsync(user, model.Role);
            await _users.UpdateSecurityStampAsync(user);
        }

        if (!string.IsNullOrWhiteSpace(model.NewPassword))
        {
            var token = await _users.GeneratePasswordResetTokenAsync(user);
            var reset = await _users.ResetPasswordAsync(user, token, model.NewPassword);
            if (!reset.Succeeded)
            {
                foreach (var e in reset.Errors) ModelState.AddModelError(nameof(model.NewPassword), e.Description);
                return View(model);
            }
        }

        await _activity.LogAsync("User Updated", $"Account {user.Email} updated (role {model.Role}, {(user.IsActive ? "active" : "inactive")}).");
        Toast("User account updated.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Clears a lockout caused by too many failed logins.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Unlock(string id)
    {
        var user = await _users.FindByIdAsync(id);
        if (user is null) return NotFound();
        if (!user.IsActive)
        {
            Toast("Activate the account first.", "warning");
            return RedirectToAction(nameof(Index));
        }
        await _users.SetLockoutEndDateAsync(user, null);
        await _users.ResetAccessFailedCountAsync(user);
        Toast($"{user.Email} was unlocked.");
        return RedirectToAction(nameof(Index));
    }
}
