# Test Case Document

**System:** Paayo – Clinic Appointment and Patient Management System
**Test plan:** TP-001 (`Docs/02_LhychiePlan_TestPlan.docx`) – 5 features, 35 test cases
**Automated run:** December 12, 2026  **Environment:** Windows 11, .NET SDK 11.0.101 (targeting .NET 10), Microsoft Edge (headless), Playwright for .NET 1.65, NUnit 4.4

Two kinds of testing were performed and **only executed tests are marked Pass**:

1. **Automated end-to-end UI tests**: Playwright for .NET + NUnit project
   `ClinicManagementSystem/Tests/ClinicManagementSystem.Tests` (structure and usage: its `README.md`).
   Each test starts the real application on a local port with a private in-memory SQLite database seeded
   with the demo data, then drives it in a real browser through page objects. The server clock and the browser
   clock are frozen at **Tuesday, January 8, 2030, 07:00**, so date rules give the same result on every run.
   Command: `dotnet test ClinicManagementSystem/Tests/ClinicManagementSystem.Tests` (the 35 test cases of Test Plan TP-001).
   Result of the final run: **Passed 35 / Failed 0 / Skipped 0** in 3.7 minutes (raw output: `Docs/test-run-output.txt`).
2. **Manual / scripted system tests against MySQL** (section B: MT-01 to MT-11 executed November 30, 2026; MT-12 to MT-17 executed December 12, 2026).

Login password for all seeded accounts in the automated tests: `Test@12345` (`appsettings.test.json`); in the MySQL run: `Demo@12345`.

---

## Selected features

Five functional features were selected. Each performs meaningful operations on the database and is reachable
from the sidebar. Individual buttons and fields are not treated as features.

| Feature ID | Feature | Actors | Functional requirements | Test cases | Main business rules tested |
|---|---|---|---|---|---|
| F-01 | Patient management | Receptionist, Admin, Doctor (view assigned), Patient (own profile) | FR-PAT-01 … 08 | TC-PAT-01 … 08 (8) | First name, last name, date of birth, gender and contact number required; date of birth from today − 120 years up to today; names at most 60 characters; patient e-mail unique; inactive patients cannot be booked; search by name, ID, phone or e-mail; patients edit only their contact details |
| F-02 | Appointment booking | Patient, Receptionist, Admin | FR-BOOK-01 … 07 | TC-BOOK-01 … 07 (7) | Patient request → Pending, staff booking → Approved; no past date/time; at most 6 months ahead; no double booking; only inside the doctor's active schedule; saved data matches the input |
| F-03 | Appointment status workflow | Receptionist, Admin, Doctor, Patient | FR-WF-01 … 07 | TC-WF-01 … 07 (7) | Approve; reject with an optional reason (→ Cancelled); reschedule frees the old slot; Completed is final; patients act only on their own appointments; no completion before the scheduled date (except "Start consultation early"); unapproved past requests become Overdue |
| F-04 | Doctor schedule management | Admin, Doctor | FR-SCH-01 … 06 | TC-SCH-01 … 06 (6) | Block generates the bookable slots; block fits at least one slot; no overlapping active blocks per doctor and day; slot length 15–60 minutes; inactive blocks generate no slots; doctors manage only their own schedule |
| F-05 | Consultation records | Doctor, Admin, Patient | FR-CON-01 … 07 | TC-CON-01 … 07 (7) | Only the assigned doctor records; only the author edits a record; Finalized records lock clinical notes; release needs a patient summary; patients see only released summaries; one record per appointment |

**Type column (as in Test Plan TP-001):** Positive (valid input or action, expected to succeed), Negative (invalid
input or forbidden action, expected to be rejected), Positive / Negative (a boundary test that checks a value on the
limit and a value just outside it).

Test case and requirement IDs are numbered per feature, as in Test Plan TP-001 (section 7): `TC-<code>-<nn>` verifies
`FR-<code>-<nn>`, where the code is PAT (F-01), BOOK (F-02), WF (F-03), SCH (F-04) or CON (F-05).
Each test case below is one NUnit test, named after its ID (e.g. `TC-BOOK-05` → `TC_BOOK_05_SameSlotCannotBeBookedTwice`).
"Arrange" steps that would be slow through the UI (e.g. an appointment that is already overdue) are prepared in
the test database; the behaviour under test is always performed in the browser.

