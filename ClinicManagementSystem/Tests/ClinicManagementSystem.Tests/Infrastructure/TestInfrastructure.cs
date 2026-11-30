using ClinicManagementSystem.Data;
using ClinicManagementSystem.Models;
using ClinicManagementSystem.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Tests.Infrastructure;

/// <summary>A clock frozen at a known instant so date rules (past bookings, etc.) are deterministic.</summary>
public sealed class FixedTimeProvider : TimeProvider
{
    private DateTimeOffset _now;
    public FixedTimeProvider(DateTime localNow) => _now = new DateTimeOffset(localNow, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => _now;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public void Advance(TimeSpan by) => _now = _now.Add(by);
}

/// <summary>
/// Real relational database (SQLite in-memory) for unit-testing services, so foreign keys,
/// unique indexes and transactions behave like they do in MySQL.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;
    public ApplicationDbContext Db { get; }

    // Monday 7 January 2030, 08:00 – before the first slot of the day.
    public static readonly DateTime Monday = new(2030, 1, 7);
    public FixedTimeProvider Clock { get; } = new(Monday.AddHours(8));

    public Doctor Doctor { get; private set; } = null!;
    public Doctor OtherDoctor { get; private set; } = null!;
    public Patient Patient { get; private set; } = null!;
    public Patient OtherPatient { get; private set; } = null!;

    public TestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        Db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options);
        Db.Database.EnsureCreated();
        Seed();
    }

    private void Seed()
    {
        var spec = new Specialization { Name = "General Medicine" };
        Db.Specializations.Add(spec);
        Db.SaveChanges();

        Doctor = new Doctor { FirstName = "Test", LastName = "Doctor", Email = "doc@test.local", ContactNumber = "0917", LicenseNumber = "LIC-1", SpecializationId = spec.SpecializationId };
        OtherDoctor = new Doctor { FirstName = "Other", LastName = "Doctor", Email = "doc2@test.local", ContactNumber = "0918", LicenseNumber = "LIC-2", SpecializationId = spec.SpecializationId };
        Db.Doctors.AddRange(Doctor, OtherDoctor);
        Db.SaveChanges();

        // Monday 09:00–12:00 in 30-minute slots → 6 slots (09:00 … 11:30)
        Db.DoctorSchedules.Add(new DoctorSchedule { DoctorId = Doctor.DoctorId, AvailableDay = DayOfWeek.Monday, StartTime = new(9, 0, 0), EndTime = new(12, 0, 0), SlotDurationMinutes = 30 });
        Db.DoctorSchedules.Add(new DoctorSchedule { DoctorId = OtherDoctor.DoctorId, AvailableDay = DayOfWeek.Monday, StartTime = new(9, 0, 0), EndTime = new(12, 0, 0), SlotDurationMinutes = 30 });

        Patient = new Patient { FirstName = "Pat", LastName = "One", ContactNumber = "0900", DateOfBirth = new DateTime(1990, 1, 1), Gender = Gender.Female };
        OtherPatient = new Patient { FirstName = "Pat", LastName = "Two", ContactNumber = "0901", DateOfBirth = new DateTime(1985, 5, 5), Gender = Gender.Male };
        Db.Patients.AddRange(Patient, OtherPatient);
        Db.SaveChanges();
    }

    public AppointmentService CreateAppointmentService() =>
        new(Db, Clock, new ActivityLogService(Db, new HttpContextAccessor(), Clock));

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}
