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
public class AccountController : AppController
{
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly UserManager<ApplicationUser> _users;
    private readonly ApplicationDbContext _db;
    private readonly IActivityLogService _activity;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<AccountController> _logger;
    private readonly TimeProvider _clock;
    private readonly ILoginAttemptTracker _attempts;

    public AccountController(SignInManager<ApplicationUser> signIn, UserManager<ApplicationUser> users,
        ApplicationDbContext db, IActivityLogService activity, IWebHostEnvironment env, ILogger<AccountController> logger,
        TimeProvider clock, ILoginAttemptTracker attempts)
    {
        _attempts = attempts;
        _clock = clock;
        _signIn = signIn;
        _users = users;
        _db = db;
        _activity = activity;
        _env = env;
        _logger = logger;
    }

    // ------------------------------------------------------------------ Login
    /// <summary>
    /// The same response for every failed sign-in: unknown e-mail, wrong password, wrong role tab or locked
    /// account. A separate "locked" message would reveal that the account exists, so from the 4th failure
    /// the lockout rule is added instead, for any typed e-mail (see LoginAttemptTracker).
    /// </summary>
    private IActionResult LoginFailed(LoginViewModel model)
    {
        var message = "Invalid email, password, or selected role.";
        if (_attempts.RecordFailure(model.Email))
            message += " After 5 failed attempts, sign-in is locked for 10 minutes.";
        ModelState.AddModelError(string.Empty, message);
        return View(model);
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Dashboard");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _users.FindByEmailAsync(model.Email);
        // Only say "deactivated" to someone who knows the password; anyone else gets the same generic
        // error as for an unknown email, so the login form can't be used to probe which accounts exist.
        if (user is not null && !user.IsActive && await _users.CheckPasswordAsync(user, model.Password))
        {
            ModelState.AddModelError(string.Empty, "This account has been deactivated. Please contact the clinic.");
            return View(model);
        }

        // The role tabs are only a UI choice; enforce the selected role here on the server.
        // "Clinical" includes doctors and receptionists, while Admin and Patient are separate.
        var matchesSelectedRole = false;
        if (user is not null)
        {
            matchesSelectedRole = model.SelectedRole switch
            {
                "Clinical" => await _users.IsInRoleAsync(user, Roles.Doctor)
                              || await _users.IsInRoleAsync(user, Roles.Receptionist),
                "Admin" => await _users.IsInRoleAsync(user, Roles.Administrator),
                "Patient" => await _users.IsInRoleAsync(user, Roles.Patient),
                _ => false
            };
        }
        if (!matchesSelectedRole) return LoginFailed(model);

        // lockoutOnFailure: 5 wrong passwords lock the account for 10 minutes (see Program.cs).
        var result = await _signIn.PasswordSignInAsync(user!, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            _attempts.Reset(model.Email);
            await _activity.LogAsync("Login", $"{user!.Email} signed in.", actor: user.Email);
            // Only redirect to local URLs (prevents open-redirect attacks).
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return LocalRedirect(model.ReturnUrl);
            return RedirectToAction("Index", "Dashboard"); // Dashboard routes each role to its own view
        }

        // Wrong password or locked account: not told apart.
        return LoginFailed(model);
    }

