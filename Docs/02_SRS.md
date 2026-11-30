# Software Requirements Specification
## CareWell – Clinic Appointment and Patient Management System

| | |
|---|---|
| Version | 1.0 |
| Date | November 30, 2026 |
| Project type | Academic ASP.NET Core MVC project (3rd year) |
| Prepared by | *[Project team names]* |

---

## 1. Introduction

Many small and medium clinics still record patients and appointments in logbooks, spreadsheets and phone
calls. This causes double bookings, lost or illegible records, long queues and no overview of clinic
activity. **CareWell** is a web-based system that replaces this manual record-keeping with a single,
secure database and dedicated portals for administrators, front-desk staff, doctors and patients.

### 1.1 Definitions

| Term | Meaning |
|---|---|
| Slot | A bookable time (e.g. 09:30) generated from a doctor's schedule block and slot length |
| Schedule block | A weekly availability window for one doctor, e.g. Monday 09:00–12:00, 30-minute slots |
| Consultation record | Clinical notes written by a doctor for one appointment |
| Patient summary | Plain-language part of a consultation record that the doctor may release to the patient |
| Staff | Administrator or Receptionist |
| MVC | Model–View–Controller architectural pattern |

## 2. Purpose

This document specifies the functional and non-functional requirements of CareWell. It is the reference
for implementation, testing (see `04_Test_Cases.md`) and the academic evaluation of the project.

## 3. Project Scope

**In scope**

* Authentication (login, registration of patients, logout, forgot/reset/change password, lockout).
* Role-based authorization for four roles with record-ownership checks.
* Management of patients, doctors (with profile photos), specializations and weekly doctor schedules.
* Appointment requests, booking, approval, rejection, rescheduling, cancellation and completion with
  status history and a calendar view.
* Consultation records with controlled release of summaries to patients.
* Dashboards with live statistics and charts; global search; notifications.
* Optional AI Appointment Assistant (non-medical help only).
* About and Contact pages with a stored contact form.

**Out of scope**

Billing/payments, pharmacy and laboratory modules, e-mail/SMS delivery, video consultations,
insurance, multi-branch clinics, and medical device integration.

## 4. Intended Audience

| Reader | Use of this document |
|---|---|
| Instructor / evaluators | verify that requirements are met |
| Developers | implement and maintain the system |
| Testers | derive and execute test cases |
| Clinic stakeholders | understand features and limitations |

## 5. Overall System Description

### 5.1 Product perspective

CareWell is a stand-alone web application. Browsers communicate with an ASP.NET Core MVC server over
HTTP(S); the server stores data in MySQL through Entity Framework Core. An external AI API is used only
if an API key is configured.

### 5.2 Product functions (summary)

1. Secure sign-in with role-based dashboards.
2. Patient registry with live search, filters and pagination.
3. Doctor directory with specialization and availability.
4. Weekly schedules that generate appointment slots and prevent overlaps.
5. Appointment lifecycle with server-side conflict checking.
6. Confidential consultation records and patient summaries.
7. Statistics, charts, recent activity and notifications.

### 5.3 Operating environment

Windows/Linux/macOS server with .NET 10 runtime and MySQL 8; any modern browser on desktop or mobile.

### 5.4 Constraints

ASP.NET Core MVC, C#, MySQL, EF Core, Bootstrap 5, ASP.NET Core Identity and xUnit are mandated.

### 5.5 Assumptions and dependencies

See the *Assumptions* section of `README.md` (e.g. rejected requests become *Cancelled*, staff bookings are
approved immediately, no e-mail service).

## 6. User Roles

| Role | Description | Key permissions |
|---|---|---|
| **Administrator** | Clinic manager / system owner | everything staff can do; manage doctors, specializations, all schedules, user accounts; read-only access to consultation records; clinic statistics |
| **Receptionist** | Front-desk staff | register/update/deactivate patients; create, approve, reject, reschedule, cancel appointments; view schedules; read contact messages |
| **Doctor** | Physician with a linked doctor profile | personal dashboard; own appointments; patients assigned to them; manage own schedule; complete appointments; create/edit own consultation records; view history of assigned patients |
| **Patient** | Registered patient | self-registration; update own contact details; browse doctors/specializations; request appointments; view own history and status; cancel eligible appointments; read released summaries |