## A. Automated end-to-end tests (Playwright + NUnit)

All paths below are relative to `ClinicManagementSystem/Tests/ClinicManagementSystem.Tests/`. Every test starts with
the user already signed in. Where the page itself blocks a value (a date picker's limit, a drop-down, the
60-character input limit), the value is posted directly so the server-side rule is still verified.

### F-01 – Patient management (`Tests/F01_PatientManagement/PatientManagementTests.cs`)

| Test Case ID | Req. ID | Type | Description | Preconditions / Test data | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|---|---|
| TC-PAT-01 | FR-PAT-01 | Positive | Register a patient with valid information | Receptionist; Joy Santiago, 2000-05-10, Female, 09171234567, joy.santiago@mail.example, 12 Mabini St., Cebu City | Patients → Register patient → fill the form → Register patient | Record created with status Active; displayed details match the submitted data | Toast "Patient Joy Santiago registered successfully."; profile shows Active, Female, May 10, 2000, the contact number, e-mail and address; database row matches the input | Pass |
| TC-PAT-02 | FR-PAT-02 | Negative | Register a patient without a last name (BVA: length 0) | Receptionist; same data, last name empty | Fill the form, submit | Rejected with the required-field message; no record created | "The Last Name field is required."; patient count unchanged | Pass |
| TC-PAT-03 | FR-PAT-03 | Positive / Negative | Date of birth on and just outside both limits | Receptionist; T = 2030-01-08: 2030-01-08, 1910-01-08, 2030-01-09, 1910-01-07 | Register one patient per date (2030-01-09 posted directly) | T and T − 120 years saved; T + 1 day and T − 120 years − 1 day rejected | 2030-01-08 and 1910-01-08 saved; 2030-01-09 → "Date of birth cannot be in the future."; 1910-01-07 → "Please enter a valid date of birth."; nothing saved for the rejected dates | Pass |
| TC-PAT-04 | FR-PAT-04 | Positive / Negative | First name with exactly 60 and 61 characters | Receptionist; "A" × 60 and "B" × 61 | Register with 60 characters; check the input's limit; post 61 characters directly | 60 saved and fully displayed; 61 rejected with the maximum-length (60) message | 60-character name saved and shown in full; the input stops at 60 (`maxlength="60"`); 61 posted directly → "The field First Name must be a string with a maximum length of 60."; nothing saved | Pass |
| TC-PAT-05 | FR-PAT-05 | Negative | Register a patient with an e-mail already in use | Receptionist; e-mail patient@clinic.local (Miguel Torres) | Fill the form, submit | Rejected with the duplicate e-mail message; no record created | "Another patient already uses this email address."; patient count unchanged | Pass |
| TC-PAT-06 | FR-PAT-06 | Negative | Book an appointment for an inactive patient | Receptionist; Clara Ocampo (seeded Inactive); Dr. Santos, Wed Jan 9, 2030, 9:00 | Open Book Appointment; check the patient list; post the booking with Clara's ID directly | Inactive patient cannot be selected; forced booking rejected; no appointment created | Clara is not in the patient drop-down (Miguel is); forced booking → "This patient record is inactive."; Clara has 0 appointments | Pass |
| TC-PAT-07 | FR-PAT-07 | Positive / Negative | Search by partial last name and by a term that matches nothing | Receptionist; terms "Torr" and "zzzz" | Patients → type each term in the search box | "Torr" lists only Miguel Torres; "zzzz" lists nothing and shows the empty message | "Torr" → Miguel Torres only; "zzzz" → no rows, "No patients match your search." | Pass |
| TC-PAT-08 | FR-PAT-08 | Positive | Patient updates own contact number | Miguel Torres signed in; new number 09998887777 | My Profile → change Contact Number → Save changes | New number saved; name, date of birth and gender cannot be edited | No inputs for name, date of birth, gender or e-mail (shown read-only: Miguel Torres, Mar 14, 1994, Male); toast "Your profile has been updated."; database has 09998887777, other fields unchanged | Pass |

