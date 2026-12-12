> **Superseded.** This is version 1.0, kept for reference only. The current SRS is version 1.1:
> [02_PaayoClinic_SRS_V1.1.docx](02_PaayoClinic_SRS_V1.1.docx) / [02_PaayoClinic_SRS_V1.1.md](02_PaayoClinic_SRS_V1.1.md).

# Software Requirements Specification
## Paayo – Clinic Appointment and Patient Management System

| | |
|---|---|
| Document | Software Requirements Specification (SRS) |
| Version | 1.0 |
| Date | December 2026 |
| Project type | Academic ASP.NET Core MVC project (3rd year) – TESTQUA Finals |
| Prepared by | Comendador, Chrystel Chynn; Banquil, Venice Lara; Baquial, Charles Benedict; Rosos, Julie Ann Pearl |
| Submitted to | Mr. Joshua M. Jakosalem |
| Related documents | Test Plan TP-001 (Paayo Test Plan and Test Cases), `03_ERD_and_Database.md`, `04_Test_Cases.md` |

### Revision history

| Version | Date | Changes |
|---|---|---|
| 1.0 | November 2026 | Functional requirements regrouped into the five features of Test Plan TP-001 and renumbered FR-01 … FR-37. Added the validation limits the system enforces (name length, date of birth range, license number format, reason length, pending-request limit, diagnosis length, consultation and follow-up dates). Slot length corrected to 15–60 minutes. Requirements-to-test traceability added. |

---

## 1. Introduction

Many small and medium clinics still record patients and appointments in logbooks, spreadsheets and phone
calls. This causes double bookings, lost or illegible records, long queues and no overview of clinic
activity. **Paayo** is a web-based system that replaces this manual record-keeping with a single,
secure database and dedicated portals for administrators, front-desk staff, doctors and patients.

### 1.1 Definitions

| Term | Meaning |
|---|---|
| T | The current clinic date. T + 1 day, T − 120 years, etc. are relative to T. |
| Slot | A bookable time (e.g. 09:30) generated from a doctor's schedule block and slot length |
| Schedule block | A weekly availability window for one doctor, e.g. Monday 09:00–12:00, 30-minute slots |
| Consultation record | Clinical notes written by a doctor for one appointment |
| Patient summary | Plain-language part of a consultation record that the doctor may release to the patient |
| Staff | Administrator or Receptionist |
| Active / Inactive | Record status. Inactive records are kept (never hard-deleted) but cannot be used for new bookings |
| BVA | Boundary Value Analysis |
| MVC | Model–View–Controller architectural pattern |

## 2. Purpose

This document specifies the functional and non-functional requirements of Paayo. It is the reference
for implementation, for the test plan (TP-001) and its test cases, and for the academic evaluation of the
project. The requirement IDs FR-01 … FR-37 in section 7 are the same IDs used in the test plan.

## 3. Project Scope

**In scope**

* Patient management: registration, update, search, deactivation and patient self-service (F-01).
* Doctor and specialization management, including profile photos and license numbers (F-02).
* Weekly doctor schedules that generate appointment slots (F-03).
* Appointment requests, booking, approval, rejection, rescheduling, cancellation and completion with
  status history and a calendar view (F-04).
* Consultation records with controlled release of summaries to patients (F-05).
* Authentication (login, patient registration, logout, forgot/reset/change password, lockout) and
  role-based authorization for four roles with record-ownership checks.
* Dashboards with live statistics and charts; global search; notifications; About and Contact pages.

**Out of scope**

Billing/payments, pharmacy and laboratory modules, e-mail/SMS delivery, video consultations,
insurance, multi-branch clinics, and medical device integration.

**Testing scope.** Test Plan TP-001 covers features F-01 … F-05. Authentication, user-account
administration, dashboards, global search, notifications, calendar, About and Contact are specified in
section 7.6 but are outside the scope of that test plan.

## 4. Intended Audience

