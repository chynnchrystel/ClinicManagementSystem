# Entity Relationship Diagram & Database Design

Database: **MySQL 8** schema `paayo_clinic_db` (utf8mb4). Created by the EF Core migrations in
`ClinicManagementSystem/Migrations`. SQL equivalent: `Database/01_schema_from_migrations.sql`.

| Migration | What it does |
|---|---|
| `20261130071302_InitialCreate` | all tables, keys and indexes |
| `20261205123403_AppointmentAwaitingPatientConfirmation` | adds `Appointments.AwaitingPatientConfirmation` |
| `20261211120000_DoctorEmailUnique` | makes the index on `Doctors.Email` unique |

## 1. ERD

```mermaid
erDiagram
    AspNetUsers ||--o{ AspNetUserRoles : has
    AspNetRoles ||--o{ AspNetUserRoles : grants
    AspNetUsers |o--o| Doctors : "logs in as"
    AspNetUsers |o--o| Patients : "logs in as"
    Specializations ||--o{ Doctors : classifies
    Doctors ||--o{ DoctorSchedules : "works during"
    Doctors ||--o{ Appointments : attends
    Patients ||--o{ Appointments : books
    Appointments ||--o| ConsultationRecords : "results in"
    Patients ||--o{ ConsultationRecords : "has"
    Doctors ||--o{ ConsultationRecords : writes
    Appointments ||--o{ AppointmentHistories : "audit trail"

    AspNetUsers {
        varchar255 Id PK
        varchar60 FirstName
        varchar60 LastName
        varchar256 Email
        longtext PasswordHash "hashed by Identity"
        tinyint IsActive
        datetime CreatedAt
    }
    AspNetRoles {
        varchar255 Id PK
        varchar256 Name "Administrator | Receptionist | Doctor | Patient"
    }
    AspNetUserRoles {
        varchar255 UserId PK,FK
        varchar255 RoleId PK,FK
    }
    Specializations {
        int SpecializationId PK
        varchar100 Name UK
        varchar500 Description
        int Status "1 Active, 0 Inactive"
    }
    Doctors {
        int DoctorId PK
        varchar255 UserId FK,UK "nullable"
        varchar60 FirstName
        varchar60 LastName
        varchar120 Email UK
        varchar20 ContactNumber
        int SpecializationId FK
        varchar1000 ProfessionalDescription
        varchar40 LicenseNumber UK
        int AvailabilityStatus "1 Available, 2 OnLeave, 3 Unavailable"
        varchar260 ProfileImagePath
        tinyint IsArchived
    }
    Patients {
        int PatientId PK
        varchar255 UserId FK,UK "nullable"
        varchar60 FirstName
        varchar60 LastName
        date DateOfBirth
        int Gender
        varchar20 ContactNumber
        varchar120 Email
        varchar250 Address
        varchar120 EmergencyContactName
        varchar20 EmergencyContactNumber
        datetime RegistrationDate
        int AccountStatus "1 Active, 0 Inactive"
    }
    DoctorSchedules {
        int ScheduleId PK
        int DoctorId FK
        int AvailableDay "0 Sun .. 6 Sat"
        time StartTime
        time EndTime
        int SlotDurationMinutes
        int Status
    }
    Appointments {
        int AppointmentId PK
        int PatientId FK
        int DoctorId FK
        date AppointmentDate
        time AppointmentTime
        varchar500 ReasonForVisit
        int Status "1 Pending .. 5 Cancelled"
        datetime CreatedDate
        datetime UpdatedDate
        varchar500 Remarks
        tinyint AwaitingPatientConfirmation "1 = doctor proposed a new time"
    }
    ConsultationRecords {
        int ConsultationId PK
        int AppointmentId FK,UK
        int PatientId FK
        int DoctorId FK
        date ConsultationDate
        varchar1000 Diagnosis
        varchar4000 TreatmentNotes
        varchar2000 PrescriptionNotes
        date FollowUpDate
        int Status "1 Draft, 2 Finalized"
        varchar2000 PatientSummary
        tinyint IsReleasedToPatient
        datetime CreatedDate
        datetime UpdatedDate
    }
    AppointmentHistories {
        int AppointmentHistoryId PK
        int AppointmentId FK
        int FromStatus
        int ToStatus
        varchar40 Action
        varchar500 Notes
        varchar120 ChangedBy
        datetime ChangedAt
    }
```