### F-02 – Appointment booking (`Tests/F02_AppointmentBooking/AppointmentBookingTests.cs`)

| Test Case ID | Req. ID | Type | Description | Preconditions / Test data | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|---|---|
| TC-BOOK-01 | FR-BOOK-01 | Positive | Patient requests an appointment | Miguel; Dr. Santos; Wed Jan 9, 2030 9:00 AM | Book Appointment → doctor → date → slot → reason → Send request; receptionist opens Pending tab | Status **Pending**, confirmation toast; request listed under Pending for the receptionist | As expected | Pass |
| TC-BOOK-02 | FR-BOOK-02 | Positive | Receptionist books for a patient | Miguel; Dr. Cruz; Wed 10:00 AM | Select patient → doctor → date → slot → reason → Book appointment | Status **Approved** immediately; toast "Appointment booked and approved." | As expected | Pass |
| TC-BOOK-03 | FR-BOOK-03 | Negative | Past date and past time | Yesterday (Jan 7); today 6:30 AM (clock 7:00 AM) | Pick yesterday (no slots offered); send it anyway; send today 6:30 | "Please choose today or a future date."; "Appointment date cannot be in the past."; "Appointments cannot be booked in the past."; nothing saved | As expected | Pass |
| TC-BOOK-04 | FR-BOOK-04 | Positive / Negative | 6-month booking limit | Jul 8, 2030 (= today + 6 months) and Jul 9, 2030 | Book Jul 8 9:00; send Jul 9 9:00 | Jul 8 accepted (Pending); Jul 9 rejected "…at most 6 months in advance." | As expected | Pass |
| TC-BOOK-05 | FR-BOOK-05 | Negative | Double booking | Ana and Miguel, Dr. Santos, Wed 9:00 | Ana selects 9:00; Miguel books 9:00; Ana submits | Miguel's booking saved; Ana gets "The selected time slot is already booked…"; 9:00 then shown as taken | As expected | Pass |
| TC-BOOK-06 | FR-BOOK-06 | Negative | Outside the doctor's schedule | Dr. Santos; Sunday Jan 13; Wed 9:00 PM | Pick Sunday; send Sunday 9:00 and Wed 21:00 | "The doctor has no schedule on Sundays…"; both requests rejected "…outside the doctor's available schedule." | As expected | Pass |
| TC-BOOK-07 | FR-BOOK-07 | Positive | Saved data matches input | Miguel; Dr. Santos; Wed 10:30 AM; "Blood pressure monitoring" | Book, then read the details page and the database | Details show Wednesday, January 9, 2030, 10:30 AM, Dr. Santos, Miguel Torres and the reason; one history entry "Requested" by patient@clinic.local; database values equal the input | As expected | Pass |

### F-03 – Appointment status workflow (`Tests/F03_AppointmentWorkflow/AppointmentWorkflowTests.cs`)

