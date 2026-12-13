using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using ClinicManagementSystem.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Controllers;

/// <summary>
/// Consultation records are confidential:
///  * Doctors create/edit their own records and can read the history of patients assigned to them.
///  * Administrators can read records (oversight) but not edit clinical notes.
///  * Receptionists have no access.
///  * Patients only see the plain-language summary of records explicitly released to them.
/// </summary>
[Authorize]
public class ConsultationsController : AppController
{
    private readonly ApplicationDbContext _db;
    private readonly IUserContextService _me;
    private readonly IAppointmentService _appointments;
    private readonly IActivityLogService _activity;
    private readonly TimeProvider _clock;

    public ConsultationsController(ApplicationDbContext db, IUserContextService me, IAppointmentService appointments,
        IActivityLogService activity, TimeProvider clock)
    {
        _db = db;
        _me = me;
        _appointments = appointments;
        _activity = activity;
        _clock = clock;
    }

    private bool IsAdmin => User.IsInRole(Roles.Administrator);
    private DateTime Today => _clock.GetLocalNow().Date;

    /// <summary>
    /// True when the doctor has (had) a CONFIRMED appointment with the patient. A request that was only
    /// Pending, or was rejected/cancelled, does not make the patient "theirs" – otherwise any request
    /// would open the patient's whole medical history to that doctor.
    /// </summary>
    private Task<bool> IsAssignedPatient(int doctorId, int patientId) =>
        _db.Appointments.AnyAsync(a => a.DoctorId == doctorId && a.PatientId == patientId
                                       && (a.Status == AppointmentStatus.Approved
                                           || a.Status == AppointmentStatus.Rescheduled
                                           || a.Status == AppointmentStatus.Completed));

    [Authorize(Roles = Roles.AdminOrDoctor)]
    public async Task<IActionResult> Index(string? search, ConsultationStatus? status, int page = 1)
    {
        var query = _db.ConsultationRecords.AsNoTracking().Include(c => c.Patient).Include(c => c.Doctor).AsQueryable();
        var isDoctor = !IsAdmin;
        if (isDoctor)
        {
            var doctorId = await _me.GetDoctorIdAsync(User);
            if (doctorId is null) return NoProfile();
            query = query.Where(c => c.DoctorId == doctorId);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var t = search.Trim();
            query = query.Where(c => c.Diagnosis.Contains(t) || (c.Patient!.FirstName + " " + c.Patient.LastName).Contains(t)
                                     || (c.Doctor!.FirstName + " " + c.Doctor.LastName).Contains(t));
        }
        if (status.HasValue) query = query.Where(c => c.Status == status);

        var vm = new ConsultationListViewModel
        {
            Search = search,
            Status = status,
            IsDoctor = isDoctor,
            Records = await PaginatedList<ConsultationRecord>.CreateAsync(
                query.OrderByDescending(c => c.ConsultationDate).ThenByDescending(c => c.ConsultationId), page, PageSize)
        };
        if (IsAjaxRequest) return PartialView("_ConsultationTable", vm);
        return View(vm);
    }

    [Authorize(Roles = Roles.AdminOrDoctor)]
    public async Task<IActionResult> Details(int id)
    {
        var record = await _db.ConsultationRecords.AsNoTracking()
            .Include(c => c.Patient).Include(c => c.Doctor).ThenInclude(d => d!.Specialization).Include(c => c.Appointment)
            .FirstOrDefaultAsync(c => c.ConsultationId == id);
        if (record is null) return NotFound();

        if (!IsAdmin)
        {
            var doctorId = await _me.GetDoctorIdAsync(User);
            if (doctorId is null || (record.DoctorId != doctorId && !await IsAssignedPatient(doctorId.Value, record.PatientId)))
                return Forbid();
            ViewBag.CanEdit = record.DoctorId == doctorId;
        }
        else ViewBag.CanEdit = false;
        return View(record);
    }