## 7. Functional Requirements

### 7.1 Authentication (FR-AUTH)

| ID | Requirement |
|---|---|
| FR-AUTH-01 | Users sign in with e-mail and password; invalid credentials show one generic message. |
| FR-AUTH-02 | Passwords are hashed by ASP.NET Core Identity; minimum 8 chars with upper, lower, digit and symbol. |
| FR-AUTH-03 | After 5 failed attempts the account is locked for 10 minutes. |
| FR-AUTH-04 | Patients can self-register; an Identity user and linked Patient record are created in one transaction. |
| FR-AUTH-05 | Users can log out (POST with anti-forgery token). |
| FR-AUTH-06 | Users can request a password-reset link and set a new password with a valid token. |
| FR-AUTH-07 | Signed-in users can change their password. |
| FR-AUTH-08 | After login each role is redirected to its own dashboard. |
| FR-AUTH-09 | Unauthenticated requests to protected pages redirect to the login page; unauthorized requests show an Access Denied page. |
| FR-AUTH-10 | Deactivated accounts cannot sign in. |

### 7.2 Dashboard (FR-DASH)

| ID | Requirement |
|---|---|
| FR-DASH-01 | Staff dashboard shows total patients, doctors, appointments and counts per status (pending, approved, rescheduled, completed, cancelled) from the database. |
| FR-DASH-02 | Shows recent appointments, upcoming appointments and recent system activities. |
| FR-DASH-03 | Shows a 12-month appointment bar chart and a status doughnut chart (Chart.js). |
| FR-DASH-04 | Provides quick-action buttons (register patient, book, review requests, add doctor). |
| FR-DASH-05 | Doctor dashboard shows today's and upcoming appointments, pending count, completed this month, draft consultations and weekly availability. |
| FR-DASH-06 | Patient dashboard shows next appointment, history, counts and number of released summaries. |
| FR-DASH-07 | A global search in the top bar searches records the user is allowed to see. |
| FR-DASH-08 | A notification menu shows pending requests (staff), upcoming visits (doctor) or recent status changes (patient). |

### 7.3 Patient management (FR-PAT)

| ID | Requirement |
|---|---|
| FR-PAT-01 | Staff create patients with: first/last name, date of birth, gender, contact number, e-mail, address, emergency contact name/number; registration date and status are recorded. |
| FR-PAT-02 | Staff view and edit patient details; e-mail must be unique among patients. |
| FR-PAT-03 | Staff deactivate/reactivate patients (no hard delete). Inactive patients cannot book. |
| FR-PAT-04 | Patient list supports live search (name, ID, phone, e-mail) via AJAX, filters by status and gender, and pagination. |
| FR-PAT-05 | Doctors can view only patients who have appointments with them. |
| FR-PAT-06 | Patients can update only their contact number, address and emergency contact. |
| FR-PAT-07 | Date of birth cannot be in the future; validation runs on client and server. |

### 7.4 Doctor management (FR-DOC)

| ID | Requirement |
|---|---|
| FR-DOC-01 | Admin creates doctors with name, e-mail, contact, specialization, description, license number (unique), availability status and optional profile image; optionally creates a login account. |
| FR-DOC-02 | All roles can browse doctor profile cards with search and filters by specialization and availability. |
| FR-DOC-03 | Admin edits doctors and can replace/remove the photo. |
| FR-DOC-04 | Deleting a doctor without appointments removes the record; a doctor with history is archived (hidden, schedules deactivated). Doctors with upcoming appointments cannot be archived. |
| FR-DOC-05 | Profile images: JPG/PNG/WEBP only, ≤ 2 MB, file signature verified, random file names. |

### 7.5 Specialization management (FR-SPEC)

| ID | Requirement |
|---|---|
| FR-SPEC-01 | Admin creates, edits and deletes specializations (unique name, description, status). |
| FR-SPEC-02 | A specialization with doctors is deactivated instead of deleted. |
| FR-SPEC-03 | Non-admin users see only active specializations. |

### 7.6 Doctor schedules (FR-SCH)

