CREATE TABLE IF NOT EXISTS `__EFMigrationsHistory` (
    `MigrationId` varchar(150) NOT NULL,
    `ProductVersion` varchar(32) NOT NULL,
    PRIMARY KEY (`MigrationId`)
);

START TRANSACTION;
CREATE TABLE `ActivityLogs` (
    `ActivityLogId` int NOT NULL AUTO_INCREMENT,
    `Action` varchar(60) NOT NULL,
    `Description` varchar(300) NOT NULL,
    `UserName` varchar(120) NOT NULL,
    `EntityType` varchar(40) NULL,
    `EntityId` int NULL,
    `Timestamp` datetime(6) NOT NULL,
    PRIMARY KEY (`ActivityLogId`)
);

CREATE TABLE `AspNetRoles` (
    `Id` varchar(255) NOT NULL,
    `Name` varchar(256) NULL,
    `NormalizedName` varchar(256) NULL,
    `ConcurrencyStamp` longtext NULL,
    PRIMARY KEY (`Id`)
);

CREATE TABLE `AspNetUsers` (
    `Id` varchar(255) NOT NULL,
    `FirstName` varchar(60) NOT NULL,
    `LastName` varchar(60) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `IsActive` tinyint(1) NOT NULL,
    `UserName` varchar(256) NULL,
    `NormalizedUserName` varchar(256) NULL,
    `Email` varchar(256) NULL,
    `NormalizedEmail` varchar(256) NULL,
    `EmailConfirmed` tinyint(1) NOT NULL,
    `PasswordHash` longtext NULL,
    `SecurityStamp` longtext NULL,
    `ConcurrencyStamp` longtext NULL,
    `PhoneNumber` longtext NULL,
    `PhoneNumberConfirmed` tinyint(1) NOT NULL,
    `TwoFactorEnabled` tinyint(1) NOT NULL,
    `LockoutEnd` datetime NULL,
    `LockoutEnabled` tinyint(1) NOT NULL,
    `AccessFailedCount` int NOT NULL,
    PRIMARY KEY (`Id`)
);

CREATE TABLE `ContactMessages` (
    `ContactMessageId` int NOT NULL AUTO_INCREMENT,
    `Name` varchar(100) NOT NULL,
    `Email` varchar(120) NOT NULL,
    `Subject` varchar(150) NOT NULL,
    `Message` varchar(2000) NOT NULL,
    `SubmittedAt` datetime(6) NOT NULL,
    `IsRead` tinyint(1) NOT NULL,
    PRIMARY KEY (`ContactMessageId`)
);

CREATE TABLE `Specializations` (
    `SpecializationId` int NOT NULL AUTO_INCREMENT,
    `Name` varchar(100) NOT NULL,
    `Description` varchar(500) NULL,
    `Status` int NOT NULL,
    PRIMARY KEY (`SpecializationId`)
);

CREATE TABLE `AspNetRoleClaims` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `RoleId` varchar(255) NOT NULL,
    `ClaimType` longtext NULL,
    `ClaimValue` longtext NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_AspNetRoleClaims_AspNetRoles_RoleId` FOREIGN KEY (`RoleId`) REFERENCES `AspNetRoles` (`Id`) ON DELETE CASCADE
);

CREATE TABLE `AspNetUserClaims` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `UserId` varchar(255) NOT NULL,
    `ClaimType` longtext NULL,
    `ClaimValue` longtext NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_AspNetUserClaims_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE
);

CREATE TABLE `AspNetUserLogins` (
    `LoginProvider` varchar(255) NOT NULL,
    `ProviderKey` varchar(255) NOT NULL,
    `ProviderDisplayName` longtext NULL,
    `UserId` varchar(255) NOT NULL,
    PRIMARY KEY (`LoginProvider`, `ProviderKey`),
    CONSTRAINT `FK_AspNetUserLogins_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE
);

CREATE TABLE `AspNetUserRoles` (
    `UserId` varchar(255) NOT NULL,
    `RoleId` varchar(255) NOT NULL,
    PRIMARY KEY (`UserId`, `RoleId`),
    CONSTRAINT `FK_AspNetUserRoles_AspNetRoles_RoleId` FOREIGN KEY (`RoleId`) REFERENCES `AspNetRoles` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_AspNetUserRoles_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE
);

