-- =====================================================================
-- CareWell Clinic – OPTIONAL sample data (fictional people only)
--
-- RECOMMENDED: you do not need this file. On first start the application
-- seeds the same kind of data automatically (Data/DbInitializer.cs),
-- including hashed login accounts for every role.
--
-- Use this script only when you want to load data by hand, e.g. to
-- demonstrate SQL INSERT statements. Run AFTER 01_schema_from_migrations.sql:
--   mysql -u root -p carewell_clinic_db < 02_sample_data.sql
-- Identity users are NOT inserted here because passwords must be hashed
-- by ASP.NET Core Identity; the app still creates the admin and
-- receptionist accounts at startup. Dates are relative to CURDATE().
-- =====================================================================
USE carewell_clinic_db;

START TRANSACTION;

-- ---------- Roles (AspNetRoles) ----------
INSERT IGNORE INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp) VALUES
 (UUID(), 'Administrator', 'ADMINISTRATOR', UUID()),
 (UUID(), 'Receptionist',  'RECEPTIONIST',  UUID()),
 (UUID(), 'Doctor',        'DOCTOR',        UUID()),
 (UUID(), 'Patient',       'PATIENT',       UUID());

-- ---------- Specializations (Status: 1 = Active, 0 = Inactive) ----------
INSERT INTO Specializations (SpecializationId, Name, Description, Status) VALUES
 (1, 'General Medicine',        'Primary care, check-ups and common illnesses.', 1),
 (2, 'Pediatrics',              'Health care for infants, children and adolescents.', 1),
 (3, 'Cardiology',              'Heart and blood-vessel conditions.', 1),
 (4, 'Dermatology',             'Skin, hair and nail conditions.', 1),
 (5, 'Orthopedics',             'Bones, joints, ligaments and muscles.', 1),
 (6, 'Obstetrics & Gynecology', 'Women''s reproductive health and pregnancy care.', 1);

-- ---------- Doctors (AvailabilityStatus: 1 Available, 2 On Leave, 3 Unavailable) ----------
INSERT INTO Doctors (DoctorId, UserId, FirstName, LastName, Email, ContactNumber, SpecializationId,
                     ProfessionalDescription, LicenseNumber, AvailabilityStatus, ProfileImagePath, IsArchived) VALUES
 (1, NULL, 'Elena',  'Santos',     'dr.santos@clinic.local',  '+63 917 555 0101', 1, 'Family physician focused on preventive care.', 'PRC-0102345', 1, NULL, 0),
 (2, NULL, 'Marco',  'Cruz',       'dr.cruz@clinic.local',    '+63 917 555 0102', 2, 'Pediatrician focused on child development.',  'PRC-0119876', 1, NULL, 0),
 (3, NULL, 'Grace',  'Lim',        'dr.lim@clinic.local',     '+63 917 555 0103', 3, 'Cardiologist specializing in hypertension.',  'PRC-0134567', 1, NULL, 0),
 (4, NULL, 'Paolo',  'Garcia',     'dr.garcia@clinic.local',  '+63 917 555 0104', 4, 'Dermatologist for acne and eczema.',          'PRC-0145678', 1, NULL, 0),
 (5, NULL, 'Ramon',  'Villanueva', 'ramon.v@clinic.local',    '+63 917 555 0105', 5, 'Orthopedic surgeon for sports injuries.',     'PRC-0156789', 2, NULL, 0);

-- ---------- Doctor schedules (AvailableDay: 0 Sunday … 6 Saturday; Status 1 = Active) ----------
INSERT INTO DoctorSchedules (DoctorId, AvailableDay, StartTime, EndTime, SlotDurationMinutes, Status) VALUES
 (1, 1, '09:00:00', '12:00:00', 30, 1), (1, 1, '13:00:00', '17:00:00', 30, 1),
 (1, 3, '09:00:00', '12:00:00', 30, 1), (1, 5, '09:00:00', '12:00:00', 30, 1),
 (2, 2, '09:00:00', '12:00:00', 30, 1), (2, 4, '13:00:00', '17:00:00', 30, 1),
 (3, 1, '09:00:00', '12:00:00', 30, 1), (3, 3, '13:00:00', '16:00:00', 30, 1),
 (4, 2, '09:00:00', '12:00:00', 20, 1), (4, 5, '13:00:00', '17:00:00', 20, 1),
 (5, 4, '09:00:00', '12:00:00', 30, 0);

-- ---------- Patients (Gender: 1 Male, 2 Female, 3 Other, 4 Prefer not to say) ----------
INSERT INTO Patients (PatientId, UserId, FirstName, LastName, DateOfBirth, Gender, ContactNumber, Email, Address,
                      EmergencyContactName, EmergencyContactNumber, RegistrationDate, AccountStatus) VALUES
 (1, NULL, 'Carlos', 'Mendoza',   '1975-06-21', 1, '+63 918 444 1001', 'carlos.mendoza@mail.example', '12 Sample St, Sample City', 'Maria Mendoza', '+63 919 333 1001', NOW() - INTERVAL 200 DAY, 1),
 (2, NULL, 'Sofia',  'Bautista',  '2016-09-05', 2, '+63 918 444 1002', 'sofia.parent@mail.example',  '45 Sample St, Sample City', 'Liza Bautista', '+63 919 333 1002', NOW() - INTERVAL 180 DAY, 1),
 (3, NULL, 'Daniel', 'Aquino',    '1962-01-30', 1, '+63 918 444 1003', 'daniel.aquino@mail.example', '78 Sample St, Sample City', 'Rosa Aquino',   '+63 919 333 1003', NOW() - INTERVAL 160 DAY, 1),
 (4, NULL, 'Lea',    'Fernandez', '1999-04-18', 2, '+63 918 444 1004', 'lea.fernandez@mail.example', '90 Sample St, Sample City', 'Ben Fernandez', '+63 919 333 1004', NOW() - INTERVAL 90 DAY, 1),
 (5, NULL, 'Clara',  'Ocampo',    '1970-10-03', 2, '+63 918 444 1005', 'clara.ocampo@mail.example',  '11 Sample St, Sample City', 'Jun Ocampo',    '+63 919 333 1005', NOW() - INTERVAL 400 DAY, 0);

