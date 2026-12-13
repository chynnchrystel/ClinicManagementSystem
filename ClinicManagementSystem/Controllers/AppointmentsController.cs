using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Controllers;

[Authorize]
public class AppointmentsController : AppController
{
    private readonly ApplicationDbContext _db;
    private readonly IAppointmentService _appointments;
    private readonly IUserContextService _me;
    private readonly TimeProvider _clock;

    public AppointmentsController(ApplicationDbContext db, IAppointmentService appointments, IUserContextService me, TimeProvider clock)
    {
        _db = db;
        _appointments = appointments;
        _me = me;
        _clock = clock;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;
    private bool IsStaff => User.IsInRole(Roles.Administrator) || User.IsInRole(Roles.Receptionist);
    private bool IsAdmin => User.IsInRole(Roles.Administrator);
    private bool IsDoctorOnly => User.IsInRole(Roles.Doctor) && !IsStaff;
    private string RoleName => IsAdmin ? Roles.Administrator : User.IsInRole(Roles.Receptionist) ? Roles.Receptionist
        : User.IsInRole(Roles.Doctor) ? Roles.Doctor : Roles.Patient;

    /// <summary>
    /// The core authorization rule for appointment data: staff see everything, doctors only their own
    /// appointments, patients only theirs. Every query below starts from this scope, so changing an
    /// ID in the URL can never reveal someone else's record.
    /// </summary>
    private async Task<IQueryable<Appointment>> ScopedAppointmentsAsync()
    {
        var query = _db.Appointments.AsQueryable();
        if (IsStaff) return query;
        if (User.IsInRole(Roles.Doctor))
        {
            var doctorId = await _me.GetDoctorIdAsync(User);
            return query.Where(a => doctorId != null && a.DoctorId == doctorId);
        }
        var patientId = await _me.GetPatientIdAsync(User);
        return query.Where(a => patientId != null && a.PatientId == patientId);
    }

    // ================================================================== List / filter (AJAX)
    public async Task<IActionResult> Index(AppointmentFilterViewModel filter)
    {
        var scoped = await ScopedAppointmentsAsync();
        var query = scoped.AsNoTracking().Include(a => a.Patient).Include(a => a.Doctor).ThenInclude(d => d!.Specialization)
            .Include(a => a.ConsultationRecord).AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var t = filter.Search.Trim();
            var isId = int.TryParse(t, out var id);
            query = query.Where(a => a.ReasonForVisit.Contains(t)
                                     || (a.Patient!.FirstName + " " + a.Patient.LastName).Contains(t)
                                     || (a.Doctor!.FirstName + " " + a.Doctor.LastName).Contains(t)
                                     || (isId && a.AppointmentId == id));
        }
        if (filter.Status.HasValue) query = query.Where(a => a.Status == filter.Status);
        if (filter.DoctorId.HasValue) query = query.Where(a => a.DoctorId == filter.DoctorId);
        if (filter.DateFrom.HasValue) query = query.Where(a => a.AppointmentDate >= filter.DateFrom.Value.Date);
        if (filter.DateTo.HasValue) query = query.Where(a => a.AppointmentDate <= filter.DateTo.Value.Date);

        // Decide the default view. Explicit choices win; otherwise:
        //  - a date range or a "finished" status (Completed/Cancelled) means the user wants history → all
        //  - everything else → upcoming
        filter.When = filter.When?.ToLowerInvariant() switch
        {
            "past" => "past",
            "all" => "all",
            "upcoming" => "upcoming",
            _ => filter.DateFrom.HasValue || filter.DateTo.HasValue
                 || filter.Status is AppointmentStatus.Completed or AppointmentStatus.Cancelled
                    ? "all" : "upcoming"
        };

        var today = Now.Date;
        IOrderedQueryable<Appointment> ordered = filter.When switch
        {
            // Today counts as upcoming (by date, not time) so doctors can still
            // complete this morning's visits.
            // Overdue items from earlier days stay here too (sorted to the top) so nobody loses them:
            // Pending requests still need rescheduling, Approved/Rescheduled visits still need their consultation.
            "upcoming" => query.Where(a => a.AppointmentDate >= today
                                           || a.Status == AppointmentStatus.Pending
                                           || a.Status == AppointmentStatus.Approved
                                           || a.Status == AppointmentStatus.Rescheduled)
                               .OrderBy(a => a.AppointmentDate).ThenBy(a => a.AppointmentTime),
            "past" => query.Where(a => a.AppointmentDate < today)
                           .OrderByDescending(a => a.AppointmentDate).ThenByDescending(a => a.AppointmentTime),
            _ => query.OrderByDescending(a => a.AppointmentDate).ThenByDescending(a => a.AppointmentTime)
        };

        var statusCounts = await scoped.GroupBy(a => a.Status).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);