| ID | Requirement |
|---|---|
| FR-SCH-01 | Admin (any doctor) and doctors (themselves) add schedule blocks: day, start, end, slot length (15–60 min), status. |
| FR-SCH-02 | End time must be after start time and the block must fit at least one slot. |
| FR-SCH-03 | Active blocks of the same doctor and day must not overlap. |
| FR-SCH-04 | Blocks can be edited and activated/deactivated. |
| FR-SCH-05 | A weekly grid shows availability; receptionists can view it. |
| FR-SCH-06 | The system displays generated slots for a chosen date, marking taken/past slots. |

### 7.7 Appointment management (FR-APP)

| ID | Requirement |
|---|---|
| FR-APP-01 | Patients request appointments (status Pending); staff book for any active patient (status Approved). |
| FR-APP-02 | The booking form loads doctors by specialization and free slots by doctor/date via AJAX. |
| FR-APP-03 | The server rejects: past dates/times, dates > 6 months ahead, times outside the doctor's active schedule, taken slots (double booking), patient time clashes, inactive patients and unavailable doctors. |
| FR-APP-04 | Staff approve or reject pending requests; rejection records a reason. |
| FR-APP-05 | Staff reschedule Pending/Approved/Rescheduled appointments to a free slot; status becomes Rescheduled. |
| FR-APP-06 | Staff cancel active appointments; patients cancel their own active appointments that have not started. |
| FR-APP-07 | Doctors (and admin) complete Approved/Rescheduled appointments on or after their date. |
| FR-APP-08 | Allowed transitions: Pending→Approved/Rescheduled/Cancelled; Approved→Rescheduled/Completed/Cancelled; Rescheduled→Approved/Rescheduled/Completed/Cancelled; Completed and Cancelled are final. |
| FR-APP-09 | Every change is stored in an appointment history (who, when, from, to, notes). |
| FR-APP-10 | Appointment list: search, status tabs, doctor and date-range filters without page reload, pagination; quick actions update status asynchronously. |
| FR-APP-11 | A month calendar shows appointments coloured by status. |
| FR-APP-12 | Users see only appointments they are entitled to (staff: all; doctor: own; patient: own). |

### 7.8 Consultation records (FR-CON)

| ID | Requirement |
|---|---|
| FR-CON-01 | A doctor creates one consultation record per own appointment (Approved/Rescheduled on/after date, or Completed): date, diagnosis, treatment notes, prescription notes, follow-up date, status, patient summary, release flag. |
| FR-CON-02 | Saving can mark the appointment Completed. |
| FR-CON-03 | Only the author edits a record. |
| FR-CON-04 | Doctors view records and full history of patients assigned to them; admin has read-only access; receptionists have none. |
| FR-CON-05 | Records can be searched by patient, doctor or diagnosis and filtered by status. |
| FR-CON-06 | Patients see only the summary and follow-up date of records released to them. |

### 7.9 Other modules

| ID | Requirement |
|---|---|
| FR-USR-01 | Admin lists, creates and edits user accounts (role, active flag, password reset) and unlocks locked accounts; admins cannot deactivate themselves. |
| FR-ABT-01 | About page shows application name, description, objectives, features, technologies and developers. |
| FR-CNT-01 | Contact page shows clinic name, address, e-mail, phone, hours and a validated contact form stored in the database; staff can read messages. |
| FR-AI-01 | Assistant explains booking, statuses, finds doctors by specialization and answers clinic FAQs; it refuses diagnosis/prescription and points to emergency services when relevant. |
| FR-AI-02 | If an Anthropic API key is configured the answer comes from Claude via server-side call; otherwise from the FAQ engine. |

## 8. Non-Functional Requirements

| ID | Category | Requirement |
|---|---|---|
| NFR-01 | Performance | Typical pages respond in < 1 s with 10 000 appointments on a standard laptop (indexed queries, pagination of 10 rows). |
| NFR-02 | Usability | Consistent Bootstrap 5 design, toasts, confirmation dialogs, loading indicators, inline validation messages. |
| NFR-03 | Responsiveness | Usable from 360 px wide (collapsible sidebar, responsive tables and grids). |
| NFR-04 | Security | See section 17. |
| NFR-05 | Reliability | Business rules enforced on the server; transactions around booking and registration. |
| NFR-06 | Maintainability | MVC separation, services for business logic, view models, partial views, comments for complex logic. |
| NFR-07 | Testability | Automated xUnit unit and integration tests runnable without MySQL. |
| NFR-08 | Portability | Runs on any OS supported by .NET 10 and MySQL 8. |
| NFR-09 | Privacy | Only fictional data in seeds; medical notes never shown to unauthorized roles. |

