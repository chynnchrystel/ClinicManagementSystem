# Test Case Document

**System:** CareWell – Clinic Appointment and Patient Management System
**Automated run:** December 7, 2026  **Environment:** Windows 11, .NET SDK 10.0.401, Microsoft Edge 158 (headless), Playwright for .NET 1.65, NUnit 4.4

Two kinds of testing were performed and **only executed tests are marked Pass**:

1. **Automated end-to-end UI tests**: Playwright for .NET + NUnit project
   `ClinicManagementSystem/Tests/ClinicManagementSystem.Tests` (structure and usage: its `README.md`).
   Each test starts the real application on a local port with a private in-memory SQLite database seeded
   with the demo data, then drives it in a real browser through page objects. The server clock and the browser
   clock are frozen at **Tuesday, January 8, 2030, 07:00**, so date rules give the same result on every run.
   Command: `dotnet test ClinicManagementSystem/Tests/ClinicManagementSystem.Tests`.
   Result of the final run: **Passed 39 / Failed 0 / Skipped 0** in 4.0 minutes (raw output: `Docs/test-run-output.txt`).
2. **Manual / scripted system tests against MySQL** (section B, executed November 30, 2026).

Login password for all seeded accounts in the automated tests: `Test@12345` (`appsettings.test.json`); in the MySQL run: `Demo@12345`.

---

## Selected features

Five functional features were selected. Each performs meaningful operations on the database and is reachable
from the sidebar. Individual buttons and fields are not treated as features.

| Feature ID | Feature | Actors | Functional requirements | Main business rules |
|---|---|---|---|---|
| F-01 | User authentication and role-based access | All roles | FR-AUTH-01, 02, 03, 04, 08, 09, 10; FR-USR-01 | Selected role tab must match the account's role; one generic error for bad credentials; password ≥ 8 chars with upper, lower, digit, symbol; lockout after 5 failures for 10 minutes; deactivated accounts cannot sign in; wrong role → Access Denied |
| F-02 | Appointment booking | Patient, Receptionist, Admin | FR-APP-01, 02, 03, 12 | Patient request → Pending, staff booking → Approved; no past date/time; at most 6 months ahead; only inside the doctor's active schedule; no double booking; no booking of a doctor whose specialization is inactive |
| F-03 | Appointment status workflow | Receptionist, Admin, Doctor, Patient | FR-APP-04 … 09 | Allowed transitions only (Completed and Cancelled are final); rejection records a reason; reschedule frees the old slot; patients act only on their own appointments; no completion before the scheduled date; unapproved past requests become Overdue; a doctor's proposed new time needs the patient's answer |
| F-04 | Doctor schedule management | Admin, Doctor | FR-SCH-01 … 06 | End after start; block fits at least one slot; no overlapping active blocks per doctor and day; slot length validated; inactive blocks generate no slots; doctors manage only their own schedule |
| F-05 | Consultation records | Doctor, Admin, Patient | FR-CON-01 … 06; FR-APP-07a | Only the assigned doctor records; receptionists have no access; one record per appointment; early start only for confirmed future visits; Finalized records lock clinical notes; release needs a patient summary; patients see only released summaries |

**Scenario types used:** Valid (successful operation), Invalid (rejected input), Prohibited (forbidden operation),
Boundary (limits), Accuracy (saved and displayed data is correct), Business rule (rule enforcement).

Each test case below is one NUnit test, named after its ID (e.g. `TC-BOOK-05` → `TC_BOOK_05_SameSlotCannotBeBookedTwice`).
"Arrange" steps that would be slow through the UI (e.g. an appointment that is already overdue) are prepared in
the test database; the behaviour under test is always performed in the browser.

## A. Automated end-to-end tests (Playwright + NUnit)

### F-01 – Patient Management, Test Plan TP-001 (`Tests/PatientManagement/PatientManagementTests.cs`)

