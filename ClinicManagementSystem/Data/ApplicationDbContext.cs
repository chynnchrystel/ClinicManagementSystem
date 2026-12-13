using ClinicManagementSystem.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Data;

/// <summary>
/// EF Core context. Inherits the ASP.NET Core Identity tables (AspNetUsers, AspNetRoles, ...)
/// and adds the clinic domain tables.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<Specialization> Specializations => Set<Specialization>();
    public DbSet<DoctorSchedule> DoctorSchedules => Set<DoctorSchedule>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<ConsultationRecord> ConsultationRecords => Set<ConsultationRecord>();
    public DbSet<AppointmentHistory> AppointmentHistories => Set<AppointmentHistory>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // MySQL stores TimeSpan natively as TIME. SQLite (used only by the automated tests) cannot
        // ORDER BY TimeSpan, so there it is stored as ticks (BIGINT) instead.
        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
            configurationBuilder.Properties<TimeSpan>().HaveConversion<long>();
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder); // Identity tables

        builder.Entity<Specialization>(e =>
        {
            e.ToTable("Specializations");
            e.HasKey(s => s.SpecializationId);
            e.HasIndex(s => s.Name).IsUnique();
        });

        builder.Entity<Doctor>(e =>
        {
            e.ToTable("Doctors");
            e.HasKey(d => d.DoctorId);
            e.HasIndex(d => d.LicenseNumber).IsUnique();
            e.HasIndex(d => d.Email).IsUnique(); // one doctor profile per e-mail (login accounts are linked by e-mail)
            e.HasIndex(d => d.UserId).IsUnique();
            e.Ignore(d => d.FullName);

            // A specialization that still has doctors cannot be deleted (it must be deactivated).
            e.HasOne(d => d.Specialization).WithMany(s => s.Doctors)
                .HasForeignKey(d => d.SpecializationId).OnDelete(DeleteBehavior.Restrict);

            // Deleting a login keeps the doctor profile (and its medical history).
            e.HasOne(d => d.User).WithMany()
                .HasForeignKey(d => d.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Patient>(e =>
        {
            e.ToTable("Patients");
            e.HasKey(p => p.PatientId);
            e.HasIndex(p => p.UserId).IsUnique();
            e.HasIndex(p => new { p.LastName, p.FirstName });
            e.Property(p => p.DateOfBirth).HasColumnType("date");
            e.Ignore(p => p.FullName);

            e.HasOne(p => p.User).WithMany()
                .HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<DoctorSchedule>(e =>
        {
            e.ToTable("DoctorSchedules");
            e.HasKey(s => s.ScheduleId);
            e.HasIndex(s => new { s.DoctorId, s.AvailableDay });

            // Schedules have no meaning without their doctor.
            e.HasOne(s => s.Doctor).WithMany(d => d.Schedules)
                .HasForeignKey(s => s.DoctorId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Appointment>(e =>
        {
            e.ToTable("Appointments");
            e.HasKey(a => a.AppointmentId);
            e.Property(a => a.AppointmentDate).HasColumnType("date");
            e.HasIndex(a => new { a.DoctorId, a.AppointmentDate, a.AppointmentTime });
            e.HasIndex(a => new { a.PatientId, a.AppointmentDate });
            e.HasIndex(a => a.Status);
            e.Ignore(a => a.ScheduledAt);

            // Medical history must never disappear silently: block deletes.
            e.HasOne(a => a.Patient).WithMany(p => p.Appointments)
                .HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.Doctor).WithMany(d => d.Appointments)
                .HasForeignKey(a => a.DoctorId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<ConsultationRecord>(e =>
        {
            e.ToTable("ConsultationRecords");
            e.HasKey(c => c.ConsultationId);
            e.Property(c => c.ConsultationDate).HasColumnType("date");
            e.Property(c => c.FollowUpDate).HasColumnType("date");

            // One consultation per appointment.
            e.HasIndex(c => c.AppointmentId).IsUnique();
            e.HasOne(c => c.Appointment).WithOne(a => a.ConsultationRecord)
                .HasForeignKey<ConsultationRecord>(c => c.AppointmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Patient).WithMany(p => p.ConsultationRecords)
                .HasForeignKey(c => c.PatientId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Doctor).WithMany()
                .HasForeignKey(c => c.DoctorId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AppointmentHistory>(e =>
        {
            e.ToTable("AppointmentHistories");
            e.HasKey(h => h.AppointmentHistoryId);
            e.HasOne(h => h.Appointment).WithMany(a => a.History)
                .HasForeignKey(h => h.AppointmentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ActivityLog>(e =>
        {
            e.ToTable("ActivityLogs");
            e.HasIndex(a => a.Timestamp);
        });

        builder.Entity<ContactMessage>(e => e.ToTable("ContactMessages"));
    }
}