| Reader | Use of this document |
|---|---|
| Instructor / evaluators | verify that requirements are met |
| Developers | implement and maintain the system |
| Testers | derive and execute test cases (TP-001) |
| Clinic stakeholders | understand features and limitations |

## 5. Overall System Description

### 5.1 Product perspective

Paayo is a stand-alone web application. Browsers communicate with an ASP.NET Core MVC server over
HTTP(S); the server stores data in MySQL through Entity Framework Core.

### 5.2 Features

| Feature ID | Feature | Description | Users who interact |
|---|---|---|---|
| F-01 | Patient Management | Registers, updates, searches and deactivates patient records; patients maintain their own contact details. | Receptionist, Administrator, Doctor (view assigned), Patient (own profile) |
| F-02 | Doctor and Specialization Management | Maintains doctor profiles, license numbers, profile photos and the specializations doctors belong to. | Administrator (manage); Receptionist, Doctor, Patient (browse) |
| F-03 | Doctor Schedule Management | Defines weekly availability blocks that generate the bookable appointment slots. | Administrator (any doctor), Doctor (own schedule), Receptionist (view) |
| F-04 | Appointment Management | Handles appointment requests and bookings, approval or rejection, rescheduling, cancellation and completion. | Patient (request, cancel), Receptionist and Administrator (book, approve, reject, reschedule, cancel), Doctor (complete) |
| F-05 | Consultation Records | Stores the doctor's clinical notes for an appointment and controls what the patient may see. | Doctor (create, edit own), Administrator (read-only), Patient (released summaries) |

Supporting functions: secure sign-in with role-based dashboards, statistics and charts, recent activity,
notifications, global search, About and Contact pages.

### 5.3 Operating environment

Windows/Linux/macOS server with .NET 10 runtime and MySQL 8; any modern browser on desktop or mobile.
During development the application runs locally with `dotnet run` at `http://localhost:5136`.

### 5.4 Constraints

ASP.NET Core MVC, C#, MySQL, EF Core, Bootstrap 5, ASP.NET Core Identity, Playwright and NUnit are mandated.

### 5.5 Assumptions and dependencies

* A rejected request is stored with status *Cancelled* and a *Rejected* history entry.
* Bookings made by staff are approved immediately; requests made by patients start as *Pending*.
* No e-mail service is connected; the password-reset link is shown on screen in Development only.
* One clinic and one time zone; the clinic clock is the server's local time.

See also the *Assumptions* section of `README.md`.

## 6. User Roles

| Role | Description | Key permissions |
|---|---|---|
| **Administrator** | Clinic manager / system owner | everything staff can do; manage doctors, specializations, all schedules, user accounts; read-only access to consultation records; clinic statistics |
| **Receptionist** | Front-desk staff | register/update/deactivate patients; book, approve, reject, reschedule and cancel appointments; view schedules; read contact messages |
| **Doctor** | Physician with a linked doctor profile | personal dashboard; own appointments; patients assigned to them; manage own schedule; complete appointments; create/edit own consultation records; view history of assigned patients |
| **Patient** | Registered patient | self-registration; update own contact details; browse doctors/specializations; request appointments; view own history and status; cancel eligible appointments; read released summaries |

## 7. Functional Requirements

Requirements FR-01 … FR-37 are the requirements verified by Test Plan TP-001. The *Additional rules*
under each feature are also implemented by the system but are not selected for testing in TP-001.

### 7.1 Patient Management (F-01)

Users: Receptionist, Administrator, Doctor (view assigned), Patient (own profile).

| ID | Requirement |
|---|---|
| FR-01 | The system shall allow staff to register a patient with valid information (first name, last name, date of birth, gender and contact number are required). |
| FR-02 | The system shall reject a patient record when a required field is empty. |
| FR-03 | The system shall accept a date of birth only from 120 years before the current date up to the current date. |
| FR-04 | The system shall limit the first and last name to a maximum of 60 characters. |
| FR-05 | The system shall keep each patient e-mail address unique. |
| FR-06 | The system shall prevent inactive patients from being booked for appointments. |
| FR-07 | The system shall search patients by name, ID, phone number or e-mail. |
| FR-08 | The system shall let a patient update only their contact number, address and emergency contact. |