Requirements FR-01 … FR-08 (SRS section 7.1). Executed December 9, 2026, headless Microsoft Edge, same frozen
clock (T = 2030-01-08). Command:
`dotnet test ClinicManagementSystem/Tests/ClinicManagementSystem.Tests --filter "TestCategory=PatientManagement"`.
Result: **Passed 8 / Failed 0 / Skipped 0**. Every test starts with the user already signed in.
Where the page itself blocks a value (the date picker's maximum, the 60-character input limit), the value is
posted directly so the server-side rule is verified (Test Plan section 4.5).

| Test Case ID | Req. ID | Type | Description | Preconditions / Test data | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|---|---|
| TC-01 | FR-01 | Positive | Register a patient with valid information | Receptionist; Joy Santiago, 2000-05-10, Female, 09171234567, joy.santiago@mail.example, 12 Mabini St., Cebu City | Patients → Register patient → fill the form → Register patient | Record created with status Active; displayed details match the submitted data | Toast "Patient Joy Santiago registered successfully."; profile shows Active, Female, May 10, 2000, the contact number, e-mail and address; database row matches the input | Pass |
| TC-02 | FR-02 | Negative | Register a patient without a last name (BVA: length 0) | Receptionist; same data, last name empty | Fill the form, submit | Rejected with the required-field message; no record created | "The Last Name field is required."; patient count unchanged | Pass |
| TC-03 | FR-03 | Positive / Negative | Date of birth on and just outside both limits | Receptionist; T = 2030-01-08: 2030-01-08, 1910-01-08, 2030-01-09, 1910-01-07 | Register one patient per date (2030-01-09 posted directly) | T and T − 120 years saved; T + 1 day and T − 120 years − 1 day rejected | 2030-01-08 and 1910-01-08 saved; 2030-01-09 → "Date of birth cannot be in the future."; 1910-01-07 → "Please enter a valid date of birth."; nothing saved for the rejected dates | Pass |
| TC-04 | FR-04 | Positive / Negative | First name with exactly 60 and 61 characters | Receptionist; "A" × 60 and "B" × 60 + 1 | Register with 60 characters; check the input's limit; post 61 characters directly | 60 saved and fully displayed; 61 rejected with the maximum-length (60) message | 60-character name saved and shown in full; the input stops at 60 (`maxlength="60"`); 61 posted directly → "The field First Name must be a string with a maximum length of 60."; nothing saved | Pass |
| TC-05 | FR-05 | Negative | Register a patient with an e-mail already in use | Receptionist; e-mail patient@clinic.local (Miguel Torres) | Fill the form, submit | Rejected with the duplicate e-mail message; no record created | "Another patient already uses this email address."; patient count unchanged | Pass |
| TC-06 | FR-06 | Negative | Book an appointment for an inactive patient | Receptionist; Clara Ocampo (seeded Inactive); Dr. Santos, Wed Jan 9, 2030, 9:00 | Open Book Appointment; check the patient list; post the booking with Clara's ID directly | Inactive patient cannot be selected; forced booking rejected; no appointment created | Clara is not in the patient drop-down (Miguel is); forced booking → "This patient record is inactive."; Clara has 0 appointments | Pass |
| TC-07 | FR-07 | Positive / Negative | Search by partial last name and by a term that matches nothing | Receptionist; terms "Torr" and "zzzz" | Patients → type each term in the search box | "Torr" lists only Miguel Torres; "zzzz" lists nothing and shows the empty message | "Torr" → Miguel Torres only; "zzzz" → no rows, "No patients match your search." | Pass |
| TC-08 | FR-08 | Positive | Patient updates own contact number | Miguel Torres signed in; new number 09998887777 | My Profile → change Contact Number → Save changes | New number saved; name, date of birth and gender cannot be edited | No inputs for name, date of birth, gender or e-mail (shown read-only: Miguel Torres, Mar 14, 1994, Male); toast "Your profile has been updated."; database has 09998887777, other fields unchanged | Pass |

The feature sections below were written with the earlier feature numbering (F-01 = authentication … F-05 =
consultations) and have not yet been renumbered to Test Plan TP-001.

### F-01 – User authentication and role-based access (`Tests/Authentication/AuthenticationTests.cs`)

| Test Case ID | Type | Description | Preconditions / Test data | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|---|
| TC-AUTH-01 | Valid | Patient signs in | patient@clinic.local + correct password | Choose **Patients** tab, enter credentials, Sign in | Redirected to the patient dashboard ("Hello, Miguel") | Patient dashboard shown | Pass |
| TC-AUTH-02 | Invalid | Wrong password | patient@clinic.local + `Wrong123!` | Patients tab, sign in | "Invalid email or password."; stays on login page | Message shown, still on login page | Pass |
| TC-AUTH-03 | Business rule | Correct credentials, wrong role tab | patient@clinic.local on **Admin** tab | Sign in | "Invalid email, password, or selected role." | Message shown, not signed in | Pass |
| TC-AUTH-04 | Boundary | Lockout after 5 failures | reception@clinic.local | Wrong password 5 times, then the correct password | Attempts 1–4: generic error; attempt 5: "…locked for 10 minutes."; correct password still refused | As expected | Pass |
| TC-AUTH-05 | Invalid / Boundary | Password rules on registration | Juan Dela Cruz; passwords `Abc123!`, `Abcd1234`, `Abcd123!` | Register with each password | 7 chars → "minimum length of 8"; no symbol → "non alphanumeric" error and no account; `Abcd123!` → account created and signed in | As expected | Pass |
| TC-AUTH-06 | Accuracy | Registration creates a linked patient record | Juan Dela Cruz, born 2000-01-15, juan.delacruz@mail.example | Register; check database; receptionist opens the patient's details | One login and exactly one linked Patient row with the same name, e-mail and birth date; receptionist sees the same details | As expected | Pass |
| TC-AUTH-07 | Prohibited | Patient opens an admin page | Signed in as patient | Open `/Users` | Access Denied page | Access Denied shown | Pass |
| TC-AUTH-08 | Business rule | Deactivated account | Admin deactivates ana.reyes@clinic.local | Admin: Users → Edit → untick Active → Save; Ana signs in | "This account has been deactivated. Please contact the clinic." | As expected | Pass |

### F-02 – Appointment booking (`Tests/AppointmentBooking/AppointmentBookingTests.cs`)

| Test Case ID | Type | Description | Preconditions / Test data | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|---|
| TC-BOOK-01 | Valid | Patient requests an appointment | Miguel; Dr. Santos; Wed Jan 9, 2030 9:00 AM | Book Appointment → doctor → date → slot → reason → Send request; receptionist opens Pending tab | Status **Pending**, confirmation toast; request listed under Pending for the receptionist | As expected | Pass |
| TC-BOOK-02 | Valid | Receptionist books for a patient | Miguel; Dr. Cruz; Wed 10:00 AM | Select patient → doctor → date → slot → reason → Book appointment | Status **Approved** immediately; toast "Appointment booked and approved." | As expected | Pass |
| TC-BOOK-03 | Invalid | Past date and past time | Yesterday (Jan 7); today 6:30 AM (clock 7:00 AM) | Pick yesterday (no slots offered); send it anyway; send today 6:30 | "Please choose today or a future date."; "Appointment date cannot be in the past."; "Appointments cannot be booked in the past."; nothing saved | As expected | Pass |
| TC-BOOK-04 | Boundary | 6-month booking limit | Jul 8, 2030 (= today + 6 months) and Jul 9, 2030 | Book Jul 8 9:00; send Jul 9 9:00 | Jul 8 accepted (Pending); Jul 9 rejected "…at most 6 months in advance." | As expected | Pass |
| TC-BOOK-05 | Business rule | Double booking | Ana and Miguel, Dr. Santos, Wed 9:00 | Ana selects 9:00; Miguel books 9:00; Ana submits | Miguel's booking saved; Ana gets "The selected time slot is already booked…"; 9:00 then shown as taken | As expected | Pass |
| TC-BOOK-06 | Business rule | Outside the doctor's schedule | Dr. Santos; Sunday Jan 13; Wed 9:00 PM | Pick Sunday; send Sunday 9:00 and Wed 21:00 | "The doctor has no schedule on Sundays…"; both requests rejected "…outside the doctor's available schedule." | As expected | Pass |
| TC-BOOK-07 | Business rule | Inactive specialization | Receptionist booking Dr. Santos; admin sets General Medicine Inactive | Receptionist fills the form; admin deactivates the specialization; receptionist submits | "General Medicine is not currently offered, so … cannot be booked."; nothing saved | As expected | Pass |
| TC-BOOK-08 | Accuracy | Saved data matches input | Miguel; Dr. Santos; Wed 10:30 AM; "Blood pressure monitoring" | Book, then read the details page and the database | Details show Wednesday, January 9, 2030, 10:30 AM, Dr. Santos, Miguel Torres and the reason; one history entry "Requested" by patient@clinic.local; database values equal the input | As expected | Pass |

### F-03 – Appointment status workflow (`Tests/AppointmentWorkflow/AppointmentWorkflowTests.cs`)

| Test Case ID | Type | Description | Preconditions / Test data | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|---|
| TC-WF-01 | Valid | Approve from the list | Pending request, Wed 9:00 | Receptionist: Appointments → Pending tab → Approve → confirm | Badge changes to **Approved** without a page reload; toast "Appointment approved."; history "Approved" | As expected | Pass |
| TC-WF-02 | Valid | Reject with reason | Pending request | Details → Decline → reason "Doctor unavailable" → confirm | Status **Cancelled**; history "Rejected" with the reason | As expected | Pass |
| TC-WF-03 | Valid / Accuracy | Reschedule | Approved, Wed 9:00 | Details → Change date/time → Thu Jan 10, 10:00 → confirm | Status **Rescheduled**; history "Moved from … to Jan 10, 2030 10:00 AM"; Wed 9:00 bookable again | As expected | Pass |
| TC-WF-04 | Prohibited | Change a Completed appointment | Completed appointment (yesterday) | Look for Approve/Change date/time; open Reschedule URL directly | No buttons; "A Completed appointment cannot be rescheduled."; status unchanged | As expected | Pass |
| TC-WF-05 | Prohibited | Another patient's appointment | Ana's Approved appointment; signed in as Miguel | Open its details URL; post a cancel request | Access Denied for both; Ana's appointment stays Approved | As expected | Pass |
| TC-WF-06 | Business rule | Complete before the scheduled date | Approved for next Monday; Dr. Santos | No completion button; send a complete request | "An appointment cannot be completed before its scheduled date."; status unchanged | As expected | Pass |
| TC-WF-07 | Business rule | Overdue request | Pending request for yesterday 10:00 | Receptionist opens the details | Badge **Overdue**; "Overdue – this request was not approved in time"; no Approve, only Reschedule | As expected | Pass |
| TC-WF-08 | Business rule | Doctor proposes a new time | Approved visit yesterday 10:00 (consultation overdue) | Dr. Santos: Request new time → Thu 10:00 + reason; receptionist opens it; patient accepts | Pending + awaiting patient; receptionist has no Approve button; after patient accepts: **Rescheduled** at Thu 10:00 | As expected | Pass |

### F-04 – Doctor schedule management (`Tests/DoctorSchedules/DoctorScheduleTests.cs`)

| Test Case ID | Type | Description | Preconditions / Test data | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|---|
| TC-SCH-01 | Valid | Add a schedule block | Admin; Dr. Santos, Saturday 08:00–12:00, 30 min | Doctor Schedules → Add → fill → Save; preview Saturday Jan 12 | "Schedule added."; block on the Saturday column "30-min slots · Active"; 8 free slots 8:00 AM … 11:30 AM | As expected | Pass |
| TC-SCH-02 | Invalid | End before start | Saturday 13:00–09:00 | Fill → Save | "End time must be later than start time."; nothing saved | As expected | Pass |
| TC-SCH-03 | Boundary | Block shorter than one slot | Saturday 09:00–09:20, 30 min | Fill → Save | "The schedule must be long enough for at least one appointment slot."; nothing saved | As expected | Pass |
| TC-SCH-04 | Business rule | Overlapping block | Existing Monday 9:00–12:00 and 13:00–17:00; new Monday 11:00–14:00 | Fill → Save | "This overlaps an existing Monday schedule…"; block count unchanged | As expected | Pass |
| TC-SCH-05 | Boundary | Slot length limits | Slot lengths 14, 15, 60, 61 | Check dropdown options; send each value | Dropdown offers 15, 20, 30, 45, 60; 14 and 61 rejected "Slot length must be between 15 and 60 minutes."; 15 and 60 saved | As expected | Pass |
| TC-SCH-06 | Business rule | Deactivated block | Dr. Santos Wednesday 9:00–12:00 (his only Wednesday block) | Deactivate → confirm; preview Wednesday; patient tries to book Wednesday | Block shows Inactive; "The doctor has no schedule on Wednesdays…"; patient gets no slots | As expected | Pass |
| TC-SCH-07 | Prohibited | Edit another doctor's schedule | Signed in as Dr. Santos; Dr. Cruz's Monday block | Open its Edit URL | Access Denied | Access Denied shown | Pass |

### F-05 – Consultation records (`Tests/Consultations/ConsultationTests.cs`)

| Test Case ID | Type | Description | Preconditions / Test data | Test Steps | Expected Result | Actual Result | Status |
|---|---|---|---|---|---|---|---|
| TC-CON-01 | Valid | Record a consultation | Approved appointment today 9:00, Dr. Santos; "Acute bronchitis", treatment, prescription, follow-up Jan 15, summary, released | Details → Start consultation → fill → Save | "Consultation record saved."; record stored with the entered values; appointment **Completed** | As expected | Pass |
| TC-CON-02 | Prohibited | Another doctor's appointment | Dr. Santos's appointment; signed in as Dr. Cruz | Open Create consultation URL | Access Denied; no record created | As expected | Pass |
| TC-CON-03 | Prohibited | Receptionist opens records | Signed in as receptionist | Open `/Consultations` | Access Denied | Access Denied shown | Pass |
| TC-CON-04 | Business rule | Start consultation early | Approved next Monday 9:00; Pending next Monday 10:00 | Approved: Start consultation early → confirm → Save; Pending: look for button, open URL with `early=true` | Approved → Completed, history "Completed early", Monday 9:00 free again; Pending → no button, "This request has not been approved yet." | As expected | Pass |
| TC-CON-05 | Business rule | Finalized record is locked | Finalized record "Acute bronchitis" | Edit: diagnosis read-only; force "Pneumonia" and change the summary → Save | Lock notice shown; diagnosis stays "Acute bronchitis"; only the summary is updated | As expected | Pass |
| TC-CON-06 | Invalid | Release without summary | Approved appointment today | Fill form, empty summary, Release on → Save | "Write a patient summary before releasing it."; no record; appointment still Approved | As expected | Pass |
| TC-CON-07 | Accuracy | Patient view of records | Released record (summary, follow-up Jan 21) + unreleased draft | Patient opens the released summary, the draft's URL and My Summaries | Summary text and "January 21, 2030" shown; diagnosis and prescription hidden; draft → 404 and not listed | As expected | Pass |
| TC-CON-08 | Prohibited | Duplicate consultation | Appointment with an existing record | Open Create consultation for it | Redirected to the existing record's Edit page; "A consultation record already exists…"; still 1 record | As expected | Pass |

**Total: 39 test cases (8 + 8 + 8 + 7 + 8) – 39 passed, 0 failed.**

### Observation

The SRS (FR-19) states a slot length of **15–60 minutes**. Earlier the form offered 15–60 but the server accepted
any value from 10 to 120. The server range was corrected to 15–60 (`[Range(15, 60)]` in `Models/DoctorSchedule.cs`
and `ViewModels/ScheduleViewModels.cs`, message "Slot length must be between 15 and 60 minutes."); TC-SCH-05 now
verifies 14 and 61 rejected, 15 and 60 saved.

## B. System tests on MySQL (manual / scripted)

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

## C. Defects found and fixed during testing (earlier test rounds)

Test IDs in this table (e.g. TC-PAT-02, TC-DOC-04) refer to the earlier xUnit suite, which was replaced by the Playwright suite in December 2026. No application defects were found in the Playwright run.

| ID | Found by | Defect | Fix | Re-test |
|---|---|---|---|---|
| D-01 | TC-AUTH-06, TC-WF-07 … | SQLite test DB cannot `ORDER BY` TimeSpan columns (500 errors in tests only) | Store TimeSpan as ticks when the provider is SQLite (`ConfigureConventions`); MySQL keeps `TIME` | Pass |
| D-02 | TC-PAT-02 | Test expected class-level and attribute errors at once; MVC runs `IValidatableObject` only after attribute validation passes | Split into two submissions (behaviour is correct) | Pass |
| D-03 | MT-05 | Quick changes on the booking page could show duplicated slot buttons (overlapping AJAX responses) | Request sequence numbers in `booking.js`; only the latest response is rendered | Pass (14 slots, no duplicates) |
| D-04 | MT-05 | `AvailableDoctors` failed on MySQL (nested collection projection not translatable by the MySQL provider); dropdown not filtered | Two flat queries + in-memory grouping; new test TC-WF-08 | Pass |
| D-07 | Code review | Doctor profile and login account out of sync: archived doctors could still sign in and read records; deleting a doctor left the login behind (blocking re-adding the e-mail); an e-mail edit did not change the login | Archive locks the account and archived doctors lose their doctor profile; delete removes the account; e-mail/name edits update the account in the same transaction | Pass (TC-DOC-04…06) |
| D-06 | MT-03 | Stat cards stacked icon above number (Bootstrap `.card` column layout) | `flex-direction: row` on `.stat-card` | Pass (visual) |

## D. Not covered by automated tests

* Visual layout on every screen size (checked manually at desktop width only).
* The automated tests run against SQLite; MySQL-specific behaviour is covered by the manual system tests in section B.
* Modules outside the selected features (doctors, specializations CRUD, contact form, dashboards and charts) are
  not part of the automated suite. Patient management is covered by the F-01 section above (TC-01 … TC-08).
