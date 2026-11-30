-- =====================================================================
-- CareWell Clinic Management System – database & application user
-- Run once as a MySQL administrator (e.g. root):
--   mysql -u root -p < 00_create_database_and_user.sql
-- Then put the same password in the app's connection string using
--   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "server=localhost;port=3306;database=carewell_clinic_db;user=clinic_app;password=<your password>"
-- =====================================================================

CREATE DATABASE IF NOT EXISTS carewell_clinic_db
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_0900_ai_ci;

-- Dedicated least-privilege account for the web application (never use root in the app).
-- CHANGE the password below before running.
CREATE USER IF NOT EXISTS 'clinic_app'@'localhost' IDENTIFIED BY 'Change_Me_123!';

-- The app applies EF Core migrations at startup, so it needs DDL rights on its own schema only.
GRANT SELECT, INSERT, UPDATE, DELETE, CREATE, ALTER, INDEX, DROP, REFERENCES
    ON carewell_clinic_db.* TO 'clinic_app'@'localhost';

FLUSH PRIVILEGES;