    // ------------------------------------------------------------------ Register (patients)
    [AllowAnonymous, HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Dashboard");
        return View(new RegisterViewModel());
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        var now = _clock.Now();
        if (model.DateOfBirth > now.Date)
            ModelState.AddModelError(nameof(model.DateOfBirth), "Date of birth cannot be in the future.");
        if (!ModelState.IsValid) return View(model);

        // The front desk may already have registered this person (walk-in) with the same e-mail.
        // Link that record instead of creating a duplicate – but only when last name and date of birth
        // also match: e-mail is not verified, so e-mail alone must never hand over someone's medical history.
        // A deactivated record is not linked either: only the clinic can reactivate it.
        var email = model.Email.Trim();
        var existing = await _db.Patients.Where(p => p.Email == email).ToListAsync();
        var toLink = existing.FirstOrDefault(p => p.UserId == null && p.AccountStatus == RecordStatus.Active
            && string.Equals(p.LastName.Trim(), model.LastName.Trim(), StringComparison.OrdinalIgnoreCase)
            && p.DateOfBirth.Date == model.DateOfBirth!.Value.Date);
        if (toLink is null && existing.Count > 0)
        {
            ModelState.AddModelError(string.Empty,
                "The clinic already has a patient record with this email address. Please contact the clinic so they can link your account.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            CreatedAt = now,
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FirstName = model.FirstName.Trim(),
            LastName = model.LastName.Trim(),
            PhoneNumber = model.ContactNumber.Trim()
        };

        // Identity + Patient row are created in one transaction so neither can exist without the other.
        await using var tx = await _db.Database.BeginTransactionAsync();
        var result = await _users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }
        var role = await _users.AddToRoleAsync(user, Roles.Patient);
        if (!role.Succeeded)
        {
            // Returning without a commit rolls back the new login as well.
            foreach (var e in role.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }

        if (toLink is not null)
        {
            // Keep the clinic's record (and its history); just attach the new login to it.
            toLink.UserId = user.Id;
        }
        else
        {
            _db.Patients.Add(new Patient
            {
                UserId = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email,
                DateOfBirth = model.DateOfBirth!.Value.Date,
                Gender = model.Gender!.Value,
                ContactNumber = model.ContactNumber.Trim(),
                RegistrationDate = now
            });
        }
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await _activity.LogAsync("Patient Registered",
            toLink is not null ? $"{user.FullName} created an account linked to existing patient #{toLink.PatientId}."
                               : $"{user.FullName} created a patient account.",
            "Patient", toLink?.PatientId, user.Email);
        await _signIn.SignInAsync(user, isPersistent: false);
        Toast($"Welcome, {user.FirstName}! Your patient account is ready.");
        return RedirectToAction("Index", "Dashboard");
    }

    // ------------------------------------------------------------------ Logout
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _activity.LogAsync("Logout", $"{User.Identity?.Name} signed out.");
        await _signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    // ------------------------------------------------------------------ Forgot / reset password
    [AllowAnonymous, HttpGet]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var vm = new ForgotPasswordConfirmationViewModel();
        var user = await _users.FindByEmailAsync(model.Email);
        if (user is not null && user.IsActive)
        {
            var token = await _users.GeneratePasswordResetTokenAsync(user);
            var link = Url.Action(nameof(ResetPassword), "Account", new { email = user.Email, token }, Request.Scheme);
            // ASSUMPTION: no e-mail (SMTP) service is part of this project. In Development the link is
            // shown on screen for demonstration; in Production it is only written to the server log.
            _logger.LogInformation("Password reset link generated for {Email}", user.Email);
            if (_env.IsDevelopment()) vm.DevelopmentResetLink = link;
        }
        // Same response whether or not the account exists (no account enumeration).
        return View("ForgotPasswordConfirmation", vm);
    }

    [AllowAnonymous, HttpGet]
    public IActionResult ResetPassword(string? email, string? token)
    {
        if (string.IsNullOrEmpty(token)) return BadRequest("A token is required to reset the password.");
        return View(new ResetPasswordViewModel { Email = email ?? string.Empty, Token = token });
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await _users.FindByEmailAsync(model.Email);
        // An unknown email gets the same answer as a bad link, so the page does not reveal who has an account.
        var result = user is null
            ? IdentityResult.Failed(_users.ErrorDescriber.InvalidToken())
            : await _users.ResetPasswordAsync(user, model.Token, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }
        await _activity.LogAsync("Password Reset", $"{user!.Email} reset their password.", actor: user.Email);
        return View("ResetPasswordConfirmation");
    }

    // ------------------------------------------------------------------ Change password (signed in)
    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();

        var result = await _users.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }
        await _signIn.RefreshSignInAsync(user);
        Toast("Your password has been changed.");
        return RedirectToAction("Index", "Dashboard");
    }
}
