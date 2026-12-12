# Paayo Clinic – UI Test Suite (Playwright for .NET + NUnit)

End-to-end tests that drive the real Paayo Clinic web app through a real browser.
They cover the five major features of Test Plan TP-001 with 34 test cases, numbered per feature:
TC-PAT-01 … 08, TC-BOOK-01 … 07, TC-WF-01 … 07, TC-SCH-01 … 06 and TC-CON-01 … 06.
Authentication is out of scope: every test signs in through a demo account as a precondition.

## How it works

* **No MySQL needed.** Each test starts its own copy of the app (`Core/ClinicAppHost.cs`) on a free
  local port, with a private in-memory SQLite database filled with the normal demo data.
* **Fixed clock.** The server clock and the browser clock are frozen at **Tuesday 8 January 2030, 07:00**
  (`appsettings.test.json` → `ClinicNow`). Rules like "no bookings in the past", "6 months ahead" and
  "overdue" therefore give the same result on every run.
* **Page Object Model.** Tests never use raw selectors; they call page objects in `Pages/`.
* **Arrange through the database, act through the browser.** `Utils/DbHelper.cs` sets up situations that
  would be slow to build by clicking (e.g. an appointment that is already overdue) and checks what was saved.
  The behaviour under test always goes through the UI.
* **Evidence on failure.** A full-page screenshot and a Playwright trace are saved to
  `bin/Debug/net10.0/TestResults/artifacts/` and attached to the test result.

## Folder structure

```
ClinicManagementSystem.Tests/
├─ Base/
│  └─ BaseTest.cs              Starts the app + browser per test, login helper, screenshots/traces on failure
├─ Config/
│  └─ TestSettings.cs          Reads appsettings.test.json (overridable with environment variables)
├─ Core/
│  ├─ ClinicAppHost.cs         Runs the web app on Kestrel with SQLite and the frozen clock
│  └─ FixedClinicClock.cs      The frozen TimeProvider
├─ Pages/                      Page objects (one per screen)
│  ├─ BasePage.cs              Toasts, validation messages, confirm dialog, Access Denied
│  ├─ LoginPage.cs  DashboardPage.cs
│  ├─ PatientsListPage.cs  PatientFormPage.cs  PatientDetailsPage.cs  MyProfilePage.cs
│  ├─ BookAppointmentPage.cs  AppointmentsListPage.cs  AppointmentDetailsPage.cs  ReschedulePage.cs
│  ├─ DoctorSchedulesPage.cs  ScheduleFormPage.cs
│  └─ ConsultationFormPage.cs  VisitSummaryPage.cs
├─ TestData/
│  ├─ Accounts.cs              Seeded demo accounts and their login tab
│  └─ ClinicDates.cs           Dates derived from the frozen clock
├─ Tests/                      The test cases, one folder per feature
│  ├─ F01_PatientManagement/PatientManagementTests.cs  F-01  TC-PAT-01 … 08
│  ├─ F02_AppointmentBooking/AppointmentBookingTests.cs    F-02  TC-BOOK-01 … 07
│  ├─ F03_AppointmentWorkflow/AppointmentWorkflowTests.cs  F-03  TC-WF-01 … 07
│  ├─ F04_DoctorSchedules/DoctorScheduleTests.cs           F-04  TC-SCH-01 … 06
│  └─ F05_Consultations/ConsultationTests.cs               F-05  TC-CON-01 … 06
├─ Utils/
│  ├─ DbHelper.cs              Arrange/check data in the test database
│  └─ PageExtensions.cs        Wait for the next page after a form post
├─ appsettings.test.json       Test settings (clock, timeouts, artifacts)
└─ test.runsettings            Browser settings (browser, channel, headless), NUnit workers
```

## Running the tests

Requirements: .NET 10 SDK and Microsoft Edge (already on Windows). From the repository root:

```powershell
dotnet test ClinicManagementSystem/Tests/ClinicManagementSystem.Tests
```

Run one feature (F-01 … F-05, or its name such as AppointmentBooking) or one test:

```powershell
dotnet test ClinicManagementSystem/Tests/ClinicManagementSystem.Tests --filter "TestCategory=F-02"
```

```powershell
dotnet test ClinicManagementSystem/Tests/ClinicManagementSystem.Tests --filter "Name~TC_BOOK_05"
```

Watch the browser while the tests run:

```powershell
dotnet test ClinicManagementSystem/Tests/ClinicManagementSystem.Tests -- Playwright.LaunchOptions.Headless=false Playwright.LaunchOptions.SlowMo=300
```

Use Playwright's own Chromium instead of Edge (one-time browser download):

```powershell
pwsh ClinicManagementSystem/Tests/ClinicManagementSystem.Tests/bin/Debug/net10.0/playwright.ps1 install chromium
```

```powershell
dotnet test ClinicManagementSystem/Tests/ClinicManagementSystem.Tests -- Playwright.LaunchOptions.Channel=chromium
```

Open the trace of a failed test:

```powershell
pwsh ClinicManagementSystem/Tests/ClinicManagementSystem.Tests/bin/Debug/net10.0/playwright.ps1 show-trace <path-to>.trace.zip
```

## Test accounts

All seeded accounts use the password in `appsettings.test.json` (`DemoPassword`), only inside the
test database: `admin@clinic.local` (Admin tab), `reception@clinic.local`, `dr.santos@clinic.local`,
`dr.cruz@clinic.local` (Clinical tab), `patient@clinic.local`, `ana.reyes@clinic.local` (Patient tab).
