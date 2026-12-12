# Project Presentation – Paayo Clinic Appointment & Patient Management System

Target length: **8–9 minutes** (12 slides) + live demo. Times are guides.

---

## Slide 1 – Title (0:20)

**Paayo: Clinic Appointment & Patient Management System**
ASP.NET Core MVC · MySQL · Entity Framework Core · Bootstrap 5
*Team members · Course · Instructor · Date*

> **Speaker notes:** Good morning. We are [names]. Today we present Paayo, a web application that helps a clinic manage patients, doctors, schedules, appointments and consultation records, built with ASP.NET Core MVC and MySQL.

---

## Slide 2 – Project Introduction (0:40)

* Web-based system for a small/medium clinic
* Four roles: Administrator, Receptionist, Doctor, Patient
* Covers the whole visit: registration → booking → approval → consultation → summary

> **Speaker notes:** Paayo replaces paper logbooks with one secure database. Each user type gets their own portal: staff run the front desk, doctors manage their time and medical notes, and patients book and follow their visits online.

---

## Slide 3 – Problem Statement (0:40)

* Appointments recorded by hand or phone → **double bookings** and long queues
* Patient records scattered and hard to search
* No overview of doctor availability or clinic workload
* Sensitive medical notes not properly protected

> **Speaker notes:** In manual systems, two patients can be given the same time, records get lost, and managers have no statistics. Medical information is also often visible to anyone with access to the logbook.

---

## Slide 4 – Project Objectives (0:30)

1. Digitize patients, doctors and appointments in a relational database
2. Prevent double bookings and out-of-schedule appointments on the server
3. Enforce role-based access to confidential records
4. Provide live statistics for decision-making
5. Demonstrate MVC, CRUD, AJAX, security and automated testing

---

## Slide 5 – Proposed Solution (0:40)

* ASP.NET Core MVC web app + MySQL 8 via EF Core migrations
* ASP.NET Core Identity for login, password hashing, roles and lockout
* Business rules in a service layer (AppointmentService, ScheduleService)
* Responsive Bootstrap 5 UI with AJAX (Fetch API) and Chart.js dashboards

> **Speaker notes:** The important design decision is that every rule is checked on the server, inside a database transaction, so the browser can never bypass it.

---

## Slide 6 – Main System Features (0:50)

| Module | Highlights |
|---|---|
| Dashboard | totals per status, monthly & status charts, upcoming/recent lists, activity feed |
| Patients | live AJAX search, filters, pagination, deactivate instead of delete |
| Doctors & Specializations | profile cards with photos, availability, secure upload |
| Schedules | weekly grid, overlap prevention, generated time slots |
| Appointments | request/book, approve/reject, reschedule, cancel, complete, history, calendar |
| Consultations | confidential notes, follow-ups, summaries released to patients |
| Extras | notifications, global search, contact form |

---

## Slide 7 – User Roles (0:40)

| Administrator | Receptionist | Doctor | Patient |
|---|---|---|---|
| everything + doctors, specializations, users, statistics | patients, bookings, approvals, rescheduling | own schedule, own appointments, consultation records | register, book, cancel, view summaries |

> **Speaker notes:** Menus are filtered by role, but more importantly the controllers check roles and ownership. Changing an ID in the URL to see another patient's appointment gives "Access denied" – we have automated tests for this.

---

## Slide 8 – MVC Architecture (1:30) ★

```
Browser ──HTTP/AJAX──▶ Controller ──▶ Service ──▶ Model (EF Core) ──▶ MySQL
   ▲                       │
   └──── View (Razor + ViewModel) ◀──┘
```

**How M, V and C work together when a patient books an appointment**

