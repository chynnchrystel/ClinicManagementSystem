# Test Case Document

**System:** CareWell – Clinic Appointment and Patient Management System
**Execution date:** November 30, 2026  **Environment:** Windows 11, .NET SDK 10.0.300, MySQL 8.0.21

Two kinds of testing were performed and **only executed tests are marked Pass**:

1. **Automated tests** – xUnit project `ClinicManagementSystem/Tests/ClinicManagementSystem.Tests`
   (86 test runs: unit tests of the services + integration tests that boot the full MVC app with
   `WebApplicationFactory` on an in-memory SQLite database). Command: `dotnet test ClinicManagementSystem.sln`.
   Result of the final run: **Passed 86 / Failed 0 / Skipped 0** (raw output: `Docs/test-run-output.txt`).
2. **Manual / scripted system tests against MySQL** – the application was run on MySQL
   (`carewell_clinic_db`) and exercised through the browser and HTTP scripts (section C).

Defects found during testing (and fixed before the final run) are listed in section D.

Login password for all seeded test accounts in automated tests: `Test@12345`; in the MySQL run: `Demo@12345`.

---

## A. Automated unit tests (services and business rules)

| Test Case ID | Description | Preconditions | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|
| TC-APP-01 | Create appointment in a free slot | Doctor with Monday 09:00–12:00 schedule; clock = Mon 08:00 | `CreateAsync` for next Monday 09:00 | Succeeds; status Pending; 1 history row | Saved as Pending with 1 history row | Pass |
| TC-APP-02 | Double booking prevention | Appointment at Mon 09:00 exists | Book another patient, same doctor/time | Rejected "already booked"; 1 appointment in DB | Rejected with "already booked"; count = 1 | Pass |
| TC-APP-03 | Patient time clash | Patient booked Mon 09:00 with doctor A | Book same patient, doctor B, same time | Rejected "patient already has…" | Rejected as expected | Pass |
| TC-APP-04 | Past-date booking | Clock = Mon 2030-01-07 | Book 2029-12-31 | Rejected "…past" | Rejected | Pass |
| TC-APP-05 | Outside availability | Schedule Mon 09–12 only | Book Tue 09:00, Mon 14:00, Mon 09:10 | All rejected ("outside…") | All three rejected | Pass |
| TC-APP-06 | Doctor on leave | Doctor status = On Leave | Book free slot | Rejected | Rejected | Pass |
| TC-APP-07 | Slot generation | One booking at 09:00; then clock 10:15 | `GetSlotsAsync` future Monday and today | 6 slots, 5 free; today only 3 free | 6/5 and 3 as expected | Pass |
| TC-APP-08 | Approve → cancel, final state locked | Pending appointment | Approve, cancel, try approve again | First two succeed; third rejected; 3 history rows; slot free | As expected | Pass |
| TC-APP-09 | Complete before date | Approved appointment next week | Change status to Completed | Rejected | Rejected | Pass |
| TC-APP-10 | Reschedule | Approved Mon 09:00 | Reschedule to 10:00 | Status Rescheduled, time 10:00, 09:00 free | As expected | Pass |
| TC-APP-11 | Reschedule into taken slot | 10:00 taken by other patient | Reschedule 09:00 → 10:00 | Rejected | Rejected | Pass |
| TC-APP-12 | Inactive patient | Patient Inactive | Book free slot | Rejected | Rejected | Pass |
| TC-SCH-01 | Overlapping schedule | Mon 09–12 exists | Validate Mon 11–14 | Rejected "overlaps" | Rejected | Pass |
| TC-SCH-02 | Adjacent / other day | Mon 09–12 exists | Validate Mon 12–15 and Tue 09–12 | Both allowed | Both allowed | Pass |
| TC-SCH-03 | End before start | – | Validate Fri 15–13 | Rejected | Rejected | Pass |
| TC-SCH-04 | Edit without self-clash | Existing block | Extend end to 12:30 and validate | Allowed | Allowed | Pass |
| TC-RUL-01 | Status transition matrix (7 cases) | – | Pending→Approved ✓, Pending→Completed ✗, Approved→Completed ✓, Approved→Rescheduled ✓, Rescheduled→Approved ✓, Completed→Cancelled ✗, Cancelled→Approved ✗ | Matches the state machine | All 7 matched | Pass |
| TC-RUL-02 | Patient cancel eligibility | Now = 10:00 | Future approved, past approved, completed | true / false / false | true / false / false | Pass |
| TC-APP-16 | Early completion | Approved and Pending appointments next week | Complete each with `allowEarly` | Approved → Completed and its slot is free; Pending rejected | As expected | Pass |

