using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Controllers;

[Authorize]
public class SpecializationsController : AppController
{
    private readonly ApplicationDbContext _db;
    private readonly IActivityLogService _activity;

    public SpecializationsController(ApplicationDbContext db, IActivityLogService activity)
    {
        _db = db;
        _activity = activity;
    }

    private bool IsAdmin => User.IsInRole(Roles.Administrator);

    public async Task<IActionResult> Index(string? search, RecordStatus? status)
    {
        var query = _db.Specializations.AsNoTracking().Include(s => s.Doctors).AsQueryable();
        if (!IsAdmin) query = query.Where(s => s.Status == RecordStatus.Active); // others see only active ones
        else if (status.HasValue) query = query.Where(s => s.Status == status);
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(s => s.Name.Contains(search.Trim()) || (s.Description != null && s.Description.Contains(search.Trim())));

        ViewBag.Search = search;
        ViewBag.Status = status;
        ViewBag.CanManage = IsAdmin;
        return View(await query.OrderBy(s => s.Name).ToListAsync());
    }

    [Authorize(Roles = Roles.Administrator), HttpGet]
    public IActionResult Create() => View(new Specialization());

    [Authorize(Roles = Roles.Administrator), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name,Description,Status")] Specialization model)
    {
        await ValidateUniqueName(model);
        if (!ModelState.IsValid) return View(model);

        model.Name = model.Name.Trim();
        _db.Specializations.Add(model);
        await _db.SaveChangesAsync();
        await _activity.LogAsync("Specialization Added", $"Specialization '{model.Name}' was created.", "Specialization", model.SpecializationId);
        Toast($"Specialization '{model.Name}' created.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Administrator), HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var spec = await _db.Specializations.FindAsync(id);
        return spec is null ? NotFound() : View(spec);
    }

    [Authorize(Roles = Roles.Administrator), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("SpecializationId,Name,Description,Status")] Specialization model)
    {
        if (id != model.SpecializationId) return BadRequest();
        var spec = await _db.Specializations.FindAsync(id);
        if (spec is null) return NotFound();

        await ValidateUniqueName(model);
        if (!ModelState.IsValid) return View(model);

        spec.Name = model.Name.Trim();
        spec.Description = model.Description?.Trim();
        spec.Status = model.Status;
        await _db.SaveChangesAsync();
        await _activity.LogAsync("Specialization Updated", $"Specialization '{spec.Name}' was updated.", "Specialization", id);
        Toast("Specialization updated.");
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Administrator), HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var spec = await _db.Specializations.AsNoTracking().Include(s => s.Doctors).FirstOrDefaultAsync(s => s.SpecializationId == id);
        return spec is null ? NotFound() : View(spec);
    }

    /// <summary>Deletes an unused specialization, or deactivates it when doctors still reference it.</summary>
    [Authorize(Roles = Roles.Administrator), HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var spec = await _db.Specializations.FindAsync(id);
        if (spec is null) return NotFound();

        if (await _db.Doctors.AnyAsync(d => d.SpecializationId == id))
        {
            spec.Status = RecordStatus.Inactive;
            await _db.SaveChangesAsync();
            await _activity.LogAsync("Specialization Deactivated", $"'{spec.Name}' was deactivated (doctors assigned).", "Specialization", id);
            Toast($"'{spec.Name}' still has doctors assigned, so it was deactivated instead of deleted.", "warning");
        }
        else
        {
            _db.Specializations.Remove(spec);
            await _db.SaveChangesAsync();
            await _activity.LogAsync("Specialization Deleted", $"'{spec.Name}' was deleted.", "Specialization", id);
            Toast($"'{spec.Name}' was deleted.");
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateUniqueName(Specialization model)
    {
        var name = model.Name?.Trim() ?? string.Empty;
        if (await _db.Specializations.AnyAsync(s => s.Name == name && s.SpecializationId != model.SpecializationId))
            ModelState.AddModelError(nameof(model.Name), "A specialization with this name already exists.");
    }
}