1. **View** – `Appointments/Create.cshtml` is a strongly-typed form (`AppointmentCreateViewModel`). `booking.js` calls the controller's JSON actions `AvailableDoctors` and `AvailableSlots` to fill the doctor list and time-slot buttons without reloading.
2. **Controller** – `AppointmentsController.Create` (POST) checks the anti-forgery token and validation attributes, takes the patient ID from the logged-in user (never from the form) and calls the service.
3. **Model / Service** – `AppointmentService.CreateAsync` opens a serializable transaction, uses `ApplicationDbContext` to check the doctor's `DoctorSchedule`, existing `Appointment`s and the patient's other bookings, then saves the `Appointment` and an `AppointmentHistory` row.
4. **Controller → View** – on success it stores a toast message and redirects to `Details`; on failure it returns the same View with the error, so the user can pick another slot.

> **Speaker notes:** This is the heart of MVC: the View only displays data, the Controller coordinates the request, and the Model layer – entities, DbContext and services – holds the data and business rules. Because the rules live in the service, the same logic serves the normal form, the AJAX endpoints and our automated tests.

---

## Slide 9 – Database ERD (0:50)

*(Insert the ERD diagram from `Docs/03_ERD_and_Database.md`.)*

* Identity tables: AspNetUsers, AspNetRoles (+ link tables)
* Domain tables: Specializations 1–N Doctors 1–N DoctorSchedules; Patients 1–N Appointments N–1 Doctors; Appointment 1–0..1 ConsultationRecord; AppointmentHistories, ActivityLogs, ContactMessages
* Restrict deletes on medical data, cascade for schedules/history, set-null for user links

> **Speaker notes:** Patients and doctors with history are never deleted; they are deactivated or archived. A consultation is unique per appointment, enforced by a unique index.

---

## Slide 10 – System Demonstration (3:00 live)

Demo script (accounts in README; password `Demo@12345`):

1. **Patient** `patient@clinic.local` – dashboard → *Book Appointment*: choose Cardiology → Dr. Lim → next Monday → pick a slot → submit → status **Pending**.
2. **Receptionist** `reception@clinic.local` – Appointments → *Pending* tab → *Approve* (no page reload). Try booking the same slot for another patient → "already booked". Reschedule it.
3. **Doctor** `dr.santos@clinic.local` – dashboard → today's appointment → *Start consultation* → release summary → appointment becomes **Completed**.
4. **Patient** – *My Visit Summaries* shows only the released summary. Change the URL to another appointment ID → **Access denied**.
5. **Admin** `admin@clinic.local` – dashboard charts, add a doctor with photo, schedules weekly grid, user accounts.

> **Speaker notes:** Keep the browser zoomed to 90 %, pre-login each role in separate browser profiles to save time.

---

## Slide 11 – Testing Results (0:50)

* **Playwright + NUnit**: 35 end-to-end test cases in a real browser – **35 passed, 0 failed**
  * 5 features × valid, invalid, prohibited, boundary, accuracy and business-rule scenarios
  * Patient management (required fields, date of birth, unique e-mail, search), booking (past dates, 6-month limit, double booking), status workflow (approve, reject, reschedule, overdue), doctor schedules (overlap, slot length), consultation records (access, author-only editing, finalized lock, one record per appointment, released summaries)
  * Page Object Model; each test starts its own copy of the app with a frozen clock, so results are repeatable
* **System tests on MySQL**: 76 pages crawled for all roles with 0 errors; booking, approval, rescheduling, consultation verified in the database
* 6 defects found and fixed during testing (e.g. MySQL query translation, booking page race condition)

> **Speaker notes:** Testing found real issues – for example one query worked on SQLite but not on MySQL, which we only discovered by running the system on MySQL. Every test marked passed in our document was actually executed.

---

## Slide 12 – Conclusion (0:30)

* All required modules implemented and working on MySQL
* Secure by design: Identity, role and ownership checks, anti-forgery, validation, safe uploads
* Clean MVC architecture with a service layer, view models and partial views
* Future work: SMS/e-mail reminders, billing, 2FA, mobile app

> **Speaker notes:** Paayo shows how MVC, a relational database and good security practices combine into a practical clinic system. Thank you – we're happy to answer questions.