CREATE TABLE `AspNetUserTokens` (
    `UserId` varchar(255) NOT NULL,
    `LoginProvider` varchar(255) NOT NULL,
    `Name` varchar(255) NOT NULL,
    `Value` longtext NULL,
    PRIMARY KEY (`UserId`, `LoginProvider`, `Name`),
    CONSTRAINT `FK_AspNetUserTokens_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE
);

CREATE TABLE `Patients` (
    `PatientId` int NOT NULL AUTO_INCREMENT,
    `UserId` varchar(255) NULL,
    `FirstName` varchar(60) NOT NULL,
    `LastName` varchar(60) NOT NULL,
    `DateOfBirth` date NOT NULL,
    `Gender` int NOT NULL,
    `ContactNumber` varchar(20) NOT NULL,
    `Email` varchar(120) NULL,
    `Address` varchar(250) NULL,
    `EmergencyContactName` varchar(120) NULL,
    `EmergencyContactNumber` varchar(20) NULL,
    `RegistrationDate` datetime(6) NOT NULL,
    `AccountStatus` int NOT NULL,
    PRIMARY KEY (`PatientId`),
    CONSTRAINT `FK_Patients_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE SET NULL
);

CREATE TABLE `Doctors` (
    `DoctorId` int NOT NULL AUTO_INCREMENT,
    `UserId` varchar(255) NULL,
    `FirstName` varchar(60) NOT NULL,
    `LastName` varchar(60) NOT NULL,
    `Email` varchar(120) NOT NULL,
    `ContactNumber` varchar(20) NOT NULL,
    `SpecializationId` int NOT NULL,
    `ProfessionalDescription` varchar(1000) NULL,
    `LicenseNumber` varchar(40) NOT NULL,
    `AvailabilityStatus` int NOT NULL,
    `ProfileImagePath` varchar(260) NULL,
    `IsArchived` tinyint(1) NOT NULL,
    PRIMARY KEY (`DoctorId`),
    CONSTRAINT `FK_Doctors_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_Doctors_Specializations_SpecializationId` FOREIGN KEY (`SpecializationId`) REFERENCES `Specializations` (`SpecializationId`) ON DELETE RESTRICT
);

CREATE TABLE `Appointments` (
    `AppointmentId` int NOT NULL AUTO_INCREMENT,
    `PatientId` int NOT NULL,
    `DoctorId` int NOT NULL,
    `AppointmentDate` date NOT NULL,
    `AppointmentTime` time(6) NOT NULL,
    `ReasonForVisit` varchar(500) NOT NULL,
    `Status` int NOT NULL,
    `CreatedDate` datetime(6) NOT NULL,
    `UpdatedDate` datetime(6) NULL,
    `Remarks` varchar(500) NULL,
    PRIMARY KEY (`AppointmentId`),
    CONSTRAINT `FK_Appointments_Doctors_DoctorId` FOREIGN KEY (`DoctorId`) REFERENCES `Doctors` (`DoctorId`) ON DELETE RESTRICT,
    CONSTRAINT `FK_Appointments_Patients_PatientId` FOREIGN KEY (`PatientId`) REFERENCES `Patients` (`PatientId`) ON DELETE RESTRICT
);

CREATE TABLE `DoctorSchedules` (
    `ScheduleId` int NOT NULL AUTO_INCREMENT,
    `DoctorId` int NOT NULL,
    `AvailableDay` int NOT NULL,
    `StartTime` time(6) NOT NULL,
    `EndTime` time(6) NOT NULL,
    `SlotDurationMinutes` int NOT NULL,
    `Status` int NOT NULL,
    PRIMARY KEY (`ScheduleId`),
    CONSTRAINT `FK_DoctorSchedules_Doctors_DoctorId` FOREIGN KEY (`DoctorId`) REFERENCES `Doctors` (`DoctorId`) ON DELETE CASCADE
);