| Test Case ID | Req. ID | Type | Description | Preconditions / Test data | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|---|---|
| TC-WF-01 | FR-WF-01 | Positive | Approve from the list | Pending request, Wed 9:00 | Receptionist: Appointments → Pending tab → Approve → confirm | Badge changes to **Approved** without a page reload; toast "Appointment approved."; history "Approved" | As expected | Pass |
| TC-WF-02 | FR-WF-02 | Positive | Reject with reason | Pending request | Details → Decline → reason "Doctor unavailable" → confirm | Status **Cancelled**; history "Rejected" with the reason | As expected | Pass |
| TC-WF-03 | FR-WF-03 | Positive | Reschedule | Approved, Wed 9:00 | Details → Change date/time → Thu Jan 10, 10:00 → confirm | Status **Rescheduled**; history "Moved from Jan 9, 2030 9:00 AM to Jan 10, 2030 10:00 AM"; Wed 9:00 bookable again | As expected | Pass |
| TC-WF-04 | FR-WF-04 | Negative | Change a Completed appointment | Completed appointments: yesterday 9:00 and today 9:00 | Look for Approve/Change date/time; open Reschedule URL of yesterday's directly; post an approve request for each directly | No buttons; "A Completed appointment cannot be rescheduled."; both approve requests refused; status unchanged | As expected | Pass |
| TC-WF-05 | FR-WF-05 | Negative | Another patient's appointment | Ana's Approved appointment; signed in as Miguel | Open its details URL; post a cancel request | Access Denied for both; Ana's appointment stays Approved | As expected | Pass |
| TC-WF-06 | FR-WF-06 | Negative | Complete before the scheduled date | Approved for next Monday; Dr. Santos | No completion button; send a complete request | "An appointment cannot be completed before its scheduled date."; status unchanged | As expected | Pass |
| TC-WF-07 | FR-WF-07 | Negative | Overdue request | Pending request for yesterday 10:00 | Receptionist opens the details; post an approve request directly | Badge **Overdue**; "Overdue – this request was not approved in time"; no Approve, only Reschedule; direct approve refused ("This request is overdue…"); status stays Pending | As expected | Pass |

### F-04 – Doctor schedule management (`Tests/F04_DoctorSchedules/DoctorScheduleTests.cs`)

| Test Case ID | Req. ID | Type | Description | Preconditions / Test data | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|---|---|
| TC-SCH-01 | FR-SCH-01 | Positive | Add a schedule block | Admin; Dr. Santos, Saturday 08:00–12:00, 30 min | Doctor Schedules → Add → fill → Save; preview Saturday Jan 12 | "Schedule added."; block on the Saturday column "30-min slots · Active"; 8 free slots 8:00 AM … 11:30 AM | As expected | Pass |
| TC-SCH-02 | FR-SCH-02 | Negative | Block shorter than one slot | Saturday 09:00–09:20, 30 min | Fill → Save | "The schedule must be long enough for at least one appointment slot."; nothing saved | As expected | Pass |
| TC-SCH-03 | FR-SCH-03 | Negative | Overlapping block | Existing Monday 9:00–12:00 and 13:00–17:00; new Monday 11:00–14:00 | Fill → Save | "This overlaps an existing Monday schedule…"; block count unchanged | As expected | Pass |
| TC-SCH-04 | FR-SCH-04 | Positive / Negative | Slot length limits | Slot lengths 14, 15, 60, 61 | Check drop-down options; send each value | Drop-down offers 15, 20, 30, 45, 60; 14 and 61 rejected "Slot length must be between 15 and 60 minutes."; 15 and 60 saved | As expected | Pass |
| TC-SCH-05 | FR-SCH-05 | Positive | Deactivated block | Dr. Santos Wednesday 9:00–12:00 (his only Wednesday block) | Deactivate → confirm; preview Wednesday; patient tries to book Wednesday | Block shows Inactive; "The doctor has no schedule on Wednesdays…"; patient gets no slots | As expected | Pass |
| TC-SCH-06 | FR-SCH-06 | Negative | Edit another doctor's schedule | Signed in as Dr. Santos; Dr. Cruz's Monday block | Open its Edit URL; post an edit directly; post a deactivate request directly | Access Denied each time; block unchanged | Access Denied shown each time; block unchanged | Pass |

### F-05 – Consultation records (`Tests/F05_Consultations/ConsultationTests.cs`)

