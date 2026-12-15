# Paayo – Clinic Appointment & Patient Management System

An academic **ASP.NET Core MVC** project that digitizes a clinic's patients, doctors, specializations,
weekly doctor schedules, appointments and consultation records, with role-based access for
**Administrators, Receptionists, Doctors and Patients**.

| | |
|---|---|
| Framework | ASP.NET Core MVC on **.NET 10** (C#) |
| Database | **MySQL 8** via Entity Framework Core 10 (Oracle `MySql.EntityFrameworkCore` 10.0.12) |
| Auth | ASP.NET Core Identity (hashed passwords, roles, lockout) |
| UI | Bootstrap 5, Bootstrap Icons, Chart.js, Fetch API (AJAX), jQuery Validation |
| Tests | **Playwright for .NET + NUnit** end-to-end UI tests (35 test cases across 5 features) |

## Quick start

```powershell
# 1. Store your MySQL connection string outside source control
cd ClinicManagementSystem
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "server=localhost;port=3306;database=paayo_clinic_db;user=root;password=<your password>"

# Optional: let Google Gemini answer in the chat assistant (without a key it uses its built-in FAQ)
dotnet user-secrets set "Assistant:GeminiApiKey" "<your key>"

# 2. Run (migrations + demo data are applied automatically on first start)
dotnet run --launch-profile http
```

Open <http://localhost:5136> and sign in with a demo account (development only; password = `Seed:DemoPassword`
in `appsettings.Development.json`, default `Demo@12345`):

| Role | Email |
|---|---|
| Administrator | `admin@clinic.local` |
| Receptionist | `reception@clinic.local` |
| Doctor | `dr.santos@clinic.local` (also `dr.cruz`, `dr.lim`, `dr.garcia`) |
| Patient | `patient@clinic.local`, `ana.reyes@clinic.local` |

Run the UI tests (no MySQL needed – each test starts the app with an in-memory SQLite database and drives it in Microsoft Edge; see `ClinicManagementSystem/Tests/ClinicManagementSystem.Tests/README.md`):

```powershell
dotnet test ClinicManagementSystem.sln
```

## Repository layout

```
Clinic Appointment System/
├─ ClinicManagementSystem.sln
├─ dotnet-tools.json                 local dotnet-ef 10 tool
├─ ClinicManagementSystem/           the MVC web application
│  ├─ Controllers/                   Account, Dashboard, Patients, Doctors, Specializations,
│  │                                 DoctorSchedules, Appointments, Consultations, About, Contact,
│  │                                 Users, Home, Help, Error
│  ├─ Models/                        Patient, Doctor, Specialization, DoctorSchedule, Appointment,
│  │                                 ConsultationRecord, ApplicationUser, supporting entities, enums
│  ├─ Data/                          ApplicationDbContext, DbInitializer (roles + demo data)
│  ├─ Services/                      business logic (appointments, schedules, uploads…)
│  ├─ ViewModels/                    strongly-typed form / page models
│  ├─ ViewComponents/                notifications bell, pending-request badge
│  ├─ Views/                         Razor views + partials (one folder per controller, Shared/)
│  ├─ wwwroot/                       css/ (site, paayo-theme, page styles), js/*.js, images/, lib/ (Bootstrap, jQuery)
│  ├─ Migrations/                    EF Core migrations
│  ├─ Tests/ClinicManagementSystem.Tests/   Playwright + NUnit UI tests (page objects, 35 test cases)
│  ├─ Program.cs, appsettings.json, ClinicManagementSystem.csproj
├─ Database/                         MySQL scripts (create DB/user, schema, sample data)
└─ Docs/                             SRS, ERD, installation guide, test plan, test cases
```

## Documentation

| Document | File |
|---|---|
| Installation & configuration guide | [Docs/01_Installation_Guide.md](Docs/01_Installation_Guide.md) |
| Software Requirements Specification (V1.1, current) | [Docs/02_LhychiePlan_SRS.docx](Docs/02_LhychiePlan_SRS.docx) / [Docs/02_LhychiePlan_SRS.md](Docs/02_LhychiePlan_SRS.md) |
| Older SRS (superseded, for reference) | [Docs/02_SRS_Paayo.docx](Docs/02_SRS_Paayo.docx) / [Docs/02_SRS.md](Docs/02_SRS.md) |
| Entity Relationship Diagram & data dictionary | [Docs/03_ERD_and_Database.md](Docs/03_ERD_and_Database.md) |
| Test Plan TP-001 | [Docs/02_LhychiePlan_TestPlan.docx](Docs/02_LhychiePlan_TestPlan.docx) |
| Test case document (with executed results) | [Docs/04_Test_Cases.md](Docs/04_Test_Cases.md) |
| Raw output of the last test run | [Docs/test-run-output.txt](Docs/test-run-output.txt) |

## Assumptions

* **Rejecting a request** sets the status to *Cancelled* (only the five required statuses exist); the history records the action as *Rejected* with the reason.
* **Staff bookings are approved immediately**; patient bookings start as *Pending*.
* **Rescheduling** is done by staff, which sets the status to *Rescheduled* (a confirmed booking at a new time), or proposed by the doctor; a doctor's proposal stays *Pending* as *Awaiting patient confirmation* until the patient accepts it (then *Rescheduled*).
* **Forgot password**: no e-mail service is part of the project, so in *Development* the reset link is shown on screen; in production it is not shown, and the log records only that a reset was requested.
* **Patients and doctors with history are never hard-deleted** – they are deactivated/archived to protect medical records.
* **Chat assistant**: gives booking help only, never medical advice. Health questions it recognizes are not sent to Gemini, and no patient records are ever sent. The free Gemini service is for demonstration only, not for a real clinic.
* Clinic name, address and phone are placeholders (`appsettings.json` → `Clinic`).
* All people and medical data in the seed and SQL scripts are fictional.