## B. Automated integration tests (full MVC pipeline, Identity, anti-forgery)

| Test Case ID | Description | Preconditions | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|
| TC-AUTH-01 | Valid login | Seeded admin | GET login, POST credentials + token, GET dashboard | 302 to dashboard; dashboard 200 with "Clinic Overview" | As expected | Pass |
| TC-AUTH-02 | Invalid login | Seeded receptionist | POST wrong password | Form redisplayed "Invalid email or password"; dashboard redirects to login | As expected | Pass |
| TC-AUTH-03 | Unknown e-mail | – | POST unknown e-mail | Same generic message | As expected | Pass |
| TC-AUTH-04 | Logout | Signed in | POST /Account/Logout, GET dashboard | Redirect to login | As expected | Pass |
| TC-AUTH-05 | Protected routes | Anonymous | GET /Dashboard, /Patients, /Appointments, /Consultations, /Users | All redirect to login | All redirected | Pass |
| TC-AUTH-06 | Role-based dashboards | Doctor & patient accounts | Login each, GET / | Doctor sees "Today's Appointments"; patient sees "Next Appointment" | As expected | Pass |
| TC-AUTH-07 | Patient registration | – | POST register form | Redirect to dashboard; Patient row linked to new user | As expected | Pass |
| TC-AUTH-08 | Anti-forgery | Signed in | POST without token | 400 Bad Request | 400 | Pass |
| TC-AUTHZ-01 | Forbidden pages (9 cases) | Patient, receptionist, doctor | Patient → /Patients, /Users, /Consultations, /Doctors/Create; Receptionist → /Users, /Consultations, /Specializations/Create; Doctor → /Patients, /Appointments/Create | Redirect to Access Denied | All 9 redirected | Pass |
| TC-AUTHZ-02 | Allowed pages (8 cases) | Each role | Admin /Users, /Consultations; Receptionist /Patients, /Appointments/Create; Doctor /Consultations, /DoctorSchedules; Patient /Appointments/Create, /Consultations/MySummaries | 200 OK | All 200 | Pass |
| TC-AUTHZ-03 | URL/ID tampering – appointments | Two patients' appointments | Patient opens own and another's Details/{id} | Own 200; other → Access Denied | As expected | Pass |
| TC-AUTHZ-04 | Doctor vs unassigned consultation | Consultation of another doctor's patient | Dr. Santos opens Details and Edit | Access Denied | Access Denied | Pass |
| TC-AUTHZ-05 | Released summaries only | Own unreleased record, other patient's released record | Patient opens Summary/{id} and Details/{id} | 404, 404, Access Denied | As expected | Pass |
| TC-AUTHZ-06 | Patient cannot approve via AJAX | Own Pending appointment | POST /Appointments/UpdateStatus approve | 403; status unchanged | 403; still Pending | Pass |
| TC-AUTHZ-07 | Doctor cannot edit other doctor's schedule | Dr. Lim's schedule | Dr. Santos GET Edit | Access Denied | Access Denied | Pass |
| TC-PAT-01 | Patient CRUD + live search | Receptionist | Create → Details → AJAX search → Edit → Deactivate | Each step redirects correctly; partial HTML only for AJAX; DB shows new name/phone and Inactive | As expected | Pass |
| TC-PAT-02 | Patient validation | Receptionist | Submit empty first name; submit future birth date | Form redisplayed with both errors; no row added | As expected | Pass |
| TC-SPEC-01 | Specialization CRUD | Admin | Create "Neurology", duplicate, edit to Inactive, delete | Created; duplicate rejected; updated; deleted | As expected | Pass |
| TC-SPEC-02 | In-use specialization | Cardiology has doctors | Delete Cardiology | Deactivated, not deleted | Deactivated | Pass |
| TC-DOC-01 | Doctor CRUD with login | Admin | Create (with account), log in as new doctor, edit to On Leave, delete | All succeed; doctor can log in; record removed | As expected | Pass |
| TC-DOC-02 | Duplicate license | Existing PRC-0102345 | Create doctor with same license | "already registered" | As expected | Pass |
| TC-DOC-03 | Malicious upload | Admin | Upload "photo.png" containing non-image bytes | Rejected "does not match a valid image"; no doctor saved | As expected | Pass |
| TC-DOC-04 | Archive blocks the doctor's login | Doctor with login and a past completed visit, signed in | Admin deletes (→ archived); try new login; reuse old session; admin restores; log in | New login refused; old session shows none of the doctor's appointments; after restore login works | As expected | Pass |
| TC-DOC-05 | Delete removes the login | Doctor with login, no appointments | Admin deletes; re-create with the same e-mail and a login | Account removed; re-create succeeds and is linked | As expected | Pass |
| TC-DOC-06 | E-mail change follows to the login | Doctor with login | Edit e-mail to the receptionist's e-mail; then to a new e-mail; log in with new and old | First edit rejected ("Another user account already uses this email"); new e-mail logs in, old one fails | As expected | Pass |
| TC-SCH-05 | Schedule create + overlap (web) | Dr. Santos, no Sunday block | Add Sun 09–11, then Sun 10:30–12 | First saved; second "overlaps"; 1 Sunday block | As expected | Pass |
| TC-SCH-06 | Deactivate schedule | Dr. Lim Wednesday block | Toggle status, request Wednesday slots | No slots returned | `"slots":[]` | Pass |
| TC-WF-01 | Full appointment lifecycle | Patient Ana, receptionist | Patient requests (with tampered PatientId=1) → receptionist approves via AJAX → reschedules → patient cancels | Booked for Ana (not #1); history Requested→Approved→Rescheduled→Cancelled; date = new date | As expected | Pass |
| TC-WF-02 | Double booking via web | Receptionist | Book slot for patient A, then same slot for patient B | Second form shows "already booked"; 1 row | As expected | Pass |
| TC-WF-03 | Past date via web | Patient | POST date 3 days ago | "cannot be in the past" | As expected | Pass |
| TC-WF-04 | Reject request | Pending future appointment | AJAX reject with reason | Status Cancelled; remarks "Request declined: …" | As expected | Pass |
| TC-WF-05 | Consultation creation | Approved appointment yesterday | Doctor opens Create, posts form (release + complete) | Record saved; appointment Completed; second Create redirects to Edit | As expected | Pass |
| TC-WF-06 | Consultation for other doctor | Dr. Lim's appointment | Dr. Santos GET Consultations/Create | Access Denied | Access Denied | Pass |
| TC-WF-07 | Calendar & AJAX filter | Receptionist | GET CalendarEvents (±30 days); AJAX /Appointments?status=Completed | Events returned; partial contains only Completed badges | As expected | Pass |
| TC-WF-08 | AJAX doctor lookup | Patient | GET AvailableDoctors?specializationId=Cardiology | Only cardiologists; working days include Monday | As expected | Pass |
| TC-WF-10 | Start consultation early | Dr. Santos, approved appointment in 10 days | Details shows the early button; normal Create refused; Create with `early=true`; POST with complete unticked | Form shows "Early consultation"; appointment Completed; history "Completed early" | As expected | Pass |
| TC-WF-11 | Early start limits | Pending appointment; approved appointment of Dr. Santos | Santos opens pending with `early=true`; Dr. Lim opens Santos's appointment with `early=true` | No early button and refused for pending; Access Denied for Dr. Lim | As expected | Pass |

## C. System tests on MySQL (manual / scripted)

| Test Case ID | Description | Preconditions | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|
| MT-01 | Migration on MySQL | Empty server schema | `dotnet ef database update` | Tables, FKs and indexes created | Migration `InitialCreate` applied | Pass |
| MT-02 | Startup seeding | Empty DB | Run app | Roles, accounts, demo data created | Log: "Demo data seeded." | Pass |
| MT-03 | Admin dashboard | Admin signed in | Open dashboard | Statistics from MySQL, charts rendered | 11 patients, 6 doctors, 52 appointments; both charts shown | Pass |
| MT-04 | Page crawl per role | 4 demo accounts | Script GETs 76 pages/endpoints (all modules, filters, details, edit forms, JSON endpoints) | All 200, no exception text | 76 × 200, 0 failures | Pass |
| MT-05 | Patient booking in browser | Patient signed in | Specialization Cardiology → Dr. Lim → next Monday → 9:00 AM → reason → submit | Pending appointment #53 created, toast shown | Appointment #53 Pending, history "Requested" | Pass |
| MT-06 | AJAX approve on MySQL | #53 Pending | Receptionist POST UpdateStatus approve | JSON success, status Approved | `{"success":true,"status":"Approved"}` | Pass |
| MT-07 | Double booking on MySQL | #53 at Mon 09:00 | Receptionist books other patient same slot | "already booked" | "The selected time slot is already booked…" | Pass |
| MT-08 | Reschedule on MySQL | #53 Approved | Reschedule to 10:30 | Status 3, time 10:30, history row | Status 3, 10:30:00; history Requested/Approved/Rescheduled | Pass |
| MT-09 | Consultation on MySQL | Dr. Santos appointment today | Post consultation (release + complete) | Record saved, appointment status 4 | Saved, status 4 | Pass |
| MT-10 | Schedule overlap on MySQL | Santos Mon 09–12 | Add Mon 10–11 | Rejected | "This overlaps an existing Monday schedule (9:00 AM – 12:00 PM)" | Pass |
| MT-11 | Create specialization / patient / contact message | Admin, receptionist, anonymous | Submit forms | Rows saved | "ENT (Otolaryngology)", patient #13 Joy Santiago, contact message stored | Pass |

## D. Defects found and fixed during testing

| ID | Found by | Defect | Fix | Re-test |
|---|---|---|---|---|
| D-01 | TC-AUTH-06, TC-WF-07 … | SQLite test DB cannot `ORDER BY` TimeSpan columns (500 errors in tests only) | Store TimeSpan as ticks when the provider is SQLite (`ConfigureConventions`); MySQL keeps `TIME` | Pass |
| D-02 | TC-PAT-02 | Test expected class-level and attribute errors at once; MVC runs `IValidatableObject` only after attribute validation passes | Split into two submissions (behaviour is correct) | Pass |
| D-03 | MT-05 | Quick changes on the booking page could show duplicated slot buttons (overlapping AJAX responses) | Request sequence numbers in `booking.js`; only the latest response is rendered | Pass (14 slots, no duplicates) |
| D-04 | MT-05 | `AvailableDoctors` failed on MySQL (nested collection projection not translatable by the MySQL provider); dropdown not filtered | Two flat queries + in-memory grouping; new test TC-WF-08 | Pass |
| D-07 | Code review | Doctor profile and login account out of sync: archived doctors could still sign in and read records; deleting a doctor left the login behind (blocking re-adding the e-mail); an e-mail edit did not change the login | Archive locks the account and archived doctors lose their doctor profile; delete removes the account; e-mail/name edits update the account in the same transaction | Pass (TC-DOC-04…06) |
| D-06 | MT-03 | Stat cards stacked icon above number (Bootstrap `.card` column layout) | `flex-direction: row` on `.stat-card` | Pass (visual) |

## E. Not covered by automated tests

* Visual layout on every screen size (checked manually at desktop width only).
* Account lockout after 5 failures (configured via Identity options; not executed).
