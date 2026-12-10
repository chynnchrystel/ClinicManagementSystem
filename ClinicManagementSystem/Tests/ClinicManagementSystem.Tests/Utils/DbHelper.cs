using ClinicManagementSystem.Models;
using ClinicManagementSystem.Tests.Core;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Tests.Utils;

/// <summary>
/// Reads and prepares data directly in the test app's database. Used to ARRANGE a situation that would be
/// slow to build through the UI (e.g. an appointment that is already overdue) and to CHECK what the UI
/// saved. The behaviour under test is always exercised through the browser.
/// </summary>
public sealed class DbHelper
{
    private readonly ClinicAppHost _app;
    public DbHelper(ClinicAppHost app) => _app = app;

    // ---------------------------------------------------------------- lookups
    public Task<int> DoctorIdAsync(string email) =>
        _app.WithDbAsync(db => db.Doctors.Where(d => d.Email == email).Select(d => d.DoctorId).SingleAsync());

    public Task<int> PatientIdAsync(string email) =>
        _app.WithDbAsync(db => db.Patients.Where(p => p.Email == email).Select(p => p.PatientId).SingleAsync());

    public Task<string> UserIdAsync(string email) =>
        _app.WithDbAsync(db => db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync());

    public Task<Appointment> AppointmentAsync(int id) =>
        _app.WithDbAsync(db => db.Appointments.AsNoTracking().Include(a => a.History).SingleAsync(a => a.AppointmentId == id));

    public Task<Appointment?> LatestAppointmentAsync(int patientId) =>
        _app.WithDbAsync(db => db.Appointments.AsNoTracking().Include(a => a.History)
            .Where(a => a.PatientId == patientId).OrderByDescending(a => a.AppointmentId).FirstOrDefaultAsync());

    public Task<int> AppointmentCountAsync(int patientId) =>
        _app.WithDbAsync(db => db.Appointments.CountAsync(a => a.PatientId == patientId));

    public Task<ConsultationRecord?> ConsultationForAppointmentAsync(int appointmentId) =>
        _app.WithDbAsync(db => db.ConsultationRecords.AsNoTracking().FirstOrDefaultAsync(c => c.AppointmentId == appointmentId));
    // ---------------------------------------------------------------- patients (F-01 Patient Management)
    public Task<Patient?> PatientByEmailAsync(string email) =>
        _app.WithDbAsync(db => db.Patients.AsNoTracking().FirstOrDefaultAsync(p => p.Email == email));

    public Task<Patient?> PatientByNameAsync(string firstName, string lastName) =>
        _app.WithDbAsync(db => db.Patients.AsNoTracking()
            .Where(p => p.FirstName == firstName && p.LastName == lastName)
            .OrderByDescending(p => p.PatientId).FirstOrDefaultAsync());

    public Task<int> PatientIdByNameAsync(string firstName, string lastName) =>
        _app.WithDbAsync(db => db.Patients.Where(p => p.FirstName == firstName && p.LastName == lastName)
            .Select(p => p.PatientId).SingleAsync());

    public Task<int> PatientCountAsync() =>
        _app.WithDbAsync(db => db.Patients.CountAsync());
    public Task<int> ConsultationCountAsync(int appointmentId) =>
        _app.WithDbAsync(db => db.ConsultationRecords.CountAsync(c => c.AppointmentId == appointmentId));

    public Task<List<DoctorSchedule>> SchedulesAsync(int doctorId, DayOfWeek day) =>
        _app.WithDbAsync(db => db.DoctorSchedules.AsNoTracking().Where(s => s.DoctorId == doctorId && s.AvailableDay == day).ToListAsync());

    public Task<Patient?> PatientByEmailAsync(string email) =>
        _app.WithDbAsync(db => db.Patients.AsNoTracking().FirstOrDefaultAsync(p => p.Email == email));

