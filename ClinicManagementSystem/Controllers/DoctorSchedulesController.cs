using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Controllers;

/// <summary>
/// Weekly availability. Administrators manage every doctor's schedule; doctors manage only their own;
/// receptionists can view (to help patients pick times).
/// </summary>
[Authorize(Roles = Roles.Clinical)]
public class DoctorSchedulesController : AppController
{
    private readonly ApplicationDbContext _db;
    private readonly IScheduleService _schedules;
    private readonly IUserContextService _me;
    private readonly IActivityLogService _activity;

    public DoctorSchedulesController(ApplicationDbContext db, IScheduleService schedules, IUserContextService me, IActivityLogService activity)
    {
        _db = db;
        _schedules = schedules;
        _me = me;
        _activity = activity;
    }

    private bool IsAdmin => User.IsInRole(Roles.Administrator);
    private bool IsDoctorOnly => User.IsInRole(Roles.Doctor) && !IsAdmin && !User.IsInRole(Roles.Receptionist);

    public async Task<IActionResult> Index(int? doctorId)
    {
        if (IsDoctorOnly)
        {
            doctorId = await _me.GetDoctorIdAsync(User); // doctors can only see their own week
            if (doctorId is null) return NoProfile();
        }

        var doctors = await DoctorOptions(doctorId);
        doctorId ??= int.TryParse(doctors.FirstOrDefault()?.Value, out var first) ? first : null;

        var vm = new WeeklyScheduleViewModel
        {
            SelectedDoctorId = doctorId,
            Doctors = await DoctorOptions(doctorId),
            CanChooseDoctor = !IsDoctorOnly,
            CanManage = IsAdmin || IsDoctorOnly,
            Schedules = doctorId is null ? new() : await _db.DoctorSchedules.AsNoTracking()
                .Where(s => s.DoctorId == doctorId).OrderBy(s => s.StartTime).ToListAsync()
        };
        return View(vm);
    }

    [Authorize(Roles = Roles.AdminOrDoctor), HttpGet]
    public async Task<IActionResult> Create(int? doctorId)
    {
        if (!IsAdmin && await _me.GetDoctorIdAsync(User) is null) return NoProfile();
        var vm = new ScheduleFormViewModel { DoctorId = doctorId, StartTime = new(9, 0, 0), EndTime = new(12, 0, 0) };
        if (!await PrepareForm(vm)) return Forbid();
        return View(vm);
    }

    [Authorize(Roles = Roles.AdminOrDoctor), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ScheduleFormViewModel model)
    {
        if (!await PrepareForm(model)) return Forbid();
        if (!ModelState.IsValid) return View(model);

        var schedule = new DoctorSchedule();
        Apply(model, schedule);
        var check = await _schedules.ValidateAsync(schedule); // overlap + time-order rules
        if (!check.Succeeded)
        {
            ModelState.AddModelError(string.Empty, check.Error!);
            return View(model);
        }

        _db.DoctorSchedules.Add(schedule);
        await _db.SaveChangesAsync();
        await _activity.LogAsync("Schedule Added", $"{schedule.AvailableDay} {Fmt(schedule.StartTime)}–{Fmt(schedule.EndTime)} added for doctor #{schedule.DoctorId}.", "DoctorSchedule", schedule.ScheduleId);
        Toast("Schedule added.");
        return RedirectToAction(nameof(Index), new { doctorId = schedule.DoctorId });
    }

    [Authorize(Roles = Roles.AdminOrDoctor), HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var s = await _db.DoctorSchedules.AsNoTracking().FirstOrDefaultAsync(x => x.ScheduleId == id);
        if (s is null) return NotFound();
        var vm = new ScheduleFormViewModel
        {
            ScheduleId = s.ScheduleId,
            DoctorId = s.DoctorId,
            AvailableDay = s.AvailableDay,
            StartTime = s.StartTime,
            EndTime = s.EndTime,
            SlotDurationMinutes = s.SlotDurationMinutes,
            Status = s.Status
        };
        if (!await PrepareForm(vm)) return Forbid();
        return View(vm);
    }

    [Authorize(Roles = Roles.AdminOrDoctor), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ScheduleFormViewModel model)
    {
        if (id != model.ScheduleId) return BadRequest();
        var schedule = await _db.DoctorSchedules.FindAsync(id);
        if (schedule is null) return NotFound();
        if (!await CanManageDoctor(schedule.DoctorId)) return Forbid();
        if (!await PrepareForm(model)) return Forbid();
        if (!ModelState.IsValid) return View(model);

        Apply(model, schedule);
        var check = await _schedules.ValidateAsync(schedule);
        if (!check.Succeeded)
        {
            ModelState.AddModelError(string.Empty, check.Error!);
            return View(model);
        }
        await _db.SaveChangesAsync();
        await _activity.LogAsync("Schedule Updated", $"Schedule #{id} updated.", "DoctorSchedule", id);
        await ToastWithStrandedCheckAsync(schedule.DoctorId, "Schedule updated.", "success");
        return RedirectToAction(nameof(Index), new { doctorId = schedule.DoctorId });
    }