    /// <summary>Full consultation history of one patient (doctor must be assigned to the patient).</summary>
    [Authorize(Roles = Roles.AdminOrDoctor)]
    public async Task<IActionResult> History(int patientId)
    {
        var patient = await _db.Patients.AsNoTracking().FirstOrDefaultAsync(p => p.PatientId == patientId);
        if (patient is null) return NotFound();
        if (!IsAdmin)
        {
            var doctorId = await _me.GetDoctorIdAsync(User);
            if (doctorId is null || !await IsAssignedPatient(doctorId.Value, patientId)) return Forbid();
        }
        return View(new PatientHistoryViewModel
        {
            Patient = patient,
            Records = await _db.ConsultationRecords.AsNoTracking().Include(c => c.Doctor).ThenInclude(d => d!.Specialization)
                .Where(c => c.PatientId == patientId).OrderByDescending(c => c.ConsultationDate).ToListAsync()
        });
    }

    // ------------------------------------------------------------------ Create
    [Authorize(Roles = Roles.Doctor), HttpGet]
    public async Task<IActionResult> Create(int appointmentId, bool early = false)
    {
        var (appointment, error) = await LoadOwnAppointmentForConsultation(appointmentId, early);
        if (error is not null) return error;
        return View(new ConsultationFormViewModel
        {
            AppointmentId = appointment!.AppointmentId,
            Early = IsEarly(appointment),
            AppointmentTime = appointment.AppointmentTime,
            PatientId = appointment.PatientId,
            PatientName = appointment.Patient!.FullName,
            DoctorName = appointment.Doctor!.FullName,
            AppointmentDate = appointment.AppointmentDate,
            ReasonForVisit = appointment.ReasonForVisit,
            ConsultationDate = appointment.AppointmentDate > Today ? Today : appointment.AppointmentDate,
            AppointmentAlreadyCompleted = appointment.Status == AppointmentStatus.Completed
        });
    }