CREATE TABLE `AppointmentHistories` (
    `AppointmentHistoryId` int NOT NULL AUTO_INCREMENT,
    `AppointmentId` int NOT NULL,
    `FromStatus` int NULL,
    `ToStatus` int NOT NULL,
    `Action` varchar(40) NOT NULL,
    `Notes` varchar(500) NULL,
    `ChangedBy` varchar(120) NOT NULL,
    `ChangedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`AppointmentHistoryId`),
    CONSTRAINT `FK_AppointmentHistories_Appointments_AppointmentId` FOREIGN KEY (`AppointmentId`) REFERENCES `Appointments` (`AppointmentId`) ON DELETE CASCADE
);

CREATE TABLE `ConsultationRecords` (
    `ConsultationId` int NOT NULL AUTO_INCREMENT,
    `AppointmentId` int NOT NULL,
    `PatientId` int NOT NULL,
    `DoctorId` int NOT NULL,
    `ConsultationDate` date NOT NULL,
    `Diagnosis` varchar(1000) NOT NULL,
    `TreatmentNotes` varchar(4000) NULL,
    `PrescriptionNotes` varchar(2000) NULL,
    `FollowUpDate` date NULL,
    `Status` int NOT NULL,
    `PatientSummary` varchar(2000) NULL,
    `IsReleasedToPatient` tinyint(1) NOT NULL,
    `CreatedDate` datetime(6) NOT NULL,
    `UpdatedDate` datetime(6) NULL,
    PRIMARY KEY (`ConsultationId`),
    CONSTRAINT `FK_ConsultationRecords_Appointments_AppointmentId` FOREIGN KEY (`AppointmentId`) REFERENCES `Appointments` (`AppointmentId`) ON DELETE RESTRICT,
    CONSTRAINT `FK_ConsultationRecords_Doctors_DoctorId` FOREIGN KEY (`DoctorId`) REFERENCES `Doctors` (`DoctorId`) ON DELETE RESTRICT,
    CONSTRAINT `FK_ConsultationRecords_Patients_PatientId` FOREIGN KEY (`PatientId`) REFERENCES `Patients` (`PatientId`) ON DELETE RESTRICT
);

CREATE INDEX `IX_ActivityLogs_Timestamp` ON `ActivityLogs` (`Timestamp`);

CREATE INDEX `IX_AppointmentHistories_AppointmentId` ON `AppointmentHistories` (`AppointmentId`);

CREATE INDEX `IX_Appointments_DoctorId_AppointmentDate_AppointmentTime` ON `Appointments` (`DoctorId`, `AppointmentDate`, `AppointmentTime`);

CREATE INDEX `IX_Appointments_PatientId_AppointmentDate` ON `Appointments` (`PatientId`, `AppointmentDate`);

CREATE INDEX `IX_Appointments_Status` ON `Appointments` (`Status`);

CREATE INDEX `IX_AspNetRoleClaims_RoleId` ON `AspNetRoleClaims` (`RoleId`);

CREATE UNIQUE INDEX `RoleNameIndex` ON `AspNetRoles` (`NormalizedName`);

CREATE INDEX `IX_AspNetUserClaims_UserId` ON `AspNetUserClaims` (`UserId`);

CREATE INDEX `IX_AspNetUserLogins_UserId` ON `AspNetUserLogins` (`UserId`);

CREATE INDEX `IX_AspNetUserRoles_RoleId` ON `AspNetUserRoles` (`RoleId`);

CREATE INDEX `EmailIndex` ON `AspNetUsers` (`NormalizedEmail`);

CREATE UNIQUE INDEX `UserNameIndex` ON `AspNetUsers` (`NormalizedUserName`);

CREATE UNIQUE INDEX `IX_ConsultationRecords_AppointmentId` ON `ConsultationRecords` (`AppointmentId`);

CREATE INDEX `IX_ConsultationRecords_DoctorId` ON `ConsultationRecords` (`DoctorId`);

CREATE INDEX `IX_ConsultationRecords_PatientId` ON `ConsultationRecords` (`PatientId`);

CREATE INDEX `IX_Doctors_Email` ON `Doctors` (`Email`);

CREATE UNIQUE INDEX `IX_Doctors_LicenseNumber` ON `Doctors` (`LicenseNumber`);

CREATE INDEX `IX_Doctors_SpecializationId` ON `Doctors` (`SpecializationId`);

CREATE UNIQUE INDEX `IX_Doctors_UserId` ON `Doctors` (`UserId`);

CREATE INDEX `IX_DoctorSchedules_DoctorId_AvailableDay` ON `DoctorSchedules` (`DoctorId`, `AvailableDay`);

CREATE INDEX `IX_Patients_LastName_FirstName` ON `Patients` (`LastName`, `FirstName`);

CREATE UNIQUE INDEX `IX_Patients_UserId` ON `Patients` (`UserId`);

CREATE UNIQUE INDEX `IX_Specializations_Name` ON `Specializations` (`Name`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261130071302_InitialCreate', '10.0.12');

COMMIT;

START TRANSACTION;
ALTER TABLE `Appointments` ADD `AwaitingPatientConfirmation` tinyint(1) NOT NULL DEFAULT FALSE;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261205123403_AppointmentAwaitingPatientConfirmation', '10.0.12');

COMMIT;

START TRANSACTION;
ALTER TABLE `Doctors` DROP INDEX `IX_Doctors_Email`;

CREATE UNIQUE INDEX `IX_Doctors_Email` ON `Doctors` (`Email`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261211120000_DoctorEmailUnique', '10.0.12');

COMMIT;