    /// <summary>Activate / deactivate a schedule block (re-activation is checked for overlaps).</summary>
    [Authorize(Roles = Roles.AdminOrDoctor), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        var schedule = await _db.DoctorSchedules.FindAsync(id);
        if (schedule is null) return NotFound();
        if (!await CanManageDoctor(schedule.DoctorId)) return Forbid();

        schedule.Status = schedule.Status == RecordStatus.Active ? RecordStatus.Inactive : RecordStatus.Active;
        if (schedule.Status == RecordStatus.Active)
        {
            var check = await _schedules.ValidateAsync(schedule);
            if (!check.Succeeded)
            {
                Toast(check.Error!, "danger");
                return RedirectToAction(nameof(Index), new { doctorId = schedule.DoctorId });
            }
        }
        await _db.SaveChangesAsync();
        await _activity.LogAsync(schedule.Status == RecordStatus.Active ? "Schedule Activated" : "Schedule Deactivated",
            $"Schedule #{id} ({schedule.AvailableDay}) is now {schedule.Status}.", "DoctorSchedule", id);
        await ToastWithStrandedCheckAsync(schedule.DoctorId,
            $"Schedule {(schedule.Status == RecordStatus.Active ? "activated" : "deactivated")}.",
            schedule.Status == RecordStatus.Active ? "success" : "warning");
        return RedirectToAction(nameof(Index), new { doctorId = schedule.DoctorId });
    }

    /// <summary>
    /// Existing appointments are never moved automatically, so after a change tell staff how many
    /// upcoming appointments now fall outside the doctor's schedule and need rescheduling.
    /// </summary>
    private async Task ToastWithStrandedCheckAsync(int doctorId, string message, string type)
    {
        var stranded = await _schedules.CountAppointmentsOutsideScheduleAsync(doctorId);
        if (stranded == 0) Toast(message, type);
        else Toast($"{message} {stranded} upcoming appointment(s) are now outside this doctor's schedule. " +
                   "Open Appointments, filter by this doctor, and reschedule or cancel them.", "warning");
    }

    // ------------------------------------------------------------------ helpers
    private async Task<bool> CanManageDoctor(int doctorId)
    {
        if (IsAdmin) return true;
        return User.IsInRole(Roles.Doctor) && await _me.GetDoctorIdAsync(User) == doctorId;
    }

    /// <summary>Fills dropdowns and enforces that doctors can only target themselves.</summary>
    private async Task<bool> PrepareForm(ScheduleFormViewModel vm)
    {
        if (!IsAdmin)
        {
            var mine = await _me.GetDoctorIdAsync(User);
            if (mine is null) return false;
            if (vm.DoctorId.HasValue && vm.DoctorId != mine) return false; // tampered DoctorId
            vm.DoctorId = mine;
            vm.CanChooseDoctor = false;
            vm.DoctorName = await _db.Doctors.Where(d => d.DoctorId == mine).Select(d => "Dr. " + d.FirstName + " " + d.LastName).FirstAsync();
            ModelState.Remove(nameof(vm.DoctorId));
        }
        else
        {
            vm.CanChooseDoctor = true;
            vm.Doctors = await DoctorOptions(vm.DoctorId);
        }
        return true;
    }

    private static void Apply(ScheduleFormViewModel m, DoctorSchedule s)
    {
        s.DoctorId = m.DoctorId!.Value;
        s.AvailableDay = m.AvailableDay!.Value;
        s.StartTime = m.StartTime!.Value;
        s.EndTime = m.EndTime!.Value;
        s.SlotDurationMinutes = m.SlotDurationMinutes;
        s.Status = m.Status;
    }

    private async Task<List<SelectListItem>> DoctorOptions(int? selected) =>
        await _db.Doctors.AsNoTracking().Include(d => d.Specialization).Where(d => !d.IsArchived)
            .OrderBy(d => d.LastName)
            .Select(d => new SelectListItem($"Dr. {d.FirstName} {d.LastName} — {d.Specialization!.Name}", d.DoctorId.ToString(), d.DoctorId == selected))
            .ToListAsync();

    private static string Fmt(TimeSpan t) => DateTime.Today.Add(t).ToString("h:mm tt");
}