    public Task<Patient?> PatientByNameAsync(string firstName, string lastName) =>
        _app.WithDbAsync(db => db.Patients.AsNoTracking()
            .Where(p => p.FirstName == firstName && p.LastName == lastName)
            .OrderByDescending(p => p.PatientId).FirstOrDefaultAsync());

    public Task<int> PatientIdByNameAsync(string firstName, string lastName) =>
        _app.WithDbAsync(db => db.Patients.Where(p => p.FirstName == firstName && p.LastName == lastName)
            .Select(p => p.PatientId).SingleAsync());

    public Task<int> PatientCountAsync() =>
        _app.WithDbAsync(db => db.Patients.CountAsync());

    public Task<int> SpecializationIdOfDoctorAsync(string email) =>
        _app.WithDbAsync(db => db.Doctors.Where(d => d.Email == email).Select(d => d.SpecializationId).SingleAsync());

    // ---------------------------------------------------------------- arrange
    /// <summary>
    /// Removes the randomly generated upcoming appointments of the demo seed, so each test starts from a
    /// known, empty calendar (past history is kept).
    /// </summary>
    public Task ClearUpcomingAppointmentsAsync() => _app.WithDbAsync(async db =>
    {
        var today = _app.Clock.GetUtcNow().Date;
        var upcoming = await db.Appointments.Where(a => a.AppointmentDate >= today).ToListAsync();
        db.Appointments.RemoveRange(upcoming);
        await db.SaveChangesAsync();
    });

    /// <summary>Inserts an appointment in any state (also in the past), with a matching history entry.</summary>
    public Task<int> CreateAppointmentAsync(string patientEmail, string doctorEmail, DateTime date, TimeSpan time,
        AppointmentStatus status, string reason = "Test visit", bool awaitingPatient = false) => _app.WithDbAsync(async db =>
    {
        var patientId = await db.Patients.Where(p => p.Email == patientEmail).Select(p => p.PatientId).SingleAsync();
        var doctorId = await db.Doctors.Where(d => d.Email == doctorEmail).Select(d => d.DoctorId).SingleAsync();
        var created = date.AddDays(-5);
        var appointment = new Appointment
        {
            PatientId = patientId, DoctorId = doctorId, AppointmentDate = date.Date, AppointmentTime = time,
            ReasonForVisit = reason, Status = status, CreatedDate = created, AwaitingPatientConfirmation = awaitingPatient
        };
        appointment.History.Add(new AppointmentHistory
        {
            ToStatus = status, Action = status == AppointmentStatus.Pending ? "Requested" : "Created",
            ChangedBy = "test-setup", ChangedAt = created
        });
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();
        return appointment.AppointmentId;
    });

    /// <summary>Inserts a consultation record for an existing appointment.</summary>
    public Task<int> CreateConsultationAsync(int appointmentId, string diagnosis, ConsultationStatus status,
        bool released = false, string? patientSummary = null, string? prescription = null, DateTime? followUp = null) =>
        _app.WithDbAsync(async db =>
        {
            var a = await db.Appointments.SingleAsync(x => x.AppointmentId == appointmentId);
            var record = new ConsultationRecord
            {
                AppointmentId = a.AppointmentId, PatientId = a.PatientId, DoctorId = a.DoctorId,
                ConsultationDate = a.AppointmentDate, Diagnosis = diagnosis, TreatmentNotes = "Rest and fluids.",
                PrescriptionNotes = prescription, FollowUpDate = followUp, Status = status,
                IsReleasedToPatient = released, PatientSummary = patientSummary,
                CreatedDate = a.AppointmentDate + a.AppointmentTime
            };
            db.ConsultationRecords.Add(record);
            await db.SaveChangesAsync();
            return record.ConsultationId;
        });

    public Task SetSpecializationStatusAsync(int specializationId, RecordStatus status) => _app.WithDbAsync(async db =>
    {
        var spec = await db.Specializations.SingleAsync(s => s.SpecializationId == specializationId);
        spec.Status = status;
        await db.SaveChangesAsync();
    });
}