**Validation messages**

| Rule | Message |
|---|---|
| Required field empty | "The *Field Name* field is required." (e.g. "The Last Name field is required.") |
| Date of birth after T | "Date of birth cannot be in the future." |
| Date of birth before T − 120 years | "Please enter a valid date of birth." |
| Name longer than 60 characters | "The field First Name must be a string with a maximum length of 60." |
| Duplicate e-mail | "Another patient already uses this email address." |
| Booking an inactive patient | "This patient record is inactive." |
| Search with no result | "No patients match your search." |

**Additional rules**

* Optional fields: e-mail (≤ 120), address (≤ 250), emergency contact name (≤ 120) and number; the
  registration date and status (Active by default) are recorded.
* Staff deactivate and reactivate patients; patients are never hard-deleted. Deactivation blocks the
  patient's login and cancels their upcoming Pending/Approved/Rescheduled appointments.
* The patient list supports live search (AJAX), filters by status and gender, and pagination. A numeric
  search term also matches the Patient ID.
* Doctors can open only patients who have (had) an appointment with them.
* Name, date of birth, gender and e-mail are shown read-only on the patient's own profile.

### 7.2 Doctor and Specialization Management (F-02)

Users: Administrator (manage); Receptionist, Doctor, Patient (browse).

| ID | Requirement |
|---|---|
| FR-09 | The system shall allow the administrator to add a doctor with valid information. |
| FR-10 | The system shall require a unique license number of at most 40 characters containing only letters, digits and dashes. |
| FR-11 | The system shall accept profile images only in JPG, PNG or WEBP format, 2 MB or smaller, with a matching file signature. |
| FR-12 | The system shall not archive or delete a doctor who still has upcoming appointments. |
| FR-13 | The system shall keep specialization names unique. |
| FR-14 | The system shall filter the doctor directory by specialization. |

**Validation messages**

| Rule | Message |
|---|---|
| Duplicate license number | "This license number is already registered." |
| Invalid license characters | "Letters, digits and dashes only." |
| Image larger than 2 MB (2,097,152 bytes) | "Profile images must be 2 MB or smaller." |
| File content is not an image | "The file content does not match a valid image format." |
| Doctor with upcoming appointments | "*Doctor name* still has *n* upcoming appointment(s). Reschedule or cancel them first." |
| Duplicate specialization | "A specialization with this name already exists." |

**Additional rules**

* A doctor has a name, e-mail, contact number, specialization, professional description (≤ 1,000),
  license number, availability status and an optional profile image; the administrator may also create a
  login account for the doctor.
* All roles can browse doctor profile cards with search and filters by specialization and availability.
* The administrator edits doctors and can replace or remove the photo. Uploaded files get random names.
* Deleting a doctor without any appointments removes the record; a doctor with history is archived
  (hidden, schedules deactivated).
* A specialization that still has doctors is deactivated instead of deleted. Non-admin users see only
  active specializations, and doctors of an inactive specialization cannot be booked.

### 7.3 Doctor Schedule Management (F-03)

Users: Administrator (any doctor), Doctor (own schedule), Receptionist (view).

| ID | Requirement |
|---|---|
| FR-15 | The system shall allow adding a schedule block (day, start time, end time, slot length, status). |
| FR-16 | The system shall require the end time to be later than the start time. |
| FR-17 | The system shall require a block to be long enough for at least one slot. |
| FR-18 | The system shall prevent overlapping active blocks for the same doctor and day (blocks that only touch are allowed). |
| FR-19 | The system shall accept slot lengths from 15 to 60 minutes. |
| FR-20 | The system shall ignore inactive blocks when checking for overlaps. |
| FR-21 | The system shall let a doctor manage only their own schedule. |

**Validation messages**

| Rule | Message |
|---|---|
| End time not after start time | "End time must be later than start time." |
| Block shorter than one slot | "The schedule must be long enough for at least one appointment slot." |
| Overlapping active block | "This overlaps an existing *Day* schedule …" |
| Slot length outside 15–60 | "Slot length must be between 15 and 60 minutes." |