| Test Case ID | Req. ID | Type | Description | Preconditions / Test data | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|---|---|
| TC-CON-01 | FR-CON-01 | Positive | Record a consultation | Approved appointment today 9:00, Dr. Santos; "Acute bronchitis", treatment, prescription, follow-up Jan 15, summary, Finalized, released | Details → Start consultation → fill → Save | "Consultation record saved."; every entered field stored (date, diagnosis, treatment, prescription, follow-up, summary), Finalized and released; appointment **Completed** | As expected | Pass |
| TC-CON-02 | FR-CON-02 | Negative | Another doctor's appointment | Dr. Santos's appointment; signed in as Dr. Cruz | Open Create consultation URL; post a consultation directly | Access Denied both times; no record created | As expected | Pass |
| TC-CON-03 | FR-CON-03 | Positive / Negative | Finalized record is locked | Finalized record "Acute bronchitis" | Edit: diagnosis read-only; force "Pneumonia" and change the summary → Save | Lock notice shown; diagnosis stays "Acute bronchitis"; only the summary is updated | As expected | Pass |
| TC-CON-04 | FR-CON-04 | Negative | Release without summary | Approved appointment today | Fill form, empty summary, Release on → Save | "Write a patient summary before releasing it."; no record; appointment still Approved | As expected | Pass |
| TC-CON-05 | FR-CON-05 | Positive / Negative | Patient view of records | Released record (summary, follow-up Jan 21) + unreleased draft | Patient opens the released summary, the draft's URL and My Summaries | Summary text and "January 21, 2030" shown; diagnosis and prescription hidden; draft → 404 and not listed | As expected | Pass |
| TC-CON-06 | FR-CON-06 | Negative | Duplicate consultation | Appointment with an existing record | Open Create consultation for it | Redirected to the existing record's Edit page; "A consultation record already exists…"; still 1 record | As expected | Pass |
| TC-CON-07 | FR-CON-07 | Positive / Negative | Edit another doctor's record | Dr. Santos's Draft record "Acute bronchitis"; signed in as Dr. Cruz | Open its Edit URL; post an edit directly ("Pneumonia", changed notes and summary, Finalized, released); then Dr. Santos edits the diagnosis | Dr. Cruz: Access Denied both times, record unchanged; Dr. Santos: "Consultation record updated.", new diagnosis saved | As expected | Pass |

### Summary

| Feature | Test cases | Passed | Failed |
|---|---|---|---|
| F-01 Patient management | 8 | 8 | 0 |
| F-02 Appointment booking | 7 | 7 | 0 |
| F-03 Appointment status workflow | 7 | 7 | 0 |
| F-04 Doctor schedule management | 6 | 6 | 0 |
| F-05 Consultation records | 7 | 7 | 0 |
| **Total** | **35** | **35** | **0** |

**Total: 35 test cases in Test Plan TP-001 (F-01 … F-05: 8 + 7 + 7 + 6 + 7) – 35 passed, 0 failed.**

### Observation