Two stand-alone support tables are not shown: **ActivityLogs** (dashboard "recent activities") and
**ContactMessages** (public contact form). Identity also creates `AspNetUserClaims`, `AspNetUserLogins`,
`AspNetUserTokens` and `AspNetRoleClaims`.

## 2. Relationships and delete behaviour

| Parent → Child | Cardinality | FK | ON DELETE | Reason |
|---|---|---|---|---|
| Specializations → Doctors | 1 : N | `Doctors.SpecializationId` | RESTRICT | a specialization in use is deactivated, not deleted |
| Doctors → DoctorSchedules | 1 : N | `DoctorSchedules.DoctorId` | CASCADE | schedules have no meaning without the doctor |
| Doctors → Appointments | 1 : N | `Appointments.DoctorId` | RESTRICT | medical history must be preserved (doctor is archived) |
| Patients → Appointments | 1 : N | `Appointments.PatientId` | RESTRICT | patients are deactivated, never deleted |
| Appointments → ConsultationRecords | 1 : 0..1 | `ConsultationRecords.AppointmentId` (unique) | RESTRICT | one consultation per appointment |
| Patients / Doctors → ConsultationRecords | 1 : N | `PatientId`, `DoctorId` | RESTRICT | |
| Appointments → AppointmentHistories | 1 : N | `AppointmentId` | CASCADE | audit rows belong to the appointment |
| AspNetUsers → Doctors / Patients | 1 : 0..1 | `UserId` (unique, nullable) | SET NULL | deleting a login keeps the clinical record |
| AspNetUsers ↔ AspNetRoles | M : N | `AspNetUserRoles` | CASCADE | Identity default |

## 3. Indexes and constraints

| Table | Index / constraint |
|---|---|
| Specializations | UNIQUE (`Name`) |
| Doctors | UNIQUE (`LicenseNumber`), UNIQUE (`UserId`), UNIQUE (`Email`) |
| Patients | UNIQUE (`UserId`), INDEX (`LastName`, `FirstName`) |
| DoctorSchedules | INDEX (`DoctorId`, `AvailableDay`) |
| Appointments | INDEX (`DoctorId`, `AppointmentDate`, `AppointmentTime`), INDEX (`PatientId`, `AppointmentDate`), INDEX (`Status`) |
| ConsultationRecords | UNIQUE (`AppointmentId`) |
| ActivityLogs | INDEX (`Timestamp`) |

`NOT NULL` columns correspond to `[Required]` attributes; lengths come from `[StringLength]`.

**Double booking.** A unique index on (doctor, date, time) cannot be used, because cancelled
appointments must keep their original slot for history. Instead `AppointmentService` checks availability and
inserts inside a **SERIALIZABLE transaction**, so two concurrent requests cannot take the same slot.

## 4. Enumerations (stored as INT)

| Enum | Values |
|---|---|
| `AppointmentStatus` | 1 Pending, 2 Approved, 3 Rescheduled, 4 Completed, 5 Cancelled |
| `RecordStatus` | 1 Active, 0 Inactive |
| `AvailabilityStatus` | 1 Available, 2 On Leave, 3 Unavailable |
| `ConsultationStatus` | 1 Draft, 2 Finalized |
| `Gender` | 1 Male, 2 Female, 3 Other, 4 Prefer not to say |
| `DayOfWeek` | 0 Sunday … 6 Saturday |

## 5. Scripts

| File | Purpose |
|---|---|
| `Database/00_create_database_and_user.sql` | creates `paayo_clinic_db` and a least-privilege `clinic_app` user |
| `Database/01_schema_from_migrations.sql` | all `CREATE TABLE`, PK, FK and index statements (generated with `dotnet ef migrations script`) |
| `Database/02_sample_data.sql` | fictional sample `INSERT` statements for every domain table |

## 6. EF Core mapping

* `Data/ApplicationDbContext.cs` inherits `IdentityDbContext<ApplicationUser>` and configures keys,
  relationships, delete behaviour, indexes and `date` column types with the Fluent API.
* Entity classes in `Models/` use data annotations for validation and lengths.
* Navigation properties exist on both sides of each relationship (e.g. `Doctor.Appointments` /
  `Appointment.Doctor`).
* All database access is asynchronous (`ToListAsync`, `SaveChangesAsync`) and parameterized by EF Core
  (no string-concatenated SQL), preventing SQL injection.