**Additional rules**

* The form offers slot lengths of 15, 20, 30, 45 and 60 minutes; the server enforces the 15–60 range.
* Blocks can be edited and activated/deactivated. Inactive blocks generate no slots.
* A weekly grid shows availability; receptionists can view it.
* The system displays the generated slots for a chosen date, marking taken and past slots.

### 7.4 Appointment Management (F-04)

Users: Patient (request, cancel), Receptionist and Administrator (book, approve, reject, reschedule, cancel), Doctor (complete).

| ID | Requirement |
|---|---|
| FR-22 | The system shall save patient requests as Pending and staff bookings as Approved. |
| FR-23 | The system shall accept appointment dates from today up to 6 months ahead and reject past dates/times. |
| FR-24 | The system shall require a reason for visit of 5 to 500 characters. |
| FR-25 | The system shall prevent double booking of a doctor's slot. |
| FR-26 | The system shall allow a patient at most 5 pending future requests at a time. |
| FR-27 | The system shall let staff approve pending requests or reject them with a reason. |
| FR-28 | The system shall reschedule an active appointment to a different free slot and set it to Rescheduled. |
| FR-29 | The system shall treat Completed and Cancelled as final statuses. |
| FR-30 | The system shall allow completion only on or after the appointment date. |

**Validation messages**

| Rule | Message |
|---|---|
| Date before today | "Appointment date cannot be in the past." |
| Date after T + 6 months | "Appointments can be booked at most 6 months in advance." |
| Slot already taken | "The selected time slot is already booked. Please choose another slot." |
| 6th pending request | "You already have 5 appointment requests waiting for approval. …" |
| Reschedule to the same date and time | "Please choose a different date or time." |
| Change from a final status | "An appointment that is *Status* cannot be changed to *Status*." |
| Completion before the scheduled date | "An appointment cannot be completed before its scheduled date." |

**Additional rules**

* The booking form loads doctors by specialization and free slots by doctor and date via AJAX.
* The server also rejects times outside the doctor's active schedule, time clashes for the same patient,
  inactive patients and unavailable doctors.
* Allowed transitions: Pending → Approved/Rescheduled/Cancelled; Approved → Rescheduled/Completed/Cancelled;
  Rescheduled → Approved/Rescheduled/Completed/Cancelled. Completed and Cancelled are final.
* A rejection is stored as Cancelled with a *Rejected* history entry and the reason.
* Rescheduling frees the old slot and records the old and new date/time.
* Staff cancel active appointments; patients cancel their own active appointments that have not started.
* A doctor may propose a new time for an appointment; the patient must accept it before it is rescheduled.
* Unapproved requests whose time has passed are shown as Overdue.
* A doctor may start a consultation early for their own Approved/Rescheduled appointment before its date,
  after confirming; saving completes the appointment today and records "Completed early".
* Every change is stored in an appointment history (who, when, from, to, notes).
* The appointment list offers search, status tabs, doctor and date-range filters, pagination and quick
  actions without a page reload; a month calendar shows appointments coloured by status.
* Users see only the appointments they are entitled to (staff: all; doctor: own; patient: own).

### 7.5 Consultation Records (F-05)

Users: Doctor (create, edit own), Administrator (read-only), Patient (released summaries).

| ID | Requirement |
|---|---|
| FR-31 | The system shall let a doctor create one consultation record per own eligible appointment and optionally mark it Completed. |
| FR-32 | The system shall require a diagnosis of at most 1,000 characters. |
| FR-33 | The system shall not accept a consultation date in the future. |
| FR-34 | The system shall require the follow-up date to be after the consultation date. |
| FR-35 | The system shall require a patient summary before it is released. |
| FR-36 | The system shall let only the authoring doctor edit a record. |
| FR-37 | The system shall show patients only the summary and follow-up date of released records. |

**Validation messages**