The requirement FR-SCH-04 states a slot length of **15–60 minutes**. Earlier the form offered 15–60 but the server
accepted any value from 10 to 120. The server range was corrected to 15–60 (`[Range(15, 60)]` in
`Models/DoctorSchedule.cs` and `ViewModels/ScheduleViewModels.cs`, message "Slot length must be between 15 and 60
minutes."); TC-SCH-04 now verifies 14 and 61 rejected, 15 and 60 saved.

## B. System tests on MySQL (manual / scripted)

MT-01 to MT-11 were executed on November 30, 2026. MT-12 to MT-17 were executed by hand on December 12, 2026, after the
December database changes, and MT-18 and MT-19 later the same day, after the search and remarks fixes. Appointment numbers belong to the database used on that date.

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
| MT-12 | Migrations after the December updates | App started on the existing database | `SELECT MigrationId FROM __EFMigrationsHistory`; show column `AwaitingPatientConfirmation`; show index `IX_Doctors_Email` | 3 migrations, the new column, a unique index | `InitialCreate`, `AppointmentAwaitingPatientConfirmation` and `DoctorEmailUnique` listed; column present; `Non_unique` = 0 | Pass |
| MT-13 | Booking to reschedule in browser | Patient and receptionist accounts | Patient books Dr. Santos; receptionist approves, then changes the time | Status 1, then 2, then 3 with the new time | Appointment #54 Pending → Approved → Rescheduled, moved from 10:30 AM to 2:00 PM on December 14; status 3 in MySQL | Pass |
| MT-14 | Consultation started early | #54 Rescheduled, not yet due | Dr. Santos clicks Start consultation early, enters a diagnosis and saves | Record saved, appointment status 4 | Consultation #29 saved as Draft; #54 status 4 | Pass |
| MT-15 | Doctor proposes a new time, patient accepts | #38 Approved; its date set to December 11 by SQL so that the visit is overdue | Dr. Santos requests a new time with a reason; patient Ana Reyes accepts it | Pending until the patient answers, then Rescheduled | Status 1 and "New time proposed to the patient"; after accepting, status 3, awaiting 0, December 14 at 9:00 AM | Pass |
| MT-16 | Duplicate doctor email | Dr. Santos exists | Admin adds a doctor with the same email | Rejected | Duplicate email refused | Pass |
| MT-17 | Menu pages per role | 4 demo accounts | Open every menu item as admin, receptionist, doctor and patient | No page shows an error | All pages opened without errors | Pass |
| MT-18 | Full-name search | Patient Miguel Torres has appointments | Search "Miguel Torres" in Appointments | The patient's appointments are listed | Appointments found by full name | Pass |
| MT-19 | Very long cancel reason | A test appointment that can be cancelled | Cancel it with a very long reason | Appointment cancelled, no error page | Cancelled without an error | Pass |

## C. Defects found and fixed during testing (earlier test rounds)

Test IDs in this table (e.g. TC-PAT-02, TC-DOC-04, TC-WF-08) refer to earlier test suites (the xUnit suite and the
first 39-case Playwright suite), not to the 35 test cases in section A. No application defects were found in the
final Playwright run. D-05 concerned the AI assistant and was removed from this list with that feature on December 3, 2026.

| ID | Found by | Defect | Fix | Re-test |
|---|---|---|---|---|
| D-01 | TC-AUTH-06 (since removed), TC-WF-07 … | SQLite test DB cannot `ORDER BY` TimeSpan columns (500 errors in tests only) | Store TimeSpan as ticks when the provider is SQLite (`ConfigureConventions`); MySQL keeps `TIME` | Pass |
| D-02 | TC-PAT-02 | Test expected class-level and attribute errors at once; MVC runs `IValidatableObject` only after attribute validation passes | Split into two submissions (behaviour is correct) | Pass |
| D-03 | MT-05 | Quick changes on the booking page could show duplicated slot buttons (overlapping AJAX responses) | Request sequence numbers in `booking.js`; only the latest response is rendered | Pass (14 slots, no duplicates) |
| D-04 | MT-05 | `AvailableDoctors` failed on MySQL (nested collection projection not translatable by the MySQL provider); dropdown not filtered | Two flat queries + in-memory grouping; new test TC-WF-08 (since removed) | Pass |
| D-07 | Code review | Doctor profile and login account out of sync: archived doctors could still sign in and read records; deleting a doctor left the login behind (blocking re-adding the e-mail); an e-mail edit did not change the login | Archive locks the account and archived doctors lose their doctor profile; delete removes the account; e-mail/name edits update the account in the same transaction | Pass (TC-DOC-04…06) |
| D-06 | MT-03 | Stat cards stacked icon above number (Bootstrap `.card` column layout) | `flex-direction: row` on `.stat-card` | Pass (visual) |

## D. Not covered by automated tests

* Visual layout on every screen size (checked manually at desktop width only).
* The automated tests run against SQLite; MySQL-specific behaviour is covered by the manual system tests in section B.
* Two bookings made at the same moment (SRS APP-05): TC-BOOK-05 books the same slot one after the other, and
  so does MT-07 on MySQL. The simultaneous case has not been verified.
* Modules outside the five selected features (doctors, specializations CRUD, patient deactivation, contact form,
  dashboards and charts) are not part of the automated suite. Authentication (sign-in, registration, password
  rules, lockout, user accounts) is outside Test Plan TP-001 and has no automated tests.
* Five cases from the earlier 39-case suite were removed when Test Plan TP-001 was set at 35 test cases, so these
  rules are no longer covered by an automated test: booking a doctor whose specialization is inactive; a doctor
  proposing a new time that the patient must accept; a schedule block whose end time is before its start time; a
  receptionist opening consultation records; and starting a confirmed consultation early.