-- ---------- Appointments (Status: 1 Pending, 2 Approved, 3 Rescheduled, 4 Completed, 5 Cancelled) ----------
INSERT INTO Appointments (AppointmentId, PatientId, DoctorId, AppointmentDate, AppointmentTime, ReasonForVisit, Status, CreatedDate, UpdatedDate, Remarks) VALUES
 (1, 1, 1, CURDATE() - INTERVAL 30 DAY, '09:00:00', 'Annual physical examination',  4, NOW() - INTERVAL 40 DAY, NULL, NULL),
 (2, 3, 3, CURDATE() - INTERVAL 14 DAY, '10:00:00', 'Blood pressure monitoring',    4, NOW() - INTERVAL 20 DAY, NULL, NULL),
 (3, 4, 4, CURDATE() - INTERVAL 7 DAY,  '09:20:00', 'Skin rash consultation',       5, NOW() - INTERVAL 10 DAY, NULL, 'Cancelled at patient''s request.'),
 (4, 2, 2, CURDATE() + INTERVAL 3 DAY,  '09:30:00', 'Child vaccination',            2, NOW() - INTERVAL 2 DAY,  NULL, NULL),
 (5, 1, 3, CURDATE() + INTERVAL 5 DAY,  '10:30:00', 'Chest discomfort during exercise', 1, NOW() - INTERVAL 1 DAY, NULL, NULL),
 (6, 4, 1, CURDATE() + INTERVAL 8 DAY,  '14:00:00', 'Follow-up check-up',           3, NOW() - INTERVAL 3 DAY,  NOW(), 'Moved by front desk.');

-- ---------- Appointment history ----------
INSERT INTO AppointmentHistories (AppointmentId, FromStatus, ToStatus, Action, Notes, ChangedBy, ChangedAt) VALUES
 (1, NULL, 1, 'Requested', NULL, 'sample-data', NOW() - INTERVAL 40 DAY),
 (1, 1, 2, 'Approved', NULL, 'reception@clinic.local', NOW() - INTERVAL 39 DAY),
 (1, 2, 4, 'Completed', NULL, 'dr.santos@clinic.local', NOW() - INTERVAL 30 DAY),
 (2, NULL, 2, 'Created', NULL, 'reception@clinic.local', NOW() - INTERVAL 20 DAY),
 (2, 2, 4, 'Completed', NULL, 'dr.lim@clinic.local', NOW() - INTERVAL 14 DAY),
 (3, NULL, 1, 'Requested', NULL, 'sample-data', NOW() - INTERVAL 10 DAY),
 (3, 1, 5, 'Cancelled', 'Cancelled at patient''s request.', 'sample-data', NOW() - INTERVAL 8 DAY),
 (4, NULL, 2, 'Created', NULL, 'reception@clinic.local', NOW() - INTERVAL 2 DAY),
 (5, NULL, 1, 'Requested', NULL, 'sample-data', NOW() - INTERVAL 1 DAY),
 (6, NULL, 2, 'Created', NULL, 'reception@clinic.local', NOW() - INTERVAL 3 DAY),
 (6, 2, 3, 'Rescheduled', 'Moved by front desk.', 'reception@clinic.local', NOW());

-- ---------- Consultation records (Status: 1 Draft, 2 Finalized) ----------
INSERT INTO ConsultationRecords (AppointmentId, PatientId, DoctorId, ConsultationDate, Diagnosis, TreatmentNotes, PrescriptionNotes,
                                 FollowUpDate, Status, PatientSummary, IsReleasedToPatient, CreatedDate, UpdatedDate) VALUES
 (1, 1, 1, CURDATE() - INTERVAL 30 DAY, 'Healthy – routine examination', 'Maintain balanced diet and regular exercise.', 'None.',
  NULL, 2, 'Your annual check-up was normal. Keep up regular exercise.', 1, NOW() - INTERVAL 30 DAY, NULL),
 (2, 3, 3, CURDATE() - INTERVAL 14 DAY, 'Essential hypertension – controlled', 'Low-sodium diet, 30 minutes of walking daily.', 'Continue current maintenance medication.',
  CURDATE() + INTERVAL 16 DAY, 2, 'Your blood pressure is well controlled. Please return for a follow-up.', 1, NOW() - INTERVAL 14 DAY, NULL);

-- ---------- Activity log ----------
INSERT INTO ActivityLogs (Action, Description, UserName, EntityType, EntityId, Timestamp) VALUES
 ('System Initialized', 'Sample data loaded from SQL script.', 'System', NULL, NULL, NOW());

COMMIT;

-- Useful checks
-- SELECT Status, COUNT(*) FROM Appointments GROUP BY Status;
-- SELECT d.FirstName, d.LastName, s.Name FROM Doctors d JOIN Specializations s ON s.SpecializationId = d.SpecializationId;