| Rule | Message |
|---|---|
| Diagnosis empty | "The Diagnosis field is required." |
| Diagnosis longer than 1,000 characters | "The field Diagnosis must be a string with a maximum length of 1000." |
| Consultation date after T | "Consultation date cannot be in the future." |
| Follow-up date on or before the consultation date | "Follow-up date must be after the consultation date." |
| Release without summary | "Write a patient summary before releasing it." |

**Additional rules**

* An eligible appointment is the doctor's own appointment that is Approved/Rescheduled on or after its
  date, or Completed. Opening *Record consultation* for an appointment that already has a record sends
  the doctor to the existing record.
* A record holds the consultation date, diagnosis, treatment notes, prescription notes, follow-up date,
  status (Draft/Finalized), patient summary and release flag. Finalized records lock the clinical notes.
* Doctors view records and the full history of patients assigned to them; the administrator has
  read-only access; receptionists have no access.
* Records can be searched by patient, doctor or diagnosis and filtered by status.

### 7.6 Other requirements (outside Test Plan TP-001)

| ID | Requirement |
|---|---|
| FR-AUTH-01 | Users sign in with e-mail, password and role tab; invalid credentials show one generic message. |
| FR-AUTH-02 | Passwords are hashed by ASP.NET Core Identity; minimum 8 characters with upper, lower, digit and symbol. |
| FR-AUTH-03 | After 5 failed attempts the account is locked for 10 minutes. |
| FR-AUTH-04 | Patients can self-register; an Identity user and a linked Patient record are created in one transaction. |
| FR-AUTH-05 | Users can log out (POST with anti-forgery token). |
| FR-AUTH-06 | Users can request a password-reset link and set a new password with a valid token. |
| FR-AUTH-07 | Signed-in users can change their password. |
| FR-AUTH-08 | After login each role is redirected to its own dashboard. |
| FR-AUTH-09 | Unauthenticated requests to protected pages redirect to the login page; unauthorized requests show an Access Denied page. |
| FR-AUTH-10 | Deactivated accounts cannot sign in. |
| FR-USR-01 | The administrator lists, creates and edits user accounts (role, active flag, password reset) and unlocks locked accounts; administrators cannot deactivate themselves. |
| FR-DASH-01 | The staff dashboard shows total patients, doctors, appointments and counts per status from the database. |
| FR-DASH-02 | Dashboards show recent and upcoming appointments and recent system activities. |
| FR-DASH-03 | The staff dashboard shows a 12-month appointment bar chart and a status doughnut chart (Chart.js). |
| FR-DASH-04 | Quick-action buttons: register patient, book, review requests, add doctor. |
| FR-DASH-05 | The doctor dashboard shows today's and upcoming appointments, pending count, completed this month, draft consultations and weekly availability. |
| FR-DASH-06 | The patient dashboard shows the next appointment, history, counts and the number of released summaries. |
| FR-DASH-07 | A global search in the top bar searches records the user is allowed to see. |
| FR-DASH-08 | A notification menu shows pending requests (staff), upcoming visits (doctor) or recent status changes (patient). |
| FR-ABT-01 | The About page shows the application name, description, objectives, features, technologies and developers. |
| FR-CNT-01 | The Contact page shows clinic details and a validated contact form stored in the database; staff can read the messages. |

### 7.7 Requirements traceability

| Feature | Requirements | Test cases (TP-001) |
|---|---|---|
| F-01 Patient Management | FR-01 … FR-08 | TC-01 … TC-08 |
| F-02 Doctor and Specialization Management | FR-09 … FR-14 | TC-09 … TC-16 |
| F-03 Doctor Schedule Management | FR-15 … FR-21 | TC-17 … TC-24 |
| F-04 Appointment Management | FR-22 … FR-30 | TC-25 … TC-32 |
| F-05 Consultation Records | FR-31 … FR-37 | TC-33 … TC-40 |

