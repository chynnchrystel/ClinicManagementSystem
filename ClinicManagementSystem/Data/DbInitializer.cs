using ClinicManagementSystem.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClinicManagementSystem.Data;

/// <summary>
/// Runs at startup: applies EF Core migrations, creates the four roles and (optionally) seeds
/// fictional demonstration data. All names, numbers and medical notes below are invented.
/// </summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration config, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        // Migrations are MySQL-specific; the SQLite test database is created from the model instead.
        if (db.Database.ProviderName?.Contains("MySql", StringComparison.OrdinalIgnoreCase) == true)
            await db.Database.MigrateAsync();
        else
            await db.Database.EnsureCreatedAsync();

        foreach (var role in Roles.All)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));

        var password = config["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Seed:DemoPassword is not configured – demo accounts were not created.");
            return;
        }

        await EnsureUserAsync(userManager, "admin@clinic.local", "System", "Administrator", Roles.Administrator, password);
        await EnsureUserAsync(userManager, "reception@clinic.local", "Rachel", "Reyes", Roles.Receptionist, password);

        if (!config.GetValue("Seed:DemoData", true) || await db.Specializations.AnyAsync()) return;

        await SeedDemoDataAsync(db, userManager, password, clock.GetLocalNow().DateTime);
        logger.LogInformation("Demo data seeded.");
    }

    private static async Task<ApplicationUser> EnsureUserAsync(UserManager<ApplicationUser> um, string email,
        string first, string last, string role, string password)
    {
        var user = await um.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FirstName = first,
                LastName = last
            };
            var result = await um.CreateAsync(user, password);
            if (!result.Succeeded)
                throw new InvalidOperationException($"Could not create {email}: " +
                    string.Join("; ", result.Errors.Select(e => e.Description)));
        }
        if (!await um.IsInRoleAsync(user, role)) await um.AddToRoleAsync(user, role);
        return user;
    }

    private static async Task SeedDemoDataAsync(ApplicationDbContext db, UserManager<ApplicationUser> um, string password, DateTime now)
    {
        // ----- Specializations -----
        var specs = new[]
        {
            new Specialization { Name = "General Medicine", Description = "Primary care, check-ups and common illnesses." },
            new Specialization { Name = "Pediatrics", Description = "Health care for infants, children and adolescents." },
            new Specialization { Name = "Cardiology", Description = "Heart and blood-vessel conditions." },
            new Specialization { Name = "Dermatology", Description = "Skin, hair and nail conditions." },
            new Specialization { Name = "Orthopedics", Description = "Bones, joints, ligaments and muscles." },
            new Specialization { Name = "Obstetrics & Gynecology", Description = "Women's reproductive health and pregnancy care." },
            new Specialization { Name = "Psychiatry", Description = "Mental health assessment and care.", Status = RecordStatus.Inactive }
        };
        db.Specializations.AddRange(specs);
        await db.SaveChangesAsync();

        // ----- Doctors (4 with login accounts, 2 profile-only) -----
        async Task<Doctor> MakeDoctor(string first, string last, string? email, Specialization spec, string license,
            string description, AvailabilityStatus status = AvailabilityStatus.Available)
        {
            string? userId = null;
            var contactEmail = email ?? $"{first.ToLower()}.{last.ToLower()}@clinic.local";
            if (email is not null)
                userId = (await EnsureUserAsync(um, email, first, last, Roles.Doctor, password)).Id;
            return new Doctor
            {
                FirstName = first,
                LastName = last,
                Email = contactEmail,
                UserId = userId,
                ContactNumber = "+63 917 555 " + Random.Shared.Next(1000, 9999),
                SpecializationId = spec.SpecializationId,
                LicenseNumber = license,
                ProfessionalDescription = description,
                AvailabilityStatus = status
            };
        }

        var doctors = new List<Doctor>
        {
            await MakeDoctor("Elena", "Santos", "dr.santos@clinic.local", specs[0], "PRC-0102345",
                "Family physician with 12 years of experience in preventive care and chronic disease management."),
            await MakeDoctor("Marco", "Cruz", "dr.cruz@clinic.local", specs[1], "PRC-0119876",
                "Pediatrician focused on child development, immunization and adolescent health."),
            await MakeDoctor("Grace", "Lim", "dr.lim@clinic.local", specs[2], "PRC-0134567",
                "Cardiologist specializing in hypertension and cardiac risk assessment."),
            await MakeDoctor("Paolo", "Garcia", "dr.garcia@clinic.local", specs[3], "PRC-0145678",
                "Dermatologist experienced in acne, eczema and skin-cancer screening."),
            await MakeDoctor("Ramon", "Villanueva", null, specs[4], "PRC-0156789",
                "Orthopedic surgeon handling sports injuries and joint pain.", AvailabilityStatus.OnLeave),
            await MakeDoctor("Isabel", "Navarro", null, specs[5], "PRC-0167890",
                "OB-GYN providing prenatal care and women's wellness consultations.")
        };
        db.Doctors.AddRange(doctors);
        await db.SaveChangesAsync();

        // ----- Weekly schedules: Mon–Fri mornings and afternoons, Saturday morning for some -----
        foreach (var d in doctors)
        {
            foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
            {
                db.DoctorSchedules.Add(new DoctorSchedule { DoctorId = d.DoctorId, AvailableDay = day, StartTime = new(9, 0, 0), EndTime = new(12, 0, 0) });
                if (day != DayOfWeek.Wednesday)
                    db.DoctorSchedules.Add(new DoctorSchedule { DoctorId = d.DoctorId, AvailableDay = day, StartTime = new(13, 0, 0), EndTime = new(17, 0, 0) });
            }
            if (d.DoctorId % 2 == 0)
                db.DoctorSchedules.Add(new DoctorSchedule { DoctorId = d.DoctorId, AvailableDay = DayOfWeek.Saturday, StartTime = new(8, 0, 0), EndTime = new(12, 0, 0) });
        }
        await db.SaveChangesAsync();

        // ----- Patients (2 with login accounts) -----
        var p1User = await EnsureUserAsync(um, "patient@clinic.local", "Miguel", "Torres", Roles.Patient, password);
        var p2User = await EnsureUserAsync(um, "ana.reyes@clinic.local", "Ana", "Reyes", Roles.Patient, password);

        Patient P(string first, string last, DateTime dob, Gender g, string? userId = null, string? email = null,
            RecordStatus status = RecordStatus.Active, int registeredDaysAgo = 120) => new()
            {
                FirstName = first,
                LastName = last,
                DateOfBirth = dob,
                Gender = g,
                UserId = userId,
                Email = email ?? $"{first.ToLower()}.{last.ToLower()}@mail.example",
                ContactNumber = "+63 918 444 " + Random.Shared.Next(1000, 9999),
                Address = $"{Random.Shared.Next(1, 300)} Sample Street, Barangay {Random.Shared.Next(1, 30)}, Sample City",
                EmergencyContactName = "Family Contact",
                EmergencyContactNumber = "+63 919 333 " + Random.Shared.Next(1000, 9999),
                RegistrationDate = now.AddDays(-registeredDaysAgo),
                AccountStatus = status
            };

        var patients = new List<Patient>
        {
            P("Miguel", "Torres", new DateTime(1994, 3, 14), Gender.Male, p1User.Id, p1User.Email, registeredDaysAgo: 300),
            P("Ana", "Reyes", new DateTime(1988, 11, 2), Gender.Female, p2User.Id, p2User.Email, registeredDaysAgo: 250),
            P("Carlos", "Mendoza", new DateTime(1975, 6, 21), Gender.Male, registeredDaysAgo: 200),
            P("Sofia", "Bautista", new DateTime(2016, 9, 5), Gender.Female, registeredDaysAgo: 180),
            P("Daniel", "Aquino", new DateTime(1962, 1, 30), Gender.Male, registeredDaysAgo: 160),
            P("Lea", "Fernandez", new DateTime(1999, 4, 18), Gender.Female, registeredDaysAgo: 90),
            P("Jose", "Ramirez", new DateTime(1981, 12, 9), Gender.Male, registeredDaysAgo: 60),
            P("Bea", "Castillo", new DateTime(2003, 7, 27), Gender.Female, registeredDaysAgo: 45),
            P("Mark", "Domingo", new DateTime(1990, 2, 11), Gender.Male, registeredDaysAgo: 30),
            P("Clara", "Ocampo", new DateTime(1970, 10, 3), Gender.Female, status: RecordStatus.Inactive, registeredDaysAgo: 400),
            P("Nina", "Salazar", new DateTime(2010, 5, 16), Gender.Female, registeredDaysAgo: 12),
            P("Rafael", "Morales", new DateTime(1985, 8, 8), Gender.Male, registeredDaysAgo: 5)
        };
        db.Patients.AddRange(patients);
        await db.SaveChangesAsync();

        // ----- Appointments: past (completed/cancelled) and upcoming (pending/approved/rescheduled) -----
        var rng = new Random(42);
        var reasons = new[]
        {
            "Annual physical examination", "Follow-up check-up", "Persistent cough for one week", "Skin rash consultation",
            "Blood pressure monitoring", "Child vaccination", "Chest discomfort during exercise", "Knee pain after running",
            "Prenatal check-up", "Medical certificate for work", "Allergy consultation", "Headache and dizziness"
        };
        var activeDoctors = doctors.Where(d => d.AvailabilityStatus == AvailabilityStatus.Available).ToList();
        var activePatients = patients.Where(p => p.AccountStatus == RecordStatus.Active).ToList();
        var used = new HashSet<(int, DateTime, TimeSpan)>();
        var appointments = new List<Appointment>();

        DateTime Weekday(DateTime d) => d.DayOfWeek switch
        {
            DayOfWeek.Sunday => d.AddDays(1),
            DayOfWeek.Saturday => d.AddDays(2),
            _ => d
        };

        void AddAppt(int daysFromToday, AppointmentStatus status, Patient? patient = null, Doctor? doctor = null)
        {
            var date = Weekday(now.Date.AddDays(daysFromToday));
            if (daysFromToday > 0 && date <= now.Date) date = Weekday(now.Date.AddDays(1));
            if (daysFromToday < 0 && date >= now.Date) date = date.AddDays(-7); // keep past appointments in the past
            doctor ??= activeDoctors[rng.Next(activeDoctors.Count)];
            patient ??= activePatients[rng.Next(activePatients.Count)];
            TimeSpan time;
            int guard = 0;
            do { time = new TimeSpan(9, 0, 0).Add(TimeSpan.FromMinutes(30 * rng.Next(0, 6))); }
            while (!used.Add((doctor.DoctorId, date, time)) && ++guard < 20);

            var created = date.AddDays(-rng.Next(3, 14)).AddHours(10);
            if (created > now) created = now.AddHours(-rng.Next(1, 48));
            var appt = new Appointment
            {
                PatientId = patient.PatientId,
                DoctorId = doctor.DoctorId,
                AppointmentDate = date,
                AppointmentTime = time,
                ReasonForVisit = reasons[rng.Next(reasons.Length)],
                Status = status,
                CreatedDate = created,
                Remarks = status == AppointmentStatus.Cancelled ? "Cancelled at patient's request." : null
            };
            appt.History.Add(new AppointmentHistory { ToStatus = AppointmentStatus.Pending, Action = "Requested", ChangedBy = "seed", ChangedAt = created });
            if (status != AppointmentStatus.Pending)
                appt.History.Add(new AppointmentHistory
                {
                    FromStatus = AppointmentStatus.Pending,
                    ToStatus = status == AppointmentStatus.Completed ? AppointmentStatus.Approved : status,
                    Action = status switch { AppointmentStatus.Cancelled => "Cancelled", AppointmentStatus.Rescheduled => "Rescheduled", _ => "Approved" },
                    ChangedBy = "reception@clinic.local",
                    ChangedAt = created.AddHours(2)
                });
            if (status == AppointmentStatus.Completed)
                appt.History.Add(new AppointmentHistory { FromStatus = AppointmentStatus.Approved, ToStatus = AppointmentStatus.Completed, Action = "Completed", ChangedBy = doctor.Email, ChangedAt = date + time + TimeSpan.FromMinutes(30) });
            appointments.Add(appt);
        }

        // Spread past appointments across the last ~10 months for the monthly chart.
        for (int i = 0; i < 34; i++)
        {
            var daysAgo = rng.Next(2, 300);
            AddAppt(-daysAgo, rng.NextDouble() < 0.78 ? AppointmentStatus.Completed : AppointmentStatus.Cancelled);
        }
        // Guaranteed history for the two demo patient accounts with Dr. Santos (demo doctor account).
        AddAppt(-21, AppointmentStatus.Completed, patients[0], doctors[0]);
        AddAppt(-7, AppointmentStatus.Completed, patients[1], doctors[0]);
        // Upcoming
        AddAppt(1, AppointmentStatus.Pending, patients[0], doctors[2]);
        AddAppt(2, AppointmentStatus.Approved, patients[1], doctors[0]);
        AddAppt(3, AppointmentStatus.Rescheduled, patients[2], doctors[0]);
        for (int i = 0; i < 12; i++)
        {
            var status = (i % 3) switch { 0 => AppointmentStatus.Pending, 1 => AppointmentStatus.Approved, _ => AppointmentStatus.Rescheduled };
            AddAppt(rng.Next(1, 30), status);
        }
        // Today (for the doctor dashboard) – later in the day so they remain "upcoming" during a demo.
        var todayDoctor = doctors[0];
        var today = now.Date;
        if (today.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
        {
            appointments.Add(new Appointment
            {
                PatientId = patients[4].PatientId,
                DoctorId = todayDoctor.DoctorId,
                AppointmentDate = today,
                AppointmentTime = new TimeSpan(16, 30, 0),
                ReasonForVisit = "Blood pressure monitoring",
                Status = AppointmentStatus.Approved,
                CreatedDate = now.AddDays(-3),
                History = { new AppointmentHistory { ToStatus = AppointmentStatus.Approved, Action = "Created", ChangedBy = "reception@clinic.local", ChangedAt = now.AddDays(-3) } }
            });
        }

        db.Appointments.AddRange(appointments);
        await db.SaveChangesAsync();

        // ----- Consultation records for completed appointments -----
        var diagnoses = new[]
        {
            ("Upper respiratory tract infection", "Rest, increase fluid intake.", "Paracetamol 500 mg as needed for fever (max 4 doses/day)."),
            ("Essential hypertension – controlled", "Low-sodium diet, 30 minutes of walking daily.", "Continue current maintenance medication."),
            ("Atopic dermatitis", "Use fragrance-free moisturizer twice daily.", "Topical hydrocortisone 1% thin layer twice daily for 7 days."),
            ("Healthy – routine examination", "Maintain balanced diet and regular exercise.", "None."),
            ("Allergic rhinitis", "Avoid dust and known allergens.", "Cetirizine 10 mg once daily for 14 days."),
            ("Tension-type headache", "Improve sleep hygiene and reduce screen time.", "Ibuprofen 400 mg after meals as needed.")
        };
        var completed = appointments.Where(a => a.Status == AppointmentStatus.Completed).ToList();
        foreach (var (a, i) in completed.Select((a, i) => (a, i)))
        {
            var (dx, tx, rx) = diagnoses[i % diagnoses.Length];
            var released = i % 3 != 2;
            db.ConsultationRecords.Add(new ConsultationRecord
            {
                AppointmentId = a.AppointmentId,
                PatientId = a.PatientId,
                DoctorId = a.DoctorId,
                ConsultationDate = a.AppointmentDate,
                Diagnosis = dx,
                TreatmentNotes = tx,
                PrescriptionNotes = rx,
                FollowUpDate = i % 2 == 0 ? a.AppointmentDate.AddDays(30) : null,
                Status = released ? ConsultationStatus.Finalized : ConsultationStatus.Draft,
                IsReleasedToPatient = released,
                PatientSummary = released ? $"You were seen for: {a.ReasonForVisit.ToLower()}. Findings: {dx}. Advice: {tx}" : null,
                CreatedDate = a.AppointmentDate + a.AppointmentTime + TimeSpan.FromMinutes(40)
            });
        }

        db.ActivityLogs.AddRange(
            new ActivityLog { Action = "System Initialized", Description = "Database created and demo data loaded.", UserName = "System", Timestamp = now.AddMinutes(-5) },
            new ActivityLog { Action = "Patient Registered", Description = "Patient Rafael Morales registered.", UserName = "reception@clinic.local", EntityType = "Patient", EntityId = patients[^1].PatientId, Timestamp = now.AddDays(-5) },
            new ActivityLog { Action = "Schedule Updated", Description = "Weekly schedules configured for all doctors.", UserName = "admin@clinic.local", Timestamp = now.AddDays(-4) });
        await db.SaveChangesAsync();
    }
}