## 9. Hardware Requirements

| | Minimum (development / demo) | Recommended (small clinic server) |
|---|---|---|
| CPU | Dual-core 2 GHz | Quad-core |
| RAM | 4 GB | 8 GB |
| Disk | 2 GB free | 20 GB SSD (database + photo uploads) |
| Network | localhost | LAN / Internet with HTTPS |
| Client | Any device with a modern browser | |

## 10. Software Requirements

| Component | Version |
|---|---|
| OS | Windows 10/11, Linux or macOS |
| .NET SDK / runtime | 10.0 |
| Database | MySQL Server 8.0 |
| ORM | EF Core 10.0.12 + MySql.EntityFrameworkCore 10.0.12 |
| Front-end | Bootstrap 5.3, Bootstrap Icons 1.11, Chart.js 4.4, jQuery 3.7 + jQuery Validation |
| Testing | xUnit 2.9, Microsoft.AspNetCore.Mvc.Testing 10.0.12, SQLite provider |
| Optional | Anthropic C# SDK 13.14 and API key |

## 11. User Interface Requirements

* Separate split-screen login and registration design with brand gradient and feature highlights.
* Main layout: fixed left **sidebar** (Dashboard, Patients, Doctors, Specializations, Doctor Schedules,
  Appointments, Calendar, Consultation Records, User Accounts, Messages, About, Contact, Logout) filtered by
  role; **top bar** with logo, application name, search bar, notifications bell and user/account menu.
* Colour palette: Primary #2563EB, Teal #0D9488, Background #F8FAFC, White, Text #1E293B, green/amber/red status colours.
* Components: statistic cards, professional tables, search bars, filter controls, pagination, modal
  confirmation dialogs, status badges, toast notifications, loading spinners, responsive forms, Bootstrap Icons.
* Accessibility: labels on all inputs, `aria-label`s on icon buttons, sufficient colour contrast.

## 12. Database Requirements

* MySQL relational schema with the tables AspNetUsers, AspNetRoles (and Identity link tables), Patients,
  Doctors, Specializations, DoctorSchedules, Appointments, ConsultationRecords plus AppointmentHistories,
  ActivityLogs and ContactMessages.
* Primary keys, foreign keys with explicit delete behaviour, unique constraints and indexes as listed in
  `03_ERD_and_Database.md`.
* Schema managed by EF Core migrations; SQL scripts and sample data provided in `Database/`.

## 13. ERD

See `03_ERD_and_Database.md` (Mermaid ERD, relationship table, constraints and enumerations).

## 14. Use Case Diagram

```mermaid
flowchart LR
    Admin([Administrator])
    Rec([Receptionist])
    Doc([Doctor])
    Pat([Patient])
    AI[[AI / FAQ service]]

    subgraph CareWell System
        UC1(Log in / Log out)
        UC2(Register account)
        UC3(View dashboard)
        UC4(Manage patients)
        UC5(Manage doctors)
        UC6(Manage specializations)
        UC7(Manage schedules)
        UC8(Request appointment)
        UC9(Book appointment)
        UC10(Approve / reject request)
        UC11(Reschedule appointment)
        UC12(Cancel appointment)
        UC13(Complete appointment)
        UC14(Record consultation)
        UC15(View consultation summary)
        UC16(Manage user accounts)
        UC17(Ask appointment assistant)
        UC18(Browse doctors)
        UC19(Update own profile)
    end

    Admin --- UC1 & UC3 & UC4 & UC5 & UC6 & UC7 & UC9 & UC10 & UC11 & UC12 & UC13 & UC16
    Rec --- UC1 & UC3 & UC4 & UC9 & UC10 & UC11 & UC12
    Doc --- UC1 & UC3 & UC7 & UC13 & UC14
    Pat --- UC1 & UC2 & UC3 & UC8 & UC12 & UC15 & UC18 & UC19
    Pat --- UC17
    UC17 -.uses.-> AI
```