| Requirement | Test case(s) | Requirement | Test case(s) |
|---|---|---|---|
| FR-01 | TC-01 | FR-20 | TC-23 |
| FR-02 | TC-02 | FR-21 | TC-24 |
| FR-03 | TC-03 | FR-22 | TC-25 |
| FR-04 | TC-04 | FR-23 | TC-26 |
| FR-05 | TC-05 | FR-24 | TC-27 |
| FR-06 | TC-06 | FR-25 | TC-28 |
| FR-07 | TC-07 | FR-26 | TC-29 |
| FR-08 | TC-08 | FR-27 | TC-25, TC-31 |
| FR-09 | TC-09 | FR-28 | TC-30 |
| FR-10 | TC-10, TC-11 | FR-29 | TC-31 |
| FR-11 | TC-12, TC-13 | FR-30 | TC-32 |
| FR-12 | TC-14 | FR-31 | TC-33, TC-40 |
| FR-13 | TC-15 | FR-32 | TC-34 |
| FR-14 | TC-16 | FR-33 | TC-35 |
| FR-15 | TC-17 | FR-34 | TC-36 |
| FR-16 | TC-18 | FR-35 | TC-37 |
| FR-17 | TC-19 | FR-36 | TC-38 |
| FR-18 | TC-20 | FR-37 | TC-39 |
| FR-19 | TC-21, TC-22 | | |

## 8. Non-Functional Requirements

| ID | Category | Requirement |
|---|---|---|
| NFR-01 | Performance | Typical pages respond in < 1 s with 10 000 appointments on a standard laptop (indexed queries, pagination of 10 rows). |
| NFR-02 | Usability | Consistent Bootstrap 5 design, toasts, confirmation dialogs, loading indicators, inline validation messages. |
| NFR-03 | Responsiveness | Usable from 360 px wide (collapsible sidebar, responsive tables and grids). |
| NFR-04 | Security | See section 17. |
| NFR-05 | Reliability | Business rules enforced on the server; transactions around booking and registration. |
| NFR-06 | Maintainability | MVC separation, services for business logic, view models, partial views, comments for complex logic. |
| NFR-07 | Testability | Automated Playwright + NUnit end-to-end tests. Each test starts its own copy of the application with an in-memory SQLite database filled with the demo data, and the server and browser clocks are frozen (T = Tuesday 8 January 2030, 07:00), so every run gives the same result without MySQL. |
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
| Database | MySQL Server 8.0 (database `paayo_clinic_db`) |
| ORM | EF Core 10.0.12 + MySql.EntityFrameworkCore 10.0.12 |
| Front-end | Bootstrap 5.3, Bootstrap Icons 1.11, Chart.js 4.4, jQuery 3.7 + jQuery Validation |
| Testing | Playwright for .NET 1.65 + NUnit 4.4, Microsoft.AspNetCore.Mvc.Testing 10.0.12, SQLite provider; browser: Microsoft Edge (Chromium) |

**Test environment (TP-001)**

| Item | Details |
|---|---|
| Application | Paayo v1.0, started by each test on a free local port (manual runs: `dotnet run`, `http://localhost:5136`) |
| Database | In-memory SQLite filled by the application's seeder (6 doctors, 7 specializations, 12 patients including one inactive, weekly schedules); manual runs use MySQL 8 with the seeded demo data |
| Clock | Frozen at Tuesday 8 January 2030, 07:00, so T = 2030-01-08 |
| Browser | Microsoft Edge (Chromium) driven by Microsoft Playwright |
| Demo accounts | admin@clinic.local, reception@clinic.local, dr.santos@clinic.local, dr.cruz@clinic.local, patient@clinic.local (Miguel Torres), ana.reyes@clinic.local (Ana Reyes) |
| Password | `Test@12345` in the automated tests; `Demo@12345` on the MySQL demo database |

## 11. User Interface Requirements

* Separate split-screen login and registration design with brand gradient and feature highlights.
* Main layout: fixed left **sidebar** (Dashboard, Patients, Doctors, Specializations, Doctor Schedules,
  Appointments, Calendar, Consultation Records, User Accounts, Messages, About, Contact, Logout) filtered by
  role; **top bar** with the Paayo logo, application name, search bar, notifications bell and user/account menu.
