# Installation & Configuration Guide

## 1. Requirements

| Software | Version used | Notes |
|---|---|---|
| .NET SDK | **10.0** (10.0.300+) | `dotnet --list-sdks` |
| MySQL Server | **8.0** | MySQL Workbench optional |
| IDE | Visual Studio 2022 17.14+/2026, VS Code or Rider | optional |
| Browser | Any modern browser | Chrome, Edge, Firefox |

NuGet packages (restored automatically):

| Package | Version | Purpose |
|---|---|---|
| `MySql.EntityFrameworkCore` | 10.0.12 | Oracle's official EF Core provider for MySQL |
| `Microsoft.AspNetCore.Identity.EntityFrameworkCore` | 10.0.16 | Identity tables & stores |
| `Microsoft.EntityFrameworkCore.Design` | 10.0.16 | migrations tooling (local tool `dotnet-ef` 10.0.12) |
| Test project: `Microsoft.Playwright.NUnit` 1.65.2, `NUnit` 4.4.0, `Microsoft.AspNetCore.Mvc.Testing` 10.0.16, `Microsoft.EntityFrameworkCore.Sqlite` 10.0.16 | | |

> **Why Oracle's provider?** Pomelo's provider has no stable release for EF Core 10 yet; Oracle's
> `MySql.EntityFrameworkCore` 10.0.12 supports EF Core 10.

## 2. Create the database

Choose **one**:

**A. Let the app do it (simplest).** Use an account allowed to create databases (e.g. `root`) in the
connection string. The app runs `Database.Migrate()` on start and creates `paayo_clinic_db`.

**B. Dedicated least-privilege user (recommended).** Edit the password in
`Database/00_create_database_and_user.sql`, then:

```powershell
& "C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe" -u root -p -e "source Database/00_create_database_and_user.sql"
```

## 3. Configure the connection string (kept out of source control)

```powershell
cd ClinicManagementSystem
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "server=localhost;port=3306;database=paayo_clinic_db;user=clinic_app;password=<password>"
```

`appsettings.json` only contains a placeholder. User-secrets are stored in your Windows profile, not in
the project folder. In production use an environment variable instead:
`ConnectionStrings__DefaultConnection=...`.

### Optional: AI answers in the appointment assistant

The chat assistant works without any setup by answering from its built-in FAQ. To let Google Gemini answer,
create a free API key at <https://aistudio.google.com/api-keys> and store it the same way, then restart the app:

```powershell
dotnet user-secrets set "Assistant:GeminiApiKey" "<your key>"
```

Never put the key in `appsettings.json` or Git. The free Gemini service is for demonstration only: Google may use
the text sent to it, and its terms do not allow personal data or use in clinical practice.

## 4. Apply migrations

Migrations run automatically at start-up. To run them manually:

```powershell
dotnet tool restore                          # installs dotnet-ef 10 from dotnet-tools.json
cd ClinicManagementSystem
dotnet tool run dotnet-ef database update
```

Other useful commands:

```powershell
dotnet tool run dotnet-ef migrations add <Name>                 # after changing a model
dotnet tool run dotnet-ef migrations script -o ../Database/01_schema_from_migrations.sql
dotnet tool run dotnet-ef database drop                         # start again from scratch
```

Alternatively run `Database/01_schema_from_migrations.sql` in MySQL Workbench (it also fills
`__EFMigrationsHistory` so the app will not try to re-create tables).

## 5. Demo data

On first start `Data/DbInitializer.cs`:

1. creates the four roles,
2. creates the Administrator and Receptionist accounts,
3. if the database has no specializations, seeds fictional specializations, 6 doctors (4 with logins),
   weekly schedules, 12 patients (2 with logins), ~50 appointments spread over the past year and the next month,
   consultation records and activity entries.

Settings (`appsettings*.json`):

| Key | Meaning |
|---|---|
| `Seed:DemoPassword` | password for all demo accounts (set only in `appsettings.Development.json`). If empty, no accounts are created. |
| `Seed:DemoData` | `false` to create only roles/admin/receptionist |
| `Assistant:GeminiApiKey` | Gemini API key (user-secrets or environment variable only). If empty, the assistant uses its FAQ. |
| `Assistant:Model` | Gemini model used by the assistant |

`Database/02_sample_data.sql` contains equivalent INSERT statements if you prefer loading data by hand.

## 6. Run

```powershell
cd ClinicManagementSystem
dotnet run --launch-profile http      # http://localhost:5136
# or: dotnet run --launch-profile https  (https://localhost:7267)
```

In Visual Studio open `ClinicManagementSystem.sln` and press **F5**.

## 7. Run the tests

```powershell
dotnet test ClinicManagementSystem.sln
```

The tests are Playwright + NUnit UI tests: each one starts the app with an in-memory SQLite database and drives it in Microsoft Edge, so MySQL is not required. See `Docs/04_Test_Cases.md` and `ClinicManagementSystem/Tests/ClinicManagementSystem.Tests/README.md`.

## 8. Troubleshooting

| Problem | Fix |
|---|---|
| `Access denied for user` | wrong password in user-secrets; re-run step 3 |
| `Table '…' already exists` on update | the database already contains tables from another project – use a new database name |
| `Connection string 'DefaultConnection' not found` | user-secrets not set and environment is not Development |
| Demo login fails | check `Seed:DemoPassword` in `appsettings.Development.json`; accounts are created only the first time |
| Assistant answers are always labelled *Clinic FAQ* | no Gemini key is set, the key is wrong, or the free limit is used up; the app's log shows the reason |
| Port in use | change `applicationUrl` in `Properties/launchSettings.json` |
| Uploaded doctor photos | stored in `wwwroot/uploads/doctors` (JPG/PNG/WEBP, ≤ 2 MB, signature-checked) |