## 15. Use Case Descriptions

### UC8 – Request appointment (Patient)

| | |
|---|---|
| Actor | Patient |
| Pre-conditions | Patient is signed in and the patient record is active |
| Main flow | 1. Patient opens *Book Appointment*. 2. Selects a specialization → system loads available doctors (AJAX). 3. Selects a doctor and date → system loads time slots, marking taken/past slots. 4. Selects a free slot and enters the reason. 5. Submits. 6. Server re-validates availability inside a serializable transaction, saves the appointment as **Pending**, records history and an activity log. 7. Patient sees the appointment details. |
| Alternate flows | 3a. Doctor has no schedule on that day → message "no schedule on Mondays". 6a. Slot taken meanwhile / past / outside schedule → form redisplayed with the error, nothing saved. |
| Post-condition | A Pending appointment exists and appears in staff notifications. |

### UC10 – Approve or reject request (Receptionist / Administrator)

| | |
|---|---|
| Pre-conditions | A Pending appointment in the future |
| Main flow | 1. Staff open *Appointments* (status tab *Pending*). 2. Click ✓ (approve). 3. Confirm in the dialog. 4. AJAX POST with anti-forgery header; server checks role and transition; status → **Approved**; badge updates without reload. |
| Alternate flows | 2a. Click ✗ (reject), enter a reason → status **Cancelled**, history action *Rejected*. 4a. Not authorized → 403 and error toast. |

### UC11 – Reschedule appointment (Staff)

| | |
|---|---|
| Pre-conditions | Appointment is Pending, Approved or Rescheduled |
| Main flow | 1. Open appointment → *Reschedule*. 2. Choose new date; slots load (current slot treated as free). 3. Choose slot, remarks, confirm. 4. Server validates the new slot (transaction), sets **Rescheduled**, records old/new time in history. |
| Alternate flow | 4a. New slot unavailable → error, original booking unchanged. |

### UC12 – Cancel appointment (Patient / Staff)

| | |
|---|---|
| Pre-conditions | Appointment is Pending/Approved/Rescheduled; for patients it must belong to them and not have started |
| Main flow | 1. Click *Cancel*. 2. Confirm, optionally add remarks. 3. Status → **Cancelled**; slot becomes free. |
| Alternate flow | 1a. Patient tries to cancel someone else's appointment by editing the URL → Access Denied. |

### UC14 – Record consultation (Doctor)

| | |
|---|---|
| Pre-conditions | Own appointment, Approved/Rescheduled on/after its date, no existing record |
| Main flow | 1. Open appointment → *Record consultation*. 2. Enter diagnosis, notes, prescription notes, follow-up, patient summary, release flag. 3. Save → record stored; appointment set to **Completed**. |
| Alternate flows | 1a. Record already exists → redirected to edit. 1b. Another doctor's appointment → Access Denied. 3a. Release without summary → validation error. |

### UC7 – Manage schedules (Doctor / Admin)

| | |
|---|---|
| Main flow | 1. Open *Doctor Schedules*. 2. *Add Schedule*: day, start, end, slot length. 3. Server checks time order and overlap → saved; weekly grid updated; slots become bookable. |
| Alternate flow | 3a. Overlaps an active block → error "This overlaps an existing Monday schedule". |

### UC1 – Log in

| | |
|---|---|
| Main flow | 1. Enter e-mail and password. 2. Identity verifies the hash. 3. Redirect to role dashboard. |
| Alternate flows | 2a. Wrong credentials → generic error. 2b. 5 failures → 10-minute lockout. 2c. Account deactivated → message. |

## 16. System Architecture