* Paayo theme (`paayo-theme.css`) with green/amber/red status colours.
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

    subgraph Paayo System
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
        UC17(Browse doctors)
        UC18(Update own profile)
    end

    Admin --- UC1 & UC3 & UC4 & UC5 & UC6 & UC7 & UC9 & UC10 & UC11 & UC12 & UC13 & UC16
    Rec --- UC1 & UC3 & UC4 & UC9 & UC10 & UC11 & UC12
    Doc --- UC1 & UC3 & UC7 & UC13 & UC14
    Pat --- UC1 & UC2 & UC3 & UC8 & UC12 & UC15 & UC17 & UC18
```

| Use case | Feature | Administrator | Receptionist | Doctor | Patient |
|---|---|---|---|---|---|
| UC1 Log in / Log out | – | ✓ | ✓ | ✓ | ✓ |
| UC2 Register account | – | | | | ✓ |
| UC3 View dashboard | – | ✓ | ✓ | ✓ | ✓ |
| UC4 Manage patients | F-01 | ✓ | ✓ | | |
| UC18 Update own profile | F-01 | | | | ✓ |
| UC5 Manage doctors | F-02 | ✓ | | | |
| UC6 Manage specializations | F-02 | ✓ | | | |
| UC17 Browse doctors | F-02 | | | | ✓ |
| UC7 Manage schedules | F-03 | ✓ | | ✓ | |
| UC8 Request appointment | F-04 | | | | ✓ |
| UC9 Book appointment | F-04 | ✓ | ✓ | | |
| UC10 Approve / reject request | F-04 | ✓ | ✓ | | |
| UC11 Reschedule appointment | F-04 | ✓ | ✓ | | |
| UC12 Cancel appointment | F-04 | ✓ | ✓ | | ✓ |
| UC13 Complete appointment | F-04 | ✓ | | ✓ | |
| UC14 Record consultation | F-05 | | | ✓ | |
| UC15 View consultation summary | F-05 | | | | ✓ |
| UC16 Manage user accounts | – | ✓ | | | |

## 15. Use Case Descriptions

### UC4 – Register patient (Receptionist / Administrator)

| | |
|---|---|
| Actor | Receptionist or Administrator |
| Pre-conditions | Staff member is signed in |
| Main flow | 1. Staff open *Patients → Register patient*. 2. Enter first name, last name, date of birth, gender and contact number, plus optional e-mail, address and emergency contact. 3. Save. 4. Server validates the fields (FR-02 … FR-05), saves the patient as **Active** and logs the activity. 5. The patient's details page is shown. |
| Alternate flows | 4a. A required field is empty, a name is longer than 60 characters, the date of birth is outside T − 120 years … T, or the e-mail is already used → form redisplayed with the message, nothing saved. |
| Post-condition | An Active patient record exists and can be booked. |

### UC18 – Update own profile (Patient)

| | |
|---|---|
| Actor | Patient |
| Pre-conditions | Patient is signed in and has a linked patient record |
| Main flow | 1. Patient opens *My Profile*. 2. Edits contact number, address or emergency contact. 3. Saves; the record is resolved from the login, never from the form. |
| Alternate flows | 3a. Invalid contact number → validation message, nothing saved. Name, date of birth, gender and e-mail are read-only. |

### UC8 – Request appointment (Patient)

| | |
|---|---|
| Actor | Patient |
| Pre-conditions | Patient is signed in and the patient record is active |
| Main flow | 1. Patient opens *Book Appointment*. 2. Selects a specialization → system loads available doctors (AJAX). 3. Selects a doctor and date → system loads time slots, marking taken/past slots. 4. Selects a free slot and enters the reason (5–500 characters). 5. Submits. 6. Server re-validates availability inside a serializable transaction, saves the appointment as **Pending**, records history and an activity log. 7. Patient sees the appointment details. |
| Alternate flows | 3a. Doctor has no schedule on that day → message "no schedule on Mondays". 6a. Slot taken meanwhile / past / more than 6 months ahead / outside schedule → form redisplayed with the error, nothing saved. 6b. Patient already has 5 pending requests → request refused. |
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
| Alternate flows | 4a. New slot unavailable → error, original booking unchanged. 4b. Same date and time → "Please choose a different date or time." |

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
| Main flow | 1. Open appointment → *Record consultation*. 2. Enter diagnosis (≤ 1,000 characters), notes, prescription notes, follow-up date, patient summary, release flag. 3. Save → record stored; appointment set to **Completed**. |
| Alternate flows | 1a. Record already exists → redirected to it. 1b. Another doctor's appointment → Access Denied. 1c. Appointment is in the future → doctor clicks *Start consultation early* and confirms; saving completes it today and records "Completed early". 3a. Release without summary, consultation date in the future, or follow-up not after the consultation date → validation error. |

### UC7 – Manage schedules (Doctor / Admin)

| | |
|---|---|
| Main flow | 1. Open *Doctor Schedules*. 2. *Add Schedule*: day, start, end, slot length (15–60 minutes). 3. Server checks time order, slot fit and overlap → saved; weekly grid updated; slots become bookable. |
| Alternate flows | 3a. Overlaps an active block → error "This overlaps an existing Monday schedule". 3b. End time not after start time, or block shorter than one slot → error, nothing saved. 1a. A doctor opens another doctor's block → Access Denied. |

### UC1 – Log in

| | |
|---|---|
| Main flow | 1. Choose the role tab, enter e-mail and password. 2. Identity verifies the hash. 3. Redirect to role dashboard. |
| Alternate flows | 2a. Wrong credentials or wrong role tab → generic error. 2b. 5 failures → 10-minute lockout. 2c. Account deactivated → message. |

## 16. System Architecture

```mermaid
flowchart TB
    Browser["Browser<br/>Razor HTML + Bootstrap + JS (Fetch)"]
    subgraph ASP.NET Core MVC application
        MW["Middleware<br/>static files · routing · authentication · authorization · anti-forgery"]
        C["Controllers<br/>(Account, Patients, Appointments, …)"]
        V["Views (Razor) + Partial views<br/>strongly typed with ViewModels"]
        S["Services<br/>AppointmentService · ScheduleService · ImageUploadService<br/>UserContextService · ActivityLogService"]
        M["Models / EF Core<br/>ApplicationDbContext"]
    end
    DB[("MySQL 8<br/>paayo_clinic_db")]

    Browser -- "HTTP GET/POST, AJAX" --> MW --> C
    C -- "ViewModel" --> V -- "HTML / partial HTML" --> Browser
    C -- "JSON" --> Browser
    C --> S --> M --> DB
    C --> M