    [Authorize(Roles = Roles.Doctor), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ConsultationFormViewModel model)
    {
        var (appointment, error) = await LoadOwnAppointmentForConsultation(model.AppointmentId, model.Early);
        if (error is not null) return error;

        // An early consultation always completes the appointment, so its future time slot is freed
        // and it does not stay "upcoming" with notes already written.
        var early = IsEarly(appointment!);
        model.Early = early;
        if (early) model.CompleteAppointment = true;

        if (!ModelState.IsValid)
        {
            FillContext(model, appointment!);
            return View(model);
        }

        var record = new ConsultationRecord
        {
            AppointmentId = appointment!.AppointmentId,
            PatientId = appointment.PatientId,
            DoctorId = appointment.DoctorId,
            CreatedDate = _clock.GetLocalNow().DateTime
        };
        Apply(model, record);

        // The record and the "Completed" status are saved together: if completing fails, nothing is saved.
        await using (var tx = await _db.Database.BeginTransactionAsync())
        {
            _db.ConsultationRecords.Add(record);
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Double submit: another request already saved the (one allowed) record for this appointment.
                _db.ChangeTracker.Clear();
                var existingId = await _db.ConsultationRecords.AsNoTracking().Where(c => c.AppointmentId == record.AppointmentId)
                    .Select(c => (int?)c.ConsultationId).FirstOrDefaultAsync();
                if (existingId is null) throw; // a different database error – let the error page handle it
                Toast("A consultation record already exists for this appointment.", "info");
                return RedirectToAction(nameof(Details), new { id = existingId });
            }

            if (model.CompleteAppointment && appointment.Status != AppointmentStatus.Completed)
            {
                var done = early
                    ? await _appointments.ChangeStatusAsync(appointment.AppointmentId, AppointmentStatus.Completed, "Completed early",
                        $"Consultation started early (was scheduled for {appointment.AppointmentDate:MMM d, yyyy} at {DateTime.Today.Add(appointment.AppointmentTime):h:mm tt}).",
                        Actor, allowEarly: true)
                    : await _appointments.ChangeStatusAsync(appointment.AppointmentId, AppointmentStatus.Completed, "Completed",
                        "Consultation recorded.", Actor);
                if (!done.Succeeded)
                {
                    _db.ChangeTracker.Clear();
                    FillContext(model, appointment);
                    ModelState.AddModelError(string.Empty,
                        $"The consultation was not saved because the appointment could not be completed: {done.Error} " +
                        "Untick \"Mark appointment as Completed\" to save the record on its own.");
                    return View(model);
                }
            }
            await tx.CommitAsync();
        }
        await _activity.LogAsync("Consultation Recorded", $"Consultation #{record.ConsultationId} recorded for appointment #{appointment.AppointmentId}.",
            "ConsultationRecord", record.ConsultationId);
        if (TempData["ToastMessage"] is null) Toast("Consultation record saved.");
        return RedirectToAction(nameof(Details), new { id = record.ConsultationId });
    }

    // ------------------------------------------------------------------ Edit (author only)
    [Authorize(Roles = Roles.Doctor), HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var record = await _db.ConsultationRecords.AsNoTracking().Include(c => c.Appointment).ThenInclude(a => a!.Patient)
            .Include(c => c.Doctor).FirstOrDefaultAsync(c => c.ConsultationId == id);
        if (record is null) return NotFound();
        if (record.DoctorId != await _me.GetDoctorIdAsync(User)) return Forbid();

        var vm = new ConsultationFormViewModel
        {
            ConsultationId = record.ConsultationId,
            AppointmentId = record.AppointmentId,
            ConsultationDate = record.ConsultationDate,
            Diagnosis = record.Diagnosis,
            TreatmentNotes = record.TreatmentNotes,
            PrescriptionNotes = record.PrescriptionNotes,
            FollowUpDate = record.FollowUpDate,
            Status = record.Status,
            PatientSummary = record.PatientSummary,
            IsReleasedToPatient = record.IsReleasedToPatient,
            AppointmentAlreadyCompleted = true,
            CompleteAppointment = false,
            IsLocked = record.Status == ConsultationStatus.Finalized
        };
        FillContext(vm, record.Appointment!);
        vm.DoctorName = record.Doctor!.FullName;
        return View(vm);
    }

    [Authorize(Roles = Roles.Doctor), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ConsultationFormViewModel model)
    {
        if (id != model.ConsultationId) return BadRequest();
        var record = await _db.ConsultationRecords.Include(c => c.Appointment).ThenInclude(a => a!.Patient)
            .Include(c => c.Doctor).FirstOrDefaultAsync(c => c.ConsultationId == id);
        if (record is null) return NotFound();
        if (record.DoctorId != await _me.GetDoctorIdAsync(User)) return Forbid();

        // A Finalized record is part of the medical record: its clinical notes can no longer change.
        // Only the patient-facing summary and its release are still editable.
        var locked = record.Status == ConsultationStatus.Finalized;
        if (locked)
        {
            foreach (var field in new[] { nameof(model.ConsultationDate), nameof(model.Diagnosis), nameof(model.TreatmentNotes),
                                          nameof(model.PrescriptionNotes), nameof(model.FollowUpDate), nameof(model.Status) })
                ModelState.Remove(field);
        }

        if (!ModelState.IsValid)
        {
            FillContext(model, record.Appointment!);
            model.DoctorName = record.Doctor!.FullName;
            model.AppointmentAlreadyCompleted = true;
            model.IsLocked = locked;
            if (locked) KeepClinicalFields(model, record);
            return View(model);
        }
        if (locked)
        {
            record.PatientSummary = model.PatientSummary?.Trim();
            record.IsReleasedToPatient = model.IsReleasedToPatient;
        }
        else Apply(model, record);
        record.UpdatedDate = _clock.GetLocalNow().DateTime;
        await _db.SaveChangesAsync();
        await _activity.LogAsync("Consultation Updated",
            locked ? $"Patient summary of finalized consultation #{id} was updated." : $"Consultation #{id} was updated.",
            "ConsultationRecord", id);
        Toast("Consultation record updated.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ------------------------------------------------------------------ Patient view (released summaries only)
    [Authorize(Roles = Roles.Patient)]
    public async Task<IActionResult> MySummaries()
    {
        var patientId = await _me.GetPatientIdAsync(User);
        if (patientId is null) return NoProfile();
        var records = await _db.ConsultationRecords.AsNoTracking().Include(c => c.Doctor).ThenInclude(d => d!.Specialization)
            .Where(c => c.PatientId == patientId && c.IsReleasedToPatient)
            .OrderByDescending(c => c.ConsultationDate).ToListAsync();
        return View(records);
    }

    [Authorize(Roles = Roles.Patient)]
    public async Task<IActionResult> Summary(int id)
    {
        var patientId = await _me.GetPatientIdAsync(User);
        // Not released, or not this patient's record → behave as if it does not exist.
        var record = await _db.ConsultationRecords.AsNoTracking().Include(c => c.Doctor).ThenInclude(d => d!.Specialization)
            .Include(c => c.Appointment)
            .FirstOrDefaultAsync(c => c.ConsultationId == id && c.PatientId == patientId && c.IsReleasedToPatient);
        return record is null ? NotFound() : View(record);
    }

    // ------------------------------------------------------------------ helpers
    private bool IsEarly(Appointment a) => a.Status != AppointmentStatus.Completed && a.AppointmentDate.Date > Today;

    /// <param name="early">The doctor chose "Start consultation early"; required for a future appointment.</param>
    private async Task<(Appointment?, IActionResult?)> LoadOwnAppointmentForConsultation(int appointmentId, bool early = false)
    {
        var appointment = await _db.Appointments.Include(a => a.Patient).Include(a => a.Doctor)
            .Include(a => a.ConsultationRecord).FirstOrDefaultAsync(a => a.AppointmentId == appointmentId);
        if (appointment is null) return (null, NotFound());

        var doctorId = await _me.GetDoctorIdAsync(User);
        if (appointment.DoctorId != doctorId) return (null, Forbid());

        if (appointment.ConsultationRecord is not null)
        {
            Toast("A consultation record already exists for this appointment.", "info");
            return (null, RedirectToAction(nameof(Edit), new { id = appointment.ConsultationRecord.ConsultationId }));
        }
        var eligible = appointment.Status == AppointmentStatus.Completed
                       || (appointment.Status is AppointmentStatus.Approved or AppointmentStatus.Rescheduled && appointment.AppointmentDate <= Today)
                       || (early && AppointmentStatusRules.CanStartEarly(appointment, Today));
        if (!eligible)
        {
            Toast(appointment.Status == AppointmentStatus.Pending
                    ? "This request has not been approved yet. The clinic must approve it before a consultation can start."
                    : "Consultations can only be recorded for approved appointments on or after their date. Use \"Start consultation early\" if the patient is here now.",
                "danger");
            return (null, RedirectToAction("Details", "Appointments", new { id = appointmentId }));
        }
        return (appointment, null);
    }

    private static void FillContext(ConsultationFormViewModel vm, Appointment a)
    {
        vm.PatientId = a.PatientId;
        vm.PatientName = a.Patient?.FullName;
        vm.DoctorName ??= a.Doctor?.FullName;
        vm.AppointmentDate = a.AppointmentDate;
        vm.AppointmentTime = a.AppointmentTime;
        vm.ReasonForVisit = a.ReasonForVisit;
        vm.AppointmentAlreadyCompleted = a.Status == AppointmentStatus.Completed;
    }

    /// <summary>Re-shows the saved clinical values (not whatever was posted) on a locked record's form.</summary>
    private static void KeepClinicalFields(ConsultationFormViewModel m, ConsultationRecord r)
    {
        m.ConsultationDate = r.ConsultationDate;
        m.Diagnosis = r.Diagnosis;
        m.TreatmentNotes = r.TreatmentNotes;
        m.PrescriptionNotes = r.PrescriptionNotes;
        m.FollowUpDate = r.FollowUpDate;
        m.Status = r.Status;
    }

    private static void Apply(ConsultationFormViewModel m, ConsultationRecord r)
    {
        r.ConsultationDate = m.ConsultationDate!.Value.Date;
        r.Diagnosis = m.Diagnosis.Trim();
        r.TreatmentNotes = m.TreatmentNotes?.Trim();
        r.PrescriptionNotes = m.PrescriptionNotes?.Trim();
        r.FollowUpDate = m.FollowUpDate?.Date;
        r.Status = m.Status;
        r.PatientSummary = m.PatientSummary?.Trim();
        r.IsReleasedToPatient = m.IsReleasedToPatient;
    }
}