```mermaid
flowchart TB
    Browser["Browser<br/>Razor HTML + Bootstrap + JS (Fetch)"]
    subgraph ASP.NET Core MVC application
        MW["Middleware<br/>static files · routing · authentication · authorization · anti-forgery"]
        C["Controllers<br/>(Account, Patients, Appointments, …)"]
        V["Views (Razor) + Partial views<br/>strongly typed with ViewModels"]
        S["Services<br/>AppointmentService · ScheduleService · ImageUploadService<br/>UserContextService · ActivityLogService · AssistantService"]
        M["Models / EF Core<br/>ApplicationDbContext"]
    end
    DB[("MySQL 8<br/>carewell_clinic_db")]
    Claude["Anthropic API (optional)"]

    Browser -- "HTTP GET/POST, AJAX" --> MW --> C
    C -- "ViewModel" --> V -- "HTML / partial HTML" --> Browser
    C -- "JSON" --> Browser
    C --> S --> M --> DB
    C --> M
    S -. "server-side only" .-> Claude
```

**Request flow when a patient books an appointment**

1. The **View** `Appointments/Create.cshtml` renders the form bound to `AppointmentCreateViewModel`;
   `booking.js` calls `AppointmentsController.AvailableDoctors` and `AvailableSlots` (JSON).
2. On submit the **Controller** `AppointmentsController.Create` validates the model (data annotations +
   `IValidatableObject`), resolves the patient from the login (ignoring any posted PatientId) and calls
   `IAppointmentService.CreateAsync`.
3. The **service** opens a serializable transaction, re-checks every rule against the **Models** via
   `ApplicationDbContext`, inserts the `Appointment` and its `AppointmentHistory`, commits and logs activity.
4. The controller sets a toast in `TempData` and redirects (Post-Redirect-Get) to `Details`, whose view
   renders the appointment and its history.

Patterns used: MVC, dependency injection, service layer, view models, Post-Redirect-Get, partial views for
AJAX updates, a state machine for appointment status (`AppointmentStatusRules`).

## 17. Security Requirements

| ID | Requirement | Implementation |
|---|---|---|
| SEC-01 | Authentication | ASP.NET Core Identity cookies (HttpOnly, SameSite=Lax, sliding 8 h) |
| SEC-02 | Password storage | Identity PBKDF2 hashing; strong password policy; lockout |
| SEC-03 | Authorization | `[Authorize(Roles=…)]` on controllers/actions; menu items hidden by role |
| SEC-04 | Ownership checks | appointment queries scoped by role (`ScopedAppointmentsAsync`); patient/doctor IDs resolved from the login, never trusted from URLs/forms |
| SEC-05 | CSRF | global `AutoValidateAntiforgeryToken`; AJAX sends `RequestVerificationToken` header |
| SEC-06 | Input validation | data annotations + server-side business validation; client-side unobtrusive validation |
| SEC-07 | SQL injection | EF Core parameterized LINQ queries only |
| SEC-08 | XSS | Razor HTML-encoding; JS uses `textContent`/escaping for dynamic content |
| SEC-09 | Confidential records | consultations limited to author/assigned doctors and admin; patients see released summaries only; receptionists blocked |
| SEC-10 | Secure configuration | connection string and API key in user-secrets / environment variables; demo password only in Development config |
| SEC-11 | Error handling | friendly error pages; details logged, never shown in production |
| SEC-12 | File upload | extension whitelist, 2 MB limit, magic-byte check, random names, path-traversal guard |
| SEC-13 | Open redirects | `Url.IsLocalUrl` check on return URLs |
| SEC-14 | Account enumeration | identical messages for unknown e-mail / wrong password and for password-reset requests |

## 18. System Limitations

* No e-mail/SMS notifications; password reset link is displayed only in Development.
* Single clinic, single time zone (server local time).
* Appointment duration equals the slot length of the doctor's schedule; no variable-length visits.
* Holidays/leave days must be handled by setting the doctor *On Leave* or deactivating schedules.
* The AI assistant (when enabled) depends on an external paid API and Internet access.
* No audit of read access to medical records (only changes are logged).

## 19. Future Enhancements

* E-mail/SMS reminders and confirmations; patient self-rescheduling with approval.
* Billing, invoices and online payments; laboratory and pharmacy modules.
* Doctor leave calendar and public holidays; waiting-list management.
* Two-factor authentication and full read-access auditing.
* Printable PDF prescriptions and medical certificates.
* REST API and mobile app; telemedicine video consultations.
* Reports export (Excel/PDF) and advanced analytics.