```

| Layer | Responsibility | Main elements |
|---|---|---|
| Browser | Renders pages, sends forms and AJAX requests | Razor HTML, Bootstrap 5, jQuery Validation, Fetch |
| Middleware | Cross-cutting request handling | static files, routing, authentication, authorization, anti-forgery |
| Controllers | Receive requests, check roles and ownership, choose the view | Account, Patients, Doctors, Specializations, DoctorSchedules, Appointments, Consultations, … |
| Views | Strongly typed pages and partial views | Razor views bound to ViewModels |
| Services | Business rules and transactions | AppointmentService, ScheduleService, ImageUploadService, UserContextService, ActivityLogService |
| Models / EF Core | Entities and data access | ApplicationDbContext |
| Database | Persistent storage | MySQL 8 (`paayo_clinic_db`) |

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
* No audit of read access to medical records (only changes are logged).

## 19. Future Enhancements

* E-mail/SMS reminders and confirmations; patient self-rescheduling with approval.
* Billing, invoices and online payments; laboratory and pharmacy modules.
* Doctor leave calendar and public holidays; waiting-list management.
* Two-factor authentication and full read-access auditing.
* Printable PDF prescriptions and medical certificates.
* REST API and mobile app; telemedicine video consultations.
* Reports export (Excel/PDF) and advanced analytics.