        var vm = new AppointmentListViewModel
        {
            Filter = filter,
            Role = RoleName,
            Now = Now,
            StatusCounts = statusCounts,
            Doctors = IsStaff || User.IsInRole(Roles.Patient) ? await DoctorOptions(filter.DoctorId) : Enumerable.Empty<SelectListItem>(),
            Appointments = await PaginatedList<Appointment>.CreateAsync(ordered, filter.Page, PageSize)
        };
        if (IsAjaxRequest) return PartialView("_AppointmentTable", vm);
        return View(vm);
    }

    // ================================================================== Calendar
    public IActionResult Calendar() => View(model: RoleName);

    /// <summary>JSON events for the month calendar (scoped by role).</summary>
    [HttpGet]
    public async Task<IActionResult> CalendarEvents(DateTime start, DateTime end, int? doctorId)
    {
        if ((end - start).TotalDays > 62) end = start.AddDays(62);
        var query = (await ScopedAppointmentsAsync()).AsNoTracking()
            .Where(a => a.AppointmentDate >= start.Date && a.AppointmentDate <= end.Date);
        if (doctorId.HasValue) query = query.Where(a => a.DoctorId == doctorId);

        var showPatient = !User.IsInRole(Roles.Patient) || IsStaff;
        var rows = await query.Select(a => new
        {
            a.AppointmentId,
            a.AppointmentDate,
            a.AppointmentTime,
            a.Status,
            Patient = a.Patient!.FirstName + " " + a.Patient.LastName,
            Doctor = "Dr. " + a.Doctor!.LastName
        }).ToListAsync();

        var now = Now;
        var events = rows.OrderBy(r => r.AppointmentDate).ThenBy(r => r.AppointmentTime).Select(r =>
        {
            var overdue = r.Status is AppointmentStatus.Pending or AppointmentStatus.Approved or AppointmentStatus.Rescheduled
                          && r.AppointmentDate.Date + r.AppointmentTime <= now;
            return new CalendarEvent(
            r.AppointmentId,
            showPatient ? $"{r.Patient} · {r.Doctor}" : r.Doctor,
            r.AppointmentDate.ToString("yyyy-MM-dd"),
            DateTime.Today.Add(r.AppointmentTime).ToString("h:mm tt"),
            overdue ? AppointmentStatusRules.OverdueLabel : r.Status.ToString(),
            overdue ? AppointmentStatusRules.OverdueColorHex : AppointmentStatusRules.ColorHex(r.Status),
            Url.Action(nameof(Details), new { id = r.AppointmentId })!);
        });
        return Json(events);
    }

    // ================================================================== AJAX lookups for booking
    /// <summary>Doctors currently accepting appointments, optionally filtered by specialization.</summary>
    [HttpGet]
    public async Task<IActionResult> AvailableDoctors(int? specializationId)
    {
        var doctors = await _db.Doctors.AsNoTracking()
            .Where(d => !d.IsArchived && d.AvailabilityStatus == AvailabilityStatus.Available
                        && d.Specialization!.Status == RecordStatus.Active
                        && (specializationId == null || d.SpecializationId == specializationId)
                        && d.Schedules.Any(s => s.Status == RecordStatus.Active))
            .OrderBy(d => d.LastName)
            .Select(d => new { d.DoctorId, d.FirstName, d.LastName, Specialization = d.Specialization!.Name, d.ProfileImagePath })
            .ToListAsync();

        // Working days are loaded in a second flat query (nested collection projections are not
        // supported by every MySQL provider) and grouped in memory.
        var ids = doctors.Select(d => d.DoctorId).ToList();
        var days = (await _db.DoctorSchedules.AsNoTracking()
                .Where(s => ids.Contains(s.DoctorId) && s.Status == RecordStatus.Active)
                .Select(s => new { s.DoctorId, s.AvailableDay })
                .ToListAsync())
            .GroupBy(s => s.DoctorId)
            .ToDictionary(g => g.Key, g => g.Select(s => (int)s.AvailableDay).Distinct().OrderBy(x => x).ToList());

        return Json(doctors.Select(d => new
        {
            id = d.DoctorId,
            name = $"Dr. {d.FirstName} {d.LastName}",
            specialization = d.Specialization,
            image = d.ProfileImagePath,
            days = days.GetValueOrDefault(d.DoctorId) ?? new List<int>()
        }));
    }

    /// <summary>Time slots for a doctor on a date, each flagged available or taken.</summary>
    [HttpGet]
    public async Task<IActionResult> AvailableSlots(int doctorId, DateTime date, int? excludeAppointmentId)
    {
        if (date.Date < Now.Date) return Json(new { slots = Array.Empty<object>(), message = "Please choose today or a future date." });

        // Only staff and doctors may exclude an appointment (used when rescheduling / requesting a new time).
        if (!IsStaff && !User.IsInRole(Roles.Doctor)) excludeAppointmentId = null;

        var slots = await _appointments.GetSlotsAsync(doctorId, date, excludeAppointmentId);
        var message = slots.Count == 0
            ? $"The doctor has no schedule on {date:dddd}s. Please pick another date."
            : slots.All(s => !s.IsAvailable) ? "All slots on this date are taken. Please pick another date." : null;
        return Json(new
        {
            slots = slots.Select(s => new { value = s.Value, label = s.Label, available = s.IsAvailable }),
            message
        });
    }

    // ================================================================== Create / request
    [Authorize(Roles = Roles.Administrator + "," + Roles.Receptionist + "," + Roles.Patient), HttpGet]
    public async Task<IActionResult> Create(int? doctorId, int? patientId)
    {
        var vm = new AppointmentCreateViewModel { DoctorId = doctorId, PatientId = patientId, AppointmentDate = Now.Date.AddDays(1) };
        if (doctorId.HasValue)
            vm.SpecializationId = await _db.Doctors.Where(d => d.DoctorId == doctorId).Select(d => (int?)d.SpecializationId).FirstOrDefaultAsync();
        if (!await PrepareCreateForm(vm)) return NoProfile();
        return View(vm);
    }

    [Authorize(Roles = Roles.Administrator + "," + Roles.Receptionist + "," + Roles.Patient), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AppointmentCreateViewModel model)
    {
        if (!await PrepareCreateForm(model)) return NoProfile();
        if (model.IsStaff && model.PatientId is null)
            ModelState.AddModelError(nameof(model.PatientId), "Please select a patient.");
        if (!ModelState.IsValid) return View(model);

        // Staff bookings are confirmed immediately; patient bookings are requests awaiting approval.
        var initial = model.IsStaff ? AppointmentStatus.Approved : AppointmentStatus.Pending;
        var result = await _appointments.CreateAsync(model.PatientId!.Value, model.DoctorId!.Value,
            model.AppointmentDate!.Value, model.GetAppointmentTime(), model.ReasonForVisit, initial, Actor);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(model);
        }
        Toast(model.IsStaff
            ? "Appointment booked and approved."
            : "Your appointment request was submitted. You'll see it as Approved once the clinic confirms it.");
        return RedirectToAction(nameof(Details), new { id = result.Value!.AppointmentId });
    }

    // ================================================================== Details
    public async Task<IActionResult> Details(int id)
    {
        var exists = await _db.Appointments.AnyAsync(a => a.AppointmentId == id);
        if (!exists) return NotFound();

        var appointment = await (await ScopedAppointmentsAsync()).AsNoTracking()
            .Include(a => a.Patient).Include(a => a.Doctor).ThenInclude(d => d!.Specialization)
            .Include(a => a.ConsultationRecord)
            .FirstOrDefaultAsync(a => a.AppointmentId == id);
        if (appointment is null) return Forbid(); // exists, but not yours

        var isDoctor = User.IsInRole(Roles.Doctor);
        var patientInactive = appointment.Patient!.AccountStatus != RecordStatus.Active;
        // Once notes exist the visit took place: it can only be completed (AppointmentService enforces this).
        var hasNotes = appointment.ConsultationRecord is not null;
        var vm = new AppointmentDetailsViewModel
        {
            Appointment = appointment,
            History = await _db.AppointmentHistories.AsNoTracking().Where(h => h.AppointmentId == id)
                .OrderBy(h => h.ChangedAt).ThenBy(h => h.AppointmentHistoryId).ToListAsync(),
            CanApprove = IsStaff && AppointmentStatusRules.CanTransition(appointment.Status, AppointmentStatus.Approved)
                         && appointment.Status != AppointmentStatus.Approved && appointment.ScheduledAt > Now
                         && !appointment.AwaitingPatientConfirmation && !patientInactive,
            CanReject = IsStaff && appointment.Status == AppointmentStatus.Pending && !AppointmentStatusRules.IsOverdue(appointment, Now)
                        && !appointment.AwaitingPatientConfirmation,
            CanAnswerNewTime = User.IsInRole(Roles.Patient) && !IsStaff && appointment.AwaitingPatientConfirmation
                               && appointment.Status == AppointmentStatus.Pending && appointment.ScheduledAt > Now,
            IsOverdue = AppointmentStatusRules.IsOverdue(appointment, Now),
            IsConsultationOverdue = AppointmentStatusRules.IsConsultationOverdue(appointment, Now),
            CanReschedule = IsStaff && !hasNotes && AppointmentStatusRules.CanTransition(appointment.Status, AppointmentStatus.Rescheduled) && !patientInactive,
            // Staff may also cancel a Pending request of an inactive patient: it can no longer be approved or moved.
            CanCancel = !hasNotes
                        && ((IsStaff && AppointmentStatusRules.SlotBlockingStatuses.Contains(appointment.Status)
                             && (appointment.Status != AppointmentStatus.Pending || patientInactive))
                            || (User.IsInRole(Roles.Patient) && AppointmentStatusRules.PatientCanCancel(appointment, Now) && !appointment.AwaitingPatientConfirmation)
                            || (IsDoctorOnly && AppointmentStatusRules.IsConsultationOverdue(appointment, Now))),
            CanRequestReschedule = IsDoctorOnly && !hasNotes && AppointmentStatusRules.IsConsultationOverdue(appointment, Now) && !patientInactive,
            CanMarkNoShow = (IsStaff || IsDoctorOnly) && !hasNotes && AppointmentStatusRules.IsConsultationOverdue(appointment, Now),
            CanComplete = (isDoctor || IsAdmin) && AppointmentStatusRules.CanComplete(appointment, Now) && appointment.Status != AppointmentStatus.Pending,
            CanRecordConsultation = isDoctor && appointment.ConsultationRecord is null
                                    && (appointment.Status == AppointmentStatus.Completed || AppointmentStatusRules.CanComplete(appointment, Now))
                                    && appointment.Status != AppointmentStatus.Pending,
            CanStartConsultationEarly = isDoctor && appointment.ConsultationRecord is null
                                        && AppointmentStatusRules.CanStartEarly(appointment, Now),
            CanViewPatient = IsStaff || isDoctor,
            ConsultationId = appointment.ConsultationRecord?.ConsultationId,
            Now = Now,
            IsStaff = IsStaff,
            IsDoctor = isDoctor && !IsStaff,
            IsPatient = User.IsInRole(Roles.Patient) && !IsStaff,
            SummaryReleased = appointment.ConsultationRecord?.IsReleasedToPatient == true,
            PatientInactive = patientInactive
        };
        return View(vm);
    }

    // ================================================================== Status changes
    /// <summary>Form-post version (non-JS) of the status actions.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(int id, string actionName, string? remarks)
    {
        var result = await ApplyStatusActionAsync(id, actionName, remarks);
        if (result is null) return Forbid();
        Toast(result.Succeeded ? SuccessMessage(actionName) : result.Error!, result.Succeeded ? "success" : "danger");
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>AJAX version – returns JSON. The anti-forgery token is sent in the RequestVerificationToken header.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus([FromBody] StatusUpdateRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(new { success = false, message = "Invalid request." });
        var result = await ApplyStatusActionAsync(request.Id, request.Action, request.Remarks);
        if (result is null) return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "You are not allowed to perform this action." });
        if (!result.Succeeded) return BadRequest(new { success = false, message = result.Error });

        var status = await _db.Appointments.Where(a => a.AppointmentId == request.Id).Select(a => a.Status).FirstAsync();
        return Json(new
        {
            success = true,
            message = SuccessMessage(request.Action),
            status = status.ToString(),
            badgeClass = AppointmentStatusRules.BadgeClass(status)
        });
    }

    /// <summary>
    /// Single place that decides WHO may do WHAT to an appointment. Returns null when the user is
    /// not authorized (→ 403), otherwise the business result.
    /// </summary>
    private async Task<ServiceResult?> ApplyStatusActionAsync(int id, string action, string? remarks)
    {
        var appointment = await (await ScopedAppointmentsAsync()).AsNoTracking().FirstOrDefaultAsync(a => a.AppointmentId == id);
        if (appointment is null)
            return await _db.Appointments.AnyAsync(a => a.AppointmentId == id) ? null : ServiceResult.Fail("Appointment not found.");

        switch (action.ToLowerInvariant())
        {
            // ---- The patient answers a new time proposed by the doctor ----
            case "accept-time":
            case "decline-time":
                if (!User.IsInRole(Roles.Patient) || IsStaff) return null;
                if (!appointment.AwaitingPatientConfirmation || appointment.Status != AppointmentStatus.Pending)
                    return ServiceResult.Fail("There is no new time waiting for your answer.");
                if (action.Equals("accept-time", StringComparison.OrdinalIgnoreCase))
                {
                    if (appointment.ScheduledAt <= Now)
                        return ServiceResult.Fail("The proposed time has already passed. The clinic will contact you with another time.");
                    return await _appointments.ChangeStatusAsync(id, AppointmentStatus.Rescheduled, "Patient accepted new time", remarks, Actor);
                }
                return await _appointments.ChangeStatusAsync(id, AppointmentStatus.Cancelled, "Patient declined new time",
                    "Patient declined the new time" + (string.IsNullOrWhiteSpace(remarks) ? "." : ": " + remarks.Trim()), Actor);

            case "approve":
                if (!IsStaff) return null;
                if (await InactivePatientNameAsync(appointment.PatientId) is { } inactiveName)
                    return ServiceResult.Fail(InactivePatientMessage(inactiveName));
                if (appointment.AwaitingPatientConfirmation)
                    return ServiceResult.Fail("The doctor proposed this new time to the patient. It is waiting for the patient's answer.");
                if (AppointmentStatusRules.IsOverdue(appointment, Now))
                    return ServiceResult.Fail("This request is overdue – it was not approved before its scheduled time. Please reschedule it instead.");
                if (appointment.ScheduledAt <= Now) return ServiceResult.Fail("This appointment time has already passed.");
                if (appointment.Status == AppointmentStatus.Approved) return ServiceResult.Fail("Appointment is already approved.");
                return await _appointments.ChangeStatusAsync(id, AppointmentStatus.Approved, "Approved", remarks, Actor);

            case "reject":
                if (!IsStaff) return null;
                if (appointment.Status != AppointmentStatus.Pending) return ServiceResult.Fail("Only pending requests can be rejected.");
                if (appointment.AwaitingPatientConfirmation)
                    return ServiceResult.Fail("This new time is waiting for the patient's answer.");
                if (AppointmentStatusRules.IsOverdue(appointment, Now))
                    return ServiceResult.Fail("This request is overdue. Please reschedule it to a new time.");
                // ASSUMPTION: the five required statuses have no "Rejected"; a rejected request becomes
                // Cancelled and the history records the action as "Rejected" with the reason.
                return await _appointments.ChangeStatusAsync(id, AppointmentStatus.Cancelled, "Rejected",
                    "Request declined" + (string.IsNullOrWhiteSpace(remarks) ? "." : ": " + remarks.Trim()), Actor);

            case "cancel":
                if (User.IsInRole(Roles.Patient) && !IsStaff)
                {
                    if (!AppointmentStatusRules.PatientCanCancel(appointment, Now))
                        return ServiceResult.Fail("This appointment can no longer be cancelled online. Please contact the clinic.");
                    return await _appointments.ChangeStatusAsync(id, AppointmentStatus.Cancelled, "Cancelled",
                        "Cancelled by patient" + (string.IsNullOrWhiteSpace(remarks) ? "." : ": " + remarks.Trim()), Actor);
                }
                if (IsDoctorOnly)
                {
                    // Doctors may cancel only their own overdue visits (scope already limits to their own),
                    // and must say why – the reason is shown to the patient and the front desk.
                    if (!AppointmentStatusRules.IsConsultationOverdue(appointment, Now))
                        return ServiceResult.Fail("Only overdue visits can be cancelled by the doctor. Please contact the front desk.");
                    if (string.IsNullOrWhiteSpace(remarks))
                        return ServiceResult.Fail("Please enter a reason for the cancellation.");
                    return await _appointments.ChangeStatusAsync(id, AppointmentStatus.Cancelled, "Cancelled",
                        "Cancelled by doctor: " + remarks.Trim(), Actor);
                }
                if (!IsStaff) return null;
                return await _appointments.ChangeStatusAsync(id, AppointmentStatus.Cancelled, "Cancelled", remarks, Actor);

            // The patient did not come to a confirmed visit. Closes the overdue visit so it does not stay
            // "Overdue" forever; it is stored as Cancelled with "No-show" in the history and remarks.
            case "noshow":
                if (!IsStaff && !IsDoctorOnly) return null; // doctors are already limited to their own visits
                if (!AppointmentStatusRules.IsConsultationOverdue(appointment, Now))
                    return ServiceResult.Fail("Only a confirmed visit whose time has passed can be marked as a no-show.");
                return await _appointments.ChangeStatusAsync(id, AppointmentStatus.Cancelled, "No-show",
                    "No-show: the patient did not attend" + (string.IsNullOrWhiteSpace(remarks) ? "." : ". " + remarks.Trim()), Actor);

            case "complete":
                if (!(User.IsInRole(Roles.Doctor) || IsAdmin)) return null;
                if (appointment.Status == AppointmentStatus.Pending) return ServiceResult.Fail("Pending appointments must be approved first.");
                return await _appointments.ChangeStatusAsync(id, AppointmentStatus.Completed, "Completed", remarks, Actor);

            default:
                return ServiceResult.Fail("Unknown action.");
        }
    }

    private static string SuccessMessage(string action) => action.ToLowerInvariant() switch
    {
        "approve" => "Appointment approved.",
        "accept-time" => "New time accepted. Your appointment is confirmed.",
        "decline-time" => "You declined the new time. The appointment was cancelled.",
        "reject" => "Appointment request rejected.",
        "cancel" => "Appointment cancelled.",
        "complete" => "Appointment marked as completed.",
        "noshow" => "Marked as a no-show. The visit is closed.",
        _ => "Appointment updated."
    };

    // ================================================================== Reschedule
    // Staff reschedule directly. A doctor may only *request* a new time for their own overdue visit:
    // the appointment moves to the chosen slot as Pending and the front desk confirms it.
    [Authorize(Roles = Roles.Clinical), HttpGet]
    public async Task<IActionResult> Reschedule(int id)
    {
        var a = await LoadForRescheduleAsync(id);
        if (a is null) return await _db.Appointments.AnyAsync(x => x.AppointmentId == id) ? Forbid() : NotFound();
        var denied = RescheduleDeniedReason(a);
        if (denied is not null)
        {
            Toast(denied, "danger");
            return RedirectToAction(nameof(Details), new { id });
        }
        return View(BuildRescheduleVm(a, new RescheduleViewModel { NewDate = a.AppointmentDate < Now.Date ? Now.Date : a.AppointmentDate }));
    }

    [Authorize(Roles = Roles.Clinical), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reschedule(int id, RescheduleViewModel model)
    {
        if (id != model.AppointmentId) return BadRequest();
        var a = await LoadForRescheduleAsync(id);
        if (a is null) return await _db.Appointments.AnyAsync(x => x.AppointmentId == id) ? Forbid() : NotFound();
        var denied = RescheduleDeniedReason(a);
        if (denied is not null)
        {
            Toast(denied, "danger");
            return RedirectToAction(nameof(Details), new { id });
        }
        if (IsDoctorOnly && string.IsNullOrWhiteSpace(model.Remarks))
            ModelState.AddModelError(nameof(model.Remarks), "Please enter a reason for the new time.");
        if (!ModelState.IsValid) return View(BuildRescheduleVm(a, model));

        var result = await _appointments.RescheduleAsync(id, model.NewDate!.Value, TimeSpan.Parse(model.NewTime!), model.Remarks, Actor,
            asRequest: IsDoctorOnly);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            return View(BuildRescheduleVm(a, model));
        }
        Toast(IsDoctorOnly ? "Reschedule request sent to the patient. They will accept or decline the new time." : "Appointment rescheduled.");
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<Appointment?> LoadForRescheduleAsync(int id) =>
        await (await ScopedAppointmentsAsync()).AsNoTracking().Include(x => x.Patient).Include(x => x.Doctor)
            .Include(x => x.ConsultationRecord).FirstOrDefaultAsync(x => x.AppointmentId == id);

    /// <summary>Null when the current user may reschedule (staff) or request a new time (doctor) for this appointment.</summary>
    private string? RescheduleDeniedReason(Appointment a)
    {
        if (a.Patient is { AccountStatus: not RecordStatus.Active } inactive) return InactivePatientMessage(inactive.FullName);
        if (a.ConsultationRecord is not null && !AppointmentStatusRules.IsFinal(a.Status))
            return "A consultation is already recorded for this visit, so it cannot be moved to a new time.";
        if (IsDoctorOnly)
            return AppointmentStatusRules.IsConsultationOverdue(a, Now) ? null
                : "You can request a new time only for an overdue visit. Please contact the front desk.";
        return AppointmentStatusRules.CanTransition(a.Status, AppointmentStatus.Rescheduled) ? null
            : $"A {a.Status} appointment cannot be rescheduled.";
    }

    private RescheduleViewModel BuildRescheduleVm(Appointment a, RescheduleViewModel vm)
    {
        vm.IsDoctorRequest = IsDoctorOnly;
        vm.AppointmentId = a.AppointmentId;
        vm.DoctorId = a.DoctorId;
        vm.PatientName = a.Patient!.FullName;
        vm.DoctorName = a.Doctor!.FullName;
        vm.CurrentDate = a.AppointmentDate;
        vm.CurrentTime = a.AppointmentTime;
        return vm;
    }

    // ================================================================== helpers
    private static string InactivePatientMessage(string patientName) =>
        $"{patientName}'s patient record is inactive, so this visit cannot be moved or approved. " +
        "Reactivate the patient under Patients first, or cancel this visit.";

    private Task<string?> InactivePatientNameAsync(int patientId) =>
        _db.Patients.AsNoTracking().Where(p => p.PatientId == patientId && p.AccountStatus != RecordStatus.Active)
            .Select(p => p.FirstName + " " + p.LastName).FirstOrDefaultAsync();

    /// <summary>Fills the booking form. Returns false only for a patient login with no linked patient record.</summary>
    private async Task<bool> PrepareCreateForm(AppointmentCreateViewModel vm)
    {
        vm.IsStaff = IsStaff;
        if (vm.IsStaff)
        {
            vm.Patients = await _db.Patients.AsNoTracking().Where(p => p.AccountStatus == RecordStatus.Active)
                .OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
                .Select(p => new SelectListItem($"{p.LastName}, {p.FirstName} (#{p.PatientId})", p.PatientId.ToString(), p.PatientId == vm.PatientId))
                .ToListAsync();
        }
        else
        {
            // Patients always book for themselves – any posted PatientId is ignored.
            var patientId = await _me.GetPatientIdAsync(User);
            if (patientId is null) return false;
            vm.PatientId = patientId;
            vm.PatientName = await _db.Patients.Where(p => p.PatientId == patientId).Select(p => p.FirstName + " " + p.LastName).FirstAsync();
        }
        vm.Specializations = await _db.Specializations.AsNoTracking().Where(s => s.Status == RecordStatus.Active)
            .OrderBy(s => s.Name).Select(s => new SelectListItem(s.Name, s.SpecializationId.ToString(), s.SpecializationId == vm.SpecializationId))
            .ToListAsync();
        vm.Doctors = await _db.Doctors.AsNoTracking()
            .Where(d => !d.IsArchived && d.AvailabilityStatus == AvailabilityStatus.Available && d.Specialization!.Status == RecordStatus.Active
                        && (vm.SpecializationId == null || d.SpecializationId == vm.SpecializationId))
            .OrderBy(d => d.LastName)
            .Select(d => new SelectListItem("Dr. " + d.FirstName + " " + d.LastName, d.DoctorId.ToString(), d.DoctorId == vm.DoctorId))
            .ToListAsync();
        return true;
    }

    private async Task<IEnumerable<SelectListItem>> DoctorOptions(int? selected) =>
        await _db.Doctors.AsNoTracking().Where(d => !d.IsArchived).OrderBy(d => d.LastName)
            .Select(d => new SelectListItem("Dr. " + d.FirstName + " " + d.LastName, d.DoctorId.ToString(), d.DoctorId == selected))
            .ToListAsync();
}
