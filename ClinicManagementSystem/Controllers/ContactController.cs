using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Controllers;

public class ContactController : AppController
{
    private readonly ApplicationDbContext _db;
    private readonly IActivityLogService _activity;
    private readonly TimeProvider _clock;

    public ContactController(ApplicationDbContext db, IActivityLogService activity, TimeProvider clock)
    {
        _db = db;
        _activity = activity;
        _clock = clock;
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Index()
    {
        var vm = new ContactViewModel();
        if (User.Identity?.IsAuthenticated == true) vm.Email = User.Identity.Name ?? string.Empty;
        return View(vm);
    }

    /// <summary>Stores the message in the database; staff read it under Contact → Messages.</summary>
    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting(RateLimitPolicies.ContactForm)]
    public async Task<IActionResult> Index(ContactViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        _db.ContactMessages.Add(new ContactMessage
        {
            Name = model.Name.Trim(),
            Email = model.Email.Trim(),
            Subject = model.Subject.Trim(),
            Message = model.Message.Trim(),
            SubmittedAt = _clock.Now()
        });
        await _db.SaveChangesAsync();
        await _activity.LogAsync("Contact Message", $"New message from {model.Name.Trim()}: {model.Subject.Trim()}", actor: model.Email.Trim());

        Toast("Thank you! Your message has been sent. We'll get back to you soon.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Staff)]
    public async Task<IActionResult> Messages() =>
        View(await _db.ContactMessages.AsNoTracking().OrderByDescending(m => m.SubmittedAt).Take(100).ToListAsync());

    [Authorize(Roles = Roles.Staff), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id)
    {
        var msg = await _db.ContactMessages.FindAsync(id);
        if (msg is null) return NotFound();
        msg.IsRead = !msg.IsRead;
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Messages));
    }
}
