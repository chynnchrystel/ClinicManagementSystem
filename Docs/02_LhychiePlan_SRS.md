> This is the Markdown version of [02_LhychiePlan_SRS.docx](02_LhychiePlan_SRS.docx). If the two differ, the Word file is the official one.

# Software Requirements Specification

**PAAYO: A Clinic Appointment &amp; Patient Management System**

Version 1.1

**Prepared by:**

- Banquil, Venice Lara
- Baquial, Charles Benedict
- Comendador, Chrystel Chynn
- Rosos, Julie Ann Pearl

University of Cebu – Banilad<br>
December 2026

## Table of Contents

- [1. Introduction](#1-introduction)
  - [1.1 Purpose](#11-purpose)
  - [1.2 Document Conventions](#12-document-conventions)
  - [1.3 Intended Audience and Reading Suggestions](#13-intended-audience-and-reading-suggestions)
  - [1.4 Product Scope](#14-product-scope)
  - [1.5 References](#15-references)
- [2. Overall Description](#2-overall-description)
  - [2.1 Product Perspective](#21-product-perspective)
  - [2.2 Product Functions](#22-product-functions)
  - [2.3 User Classes and Characteristics](#23-user-classes-and-characteristics)
  - [2.4 Operating Environment](#24-operating-environment)
  - [2.5 Design and Implementation Constraints](#25-design-and-implementation-constraints)
  - [2.6 User Documentation](#26-user-documentation)
  - [2.7 Assumptions and Dependencies](#27-assumptions-and-dependencies)
- [3. External Interface Requirements](#3-external-interface-requirements)
  - [3.1 User Interfaces](#31-user-interfaces)
  - [3.2 Hardware Interfaces](#32-hardware-interfaces)
  - [3.3 Software Interfaces](#33-software-interfaces)
  - [3.4 Communications Interfaces](#34-communications-interfaces)
- [4. System Features](#4-system-features)
  - [4.1 User Authentication and Account Management](#41-user-authentication-and-account-management)
  - [4.2 Dashboards, Search and Notifications](#42-dashboards-search-and-notifications)
  - [4.3 Patient Management](#43-patient-management)
  - [4.4 Doctor and Specialization Management](#44-doctor-and-specialization-management)
  - [4.5 Doctor Schedule Management](#45-doctor-schedule-management)
  - [4.6 Appointment Management](#46-appointment-management)
  - [4.7 Consultation Records](#47-consultation-records)
  - [4.8 About, Help and Contact Pages](#48-about-help-and-contact-pages)
- [5. Other Nonfunctional Requirements](#5-other-nonfunctional-requirements)
  - [5.1 Performance Requirements](#51-performance-requirements)
  - [5.2 Safety Requirements](#52-safety-requirements)
  - [5.3 Security Requirements](#53-security-requirements)
  - [5.4 Software Quality Attributes](#54-software-quality-attributes)
  - [5.5 Business Rules](#55-business-rules)
- [6. Other Requirements](#6-other-requirements)
  - [6.1 Database Requirements](#61-database-requirements)
  - [6.2 Legal and Privacy Requirements](#62-legal-and-privacy-requirements)
  - [6.3 System Limitations](#63-system-limitations)
  - [6.4 Future Enhancements](#64-future-enhancements)
- [Appendix A: Glossary](#appendix-a-glossary)
- [Appendix B: Analysis Models](#appendix-b-analysis-models)
  - [B.1 Use Case Diagram](#b1-use-case-diagram)
  - [B.2 Entity Relationship Diagram](#b2-entity-relationship-diagram)
  - [B.3 Appointment Status Model](#b3-appointment-status-model)
  - [B.4 System Architecture](#b4-system-architecture)
  - [B.5 Use Case Descriptions](#b5-use-case-descriptions)
  - [B.6 Class Diagram](#b6-class-diagram)
- [Appendix C: Requirements Traceability and Test Results](#appendix-c-requirements-traceability-and-test-results)

## Revision History

| Name | Date | Reason for Changes | Version |
|---|---|---|---|
| Banquil, Baquial, Comendador, Rosos | November 2026 | Initial release of the SRS (Sections 1 and 2), written from the PAAYO implementation (ASP.NET Core MVC source code, database scripts and test results). | 1.0 |
| Banquil, Baquial, Comendador, Rosos | December 2026 | Completed Sections 3–6 and Appendices A–C. Aligned every requirement with the final development branch: doctor-proposed new times answered by the patient, no-show handling, early consultations, the five-open-request limit, overdue rules, account deactivation effects and the 35 automated test cases of Test Plan TP-001. Added the Receptionists page and the appointment assistant. | 1.1 |

## 1. Introduction

### 1.1 Purpose

This Software Requirements Specification (SRS) describes the functional and nonfunctional requirements of **PAAYO: A Clinic Appointment &amp; Patient Management System**, Version 1.0. PAAYO is a web-based system that replaces a clinic's manual logbooks, spreadsheets and phone-call scheduling with one secure database and separate portals for administrators, receptionists, doctors and patients.

The document covers the complete system: user authentication and role-based access, patient and doctor records, medical specializations, weekly doctor schedules, the appointment life cycle (request, approval, rescheduling, cancellation and completion), confidential consultation records, dashboards, notifications and the public information pages. It is the agreed reference for implementation, testing and the academic evaluation of the project, and it describes the system as built in the final development branch.

### 1.2 Document Conventions

This document follows the structure of the IEEE Std 830-1998 recommended practice (now superseded by ISO/IEC/IEEE 29148) as adapted in the Wiegers SRS template. The following conventions are used:

- Body text is Times New Roman 12 pt with 1.5 line spacing; tables use 11 pt single spacing.
- The word **shall** marks a mandatory requirement; **should** marks a desirable one.
- Every requirement has a unique identifier made of a module prefix and a number (for example, **APP-03**). The prefixes are AUTH, DASH, PAT, DOC, SPEC, SCH, APP, CON, INFO, PERF, SAFE, SEC and BR.
- Each functional requirement carries a priority: **High** (essential to the clinic's core workflow), **Medium** (important but the system can operate without it) or **Low** (convenience).
- Appointment statuses are written with an initial capital: Pending, Approved, Rescheduled, Completed and Cancelled. *Overdue* is a derived label, not a stored status.
- **T** denotes the clinic's current date in the clinic time zone. Messages shown to users are quoted exactly as the system displays them.

*Table 1. Acronyms and Abbreviations*

| Term | Meaning |
|---|---|
| **SRS** | Software Requirements Specification |
| **MVC** | Model–View–Controller architectural pattern |
| **ASP.NET Core** | Microsoft's cross-platform web framework used to build PAAYO |
| **.NET** | Microsoft software platform and runtime (version 10 is used) |
| **C#** | Programming language used for the server-side code |
| **EF Core** | Entity Framework Core, the object–relational mapper (ORM) used to access the database |
| **ORM** | Object–Relational Mapper |
| **SQL** | Structured Query Language |
| **MySQL** | Open-source relational database management system used by PAAYO |
| **HTML / CSS** | Hypertext Markup Language / Cascading Style Sheets |
| **AJAX** | Asynchronous JavaScript and XML; page updates without a full reload (implemented with the Fetch API) |
| **JSON** | JavaScript Object Notation |
| **HTTP / HTTPS** | Hypertext Transfer Protocol / HTTP Secure |
| **HSTS** | HTTP Strict Transport Security |
| **CDN** | Content Delivery Network |
| **CSRF** | Cross-Site Request Forgery |
| **XSS** | Cross-Site Scripting |
| **UI** | User Interface |
| **OS** | Operating System |
| **GB / MB** | Gigabyte / Megabyte |
| **TC / FR** | Test Case / Functional Requirement (Test Plan TP-001 numbering) |

### 1.3 Intended Audience and Reading Suggestions

This SRS is intended for the following readers:

*Table 2. Intended Audience*

| Reader | Use of this document | Suggested sections |
|---|---|---|
| **Instructors and evaluators** | Verify that the delivered system meets its stated requirements | 1, 2, 4 and Appendix C |
| **Developers** | Implement, maintain and extend the system | 2.5, 3, 4, 5 and Appendix B |
| **Testers** | Derive and execute test cases from the requirements | 4, 5.5 and Appendix C |
| **Clinic stakeholders (administrator, receptionists, doctors)** | Understand what the system does, its rules and its limitations | 1.4, 2, 3.1 and 5.5 |
| **Patients / end users** | Learn what they can do in the patient portal | 2.3, 2.6 and 3.1 |

Section 2 gives the overall description: product perspective and functions, user classes, operating environment, constraints, user documentation, and assumptions and dependencies. Section 3 describes the external interfaces (user, hardware, software and communications). Section 4 specifies the system features, each with its description and priority, stimulus/response sequences and detailed functional requirements. Section 5 lists the nonfunctional requirements and business rules, and Section 6 covers other requirements. Appendix A is the glossary, Appendix B contains the analysis models (use case diagram, entity relationship diagram, appointment status model, architecture, use case descriptions and class diagram) and Appendix C traces the requirements to the test cases. Readers new to the system should read Sections 1 and 2 first, then go to the sections listed for their role in Table 2.

### 1.4 Product Scope

Many small and medium clinics still record patients and appointments in logbooks and spreadsheets and schedule visits through phone calls. This causes double bookings, lost or illegible records, long queues and no overview of clinic activity. PAAYO solves these problems with a centralized, web-based system that any authorized user can reach from a browser.

The system has four end users: **Administrator**, **Receptionist**, **Doctor** and **Patient**. Patients can register online, browse doctors, request appointments from the free time slots generated from each doctor's weekly schedule, follow the status of their requests, answer a new time proposed by their doctor and read the consultation summaries their doctor releases to them. Receptionists register patients and manage the appointment queue. Doctors manage their own schedules and appointments and write consultation records. The administrator manages doctors, specializations, schedules and user accounts and monitors clinic statistics.

The main goals of PAAYO are to:

- eliminate double bookings by checking every booking against the doctor's schedule and existing appointments on the server;
- keep patient, appointment and consultation data in one secure, searchable database;
- protect confidential medical notes so that each role sees only what it is entitled to see;
- give staff, doctors and patients a live view of appointments through dashboards, a calendar and notifications; and
- keep a complete history of every appointment status change for accountability.

**In scope:** authentication and role-based authorization; management of patients, doctors (with profile photos), specializations and weekly doctor schedules; the full appointment life cycle with status history and a calendar view; consultation records with controlled release of summaries to patients; dashboards with statistics and charts; global search; notifications;an appointment assistant (AI chat); and the About, Help and Contact pages.

**Out of scope:** billing and online payments, pharmacy and laboratory modules, e-mail and SMS delivery, video consultations, insurance processing, multi-branch clinics and integration with medical devices.

### 1.5 References

[1] IEEE Std 830-1998, *IEEE Recommended Practice for Software Requirements Specifications*. IEEE Computer Society, 1998.

[2] ISO/IEC/IEEE 29148:2018, *Systems and software engineering — Life cycle processes — Requirements engineering*. ISO/IEC/IEEE, 2018.

[3] K. E. Wiegers, *Software Requirements Specification Template*, 1999. (Basis of the section structure used in this document.)

[4] Microsoft, *ASP.NET Core documentation*. https://learn.microsoft.com/aspnet/core

[5] Microsoft, *Entity Framework Core documentation*. https://learn.microsoft.com/ef/core

[6] Oracle, *MySQL 8.0 Reference Manual*. https://dev.mysql.com/doc/refman/8.0/en/

[7] Microsoft, *Playwright for .NET documentation*. https://playwright.dev/dotnet

[8] Republic Act No. 10173, *Data Privacy Act of 2012* (Philippines).

[9] PAAYO project documents: Installation Guide (Docs/01\_Installation\_Guide.md), ERD and Database Design (Docs/03\_ERD\_and\_Database.md), Test Plan and Test Cases TP-001 (December 2026), with the raw test console output in Docs/test-run-output.txt.

## 2. Overall Description

### 2.1 Product Perspective

PAAYO is a new, stand-alone web application; it is not part of a larger product family and does not depend on any external clinic system. It follows a three-tier, Model–View–Controller design: web browsers communicate with an ASP.NET Core MVC server over HTTP(S), and the server stores all data in a MySQL database through Entity Framework Core (see Figure B-4 in Appendix B). The system stores the following information:

- User accounts
    - E-mail address and hashed password
    - Role (Administrator, Receptionist, Doctor or Patient)
    - Active flag and lockout state
- Patient records
    - Complete name, date of birth and gender
    - Contact number, e-mail address and home address
    - Emergency contact name and number
    - Registration date and account status (Active or Inactive)
- Doctor records
    - Complete name, e-mail address and contact number
    - Specialization, professional description and unique license number
    - Availability status (Available, On Leave or Unavailable), profile photo and archived flag
- Specializations (name, description and status)
- Doctor schedules
    - Day of the week, start time and end time
    - Slot length in minutes and status
- Appointments
    - Patient, doctor, date and time
    - Reason for visit, status, remarks and an "awaiting patient confirmation" flag
    - Appointment history (who changed the status, when, from which status to which, the action and notes)
- Consultation records
    - Consultation date, diagnosis, treatment notes and prescription notes
    - Follow-up date and record status (Draft or Finalized)
    - Patient summary and release-to-patient flag
- Activity logs and contact messages

### 2.2 Product Functions

The product's general functions are grouped by module in Table 3.

*Table 3. Product Functions*

| Module | Functions |
|---|---|
| **User Authentication &amp; Accounts** | Sign in by role tab • Patient self-registration • Log out • Forgot / reset / change password • Account lockout • User account administration |
| **Dashboards, Search &amp; Notifications** | Role-specific dashboards with live statistics and charts • Global search • Notification bell • Pending-request badge • Recent activity |
| **Patient Management** | Register, view and edit patients • Deactivate / reactivate • Live search, filters and pagination • Patient self-service profile |
| **Doctor &amp; Specialization Management** | Add, edit, archive, restore and delete doctors with profile photos • Optional doctor login account • Doctor directory with filters • Add, edit, deactivate and delete specializations |
| **Doctor Schedule Management** | Weekly schedule blocks with slot length • Overlap prevention • Weekly availability grid • Slot preview for a date • Warning about appointments left outside the schedule |
| **Appointment Management** | Patient requests and staff bookings • Live slot selection • Approve, decline, reschedule, cancel, complete and mark no-show • Doctor-proposed new time answered by the patient • Overdue handling • Status history • Month calendar |
| **Consultation Records** | Create and edit consultation notes • Draft / Finalized status • Start consultation early • Release of patient summaries • Patient history for assigned doctors |
| **Information Pages** | Landing page • About page • Help ("How it works") page • Contact page with a stored, rate-limited contact form • Message inbox for staff • Appointment assistant (AI chat) • Friendly error pages |

### 2.3 User Classes and Characteristics

There are four user classes in this system: Patient, Doctor, Receptionist and Administrator. Each user account has exactly one role.

#### Patient

Patients are the most numerous users and have the lowest access level. A patient can register an account, update his or her own contact number, address and emergency contact, browse doctors and specializations, request appointments, view his or her own appointment history and status, cancel eligible appointments, accept or decline a new time proposed by a doctor, and read the consultation summaries the doctor has released. Patients can never see other patients' data or a doctor's clinical notes. A patient only needs basic skill in using a web browser on a computer or smartphone.

#### Doctor

A doctor is a physician whose user account is linked to a doctor profile. Doctors have a personal dashboard, see only their own appointments and the patients who have appointments with them, manage their own weekly schedule, complete appointments, start a consultation early when a confirmed patient arrives before the booked date, and create and edit their own consultation records. For an overdue visit a doctor can propose a new time to the patient, cancel the visit with a reason or mark it as a no-show. Doctors should be comfortable with ordinary office software and web forms.

#### Receptionist

The receptionist (front-desk staff) has a higher level of access than patients and doctors for administrative work but has no access to clinical notes. The receptionist registers, updates and deactivates patients; books appointments for patients; approves, declines, reschedules and cancels appointments; marks overdue visits as no-shows; views doctor schedules; and reads contact-form messages. Receptionists should have good comprehension of English and basic information technology skills.

#### Administrator

The administrator (clinic manager or system owner) has the highest level of access. The administrator can do everything a receptionist can and also manages doctors, specializations, all doctor schedules and user accounts (create, edit, deactivate, reset password and unlock), can complete appointments, and views clinic-wide statistics. The administrator has read-only access to consultation records. The administrator should have basic knowledge of databases and web application servers.

*Table 4. Summary of Access Levels*

| Capability | Admin | Receptionist | Doctor | Patient |
|---|---|---|---|---|
| **Manage patients** | Yes | Yes | View assigned only | Own profile (contact details) |
| **Manage doctors and specializations** | Yes | View | View | View active |
| **Manage doctor schedules** | All doctors | View | Own | — |
| **Book / request appointments** | Book | Book | — | Request |
| **Approve, decline, reschedule** | Yes | Yes | Propose new time (overdue visit) | Accept / decline proposal |
| **Cancel appointments** | Yes | Yes | Own overdue visit (with reason) or no-show | Own, before start |
| **Complete appointments** | Yes | — | Own | — |
| **Consultation records** | Read-only | No access | Own / assigned patients | Released summaries |
| **Manage user accounts** | Yes | — | — | — |
| **Read contact messages** | Yes | Yes | — | — |

### 2.4 Operating Environment

- **Server:** any operating system supported by .NET 10 (Windows 10/11 or Windows Server, Linux, or macOS) with the ASP.NET Core 10 runtime and MySQL Server 8.0.
- **Programming language and framework:** C# on ASP.NET Core MVC (.NET 10), with Razor views generating HTML5, styled with Bootstrap 5.3 and scripted with JavaScript.
- **Client:** any up-to-date web browser such as Google Chrome, Microsoft Edge, Mozilla Firefox or Safari, on a desktop, laptop, tablet or smartphone. JavaScript and cookies must be enabled.
- **Screen size:** the interface is responsive and usable from a width of 360 pixels.
- **Time zone:** the clinic clock runs in the time zone configured in appsettings.json (Clinic:TimeZone, default Asia/Manila), independent of the server's own time zone.

### 2.5 Design and Implementation Constraints

- I. **Implementation Constraint:** The application shall be built with ASP.NET Core MVC on .NET 10 using C#, following the Model–View–Controller pattern with a service layer and view models.
- II. **Database Constraint:** Data shall be stored in MySQL 8 and accessed only through Entity Framework Core 10 (Oracle MySql.EntityFrameworkCore provider); the schema is managed with EF Core migrations.
- III. **Security Constraint:** Authentication and password storage shall use ASP.NET Core Identity; every state-changing request shall carry an anti-forgery token.
- IV. **User Interface Constraint:** The interface shall use Bootstrap 5, Bootstrap Icons and Chart.js and shall be in the English language.
- V. **Testing Constraint:** Automated end-to-end tests shall use Playwright for .NET with NUnit, driving Microsoft Edge in headless mode, and shall run without a MySQL server (an in-memory SQLite database and a frozen clinic clock are used during tests).
- VI. **Operational Constraint:** No e-mail or SMS service is part of the project, so password-reset links are shown on screen only in the Development environment and are never shown otherwise; the server log then records only that a reset was requested.
- VII. **Scope Constraint:** The system supports a single clinic in a single time zone.
- VIII. **Upload Constraint:** Doctor profile photos are limited to JPG, PNG or WEBP files of at most 2 MB.
- IX. **Budget and Time Constraint:** PAAYO is an academic project developed within one semester using only free and open-source tools.

### 2.6 User Documentation

PAAYO is delivered with the following user documentation:

- **In-app Help page ("How it works")** — available to every signed-in user from the sidebar; explains the life of an appointment and the steps for each role.
- **Installation and Configuration Guide** — how to set up MySQL, store the connection string, run the application and sign in with the demo accounts.
- **ERD and Database Design document** — tables, relationships, constraints and enumerations.
- **Test Plan and Test Cases (TP-001)** — the 35 test cases and their execution results.

**How to request an appointment online (Patient)**

1. Open PAAYO in a web browser and choose the **Patients** tab on the sign-in page, then click **Register** if you do not have an account yet.
2. Fill in the registration form: First Name, Last Name, E-mail Address, Date of Birth, Gender, Contact Number, Password and Confirm Password, then submit. The password must be at least 8 characters with an uppercase letter, a lowercase letter, a digit and a symbol.
3. You are signed in and taken to your patient dashboard. Later, sign in on the **Patients** tab with your e-mail address and password.
4. Click **Book an Appointment** in the sidebar.
5. Select a **specialization**; the system loads the doctors available for it.
6. Select a **doctor** and a **date** (today up to six months ahead). The system shows the doctor's time slots for that date and disables slots that are already taken or already past.
7. Click a free **time slot** and type the **reason for your visit** (5 to 500 characters).
8. Click **Send request**. The system checks the slot again and saves your request with the status **Pending**. You can have at most five Pending requests at a time.
9. Wait for the clinic to approve the request. The status and any changes appear on your dashboard, in **My Appointments** and in the notification bell. If your doctor proposes a new time, open the appointment and **Accept** or **Decline** it.
10. After the visit, open **My Visit Summaries** to read your doctor's summary and follow-up date once the doctor releases it.

**How to approve or decline a request (Receptionist / Administrator)**

1. Open **Appointment Requests** (or **All Appointments** and the **Pending** tab).
2. Click **Approve** and confirm; the status changes to **Approved** without reloading the page. (In the dashboard request queue, the page reloads after the change so the queue and counts are up to date.)
3. To refuse, click **Decline**, enter a reason and confirm; the status changes to **Cancelled** and the history records the action as *Rejected* with the reason.
4. A request whose time has already passed is shown as **Overdue**; it can no longer be approved or declined and must be given a new time with **Reschedule**.

### 2.7 Assumptions and Dependencies

- The clinic provides a server (or computer) with the .NET 10 runtime and MySQL 8 installed, and a network connection between the server and the users' devices.
- Users have a supported web browser with JavaScript and cookies enabled. Bootstrap Icons and Chart.js are loaded from a public CDN (cdn.jsdelivr.net), so icons and dashboard charts need Internet access on the client.
- The server's clock is correct; all scheduling rules use the clinic time zone.
- Staff bookings are approved immediately, while bookings made by patients start as Pending.
- Rejecting a request sets the status to Cancelled (only five statuses exist); the history records the action as *Rejected* with the reason. A no-show is likewise stored as Cancelled with the action *No-show*.
- Rescheduling by staff sets the status to Rescheduled, meaning a confirmed booking at a new time.
- Patients and doctors that have history are never physically deleted; they are deactivated or archived to protect medical records.
- Doctor leave days and holidays are handled by setting the doctor's availability to On Leave or deactivating schedule blocks. Existing appointments are never moved automatically; staff are warned to reschedule them.
- The clinic name, address and telephone number in the configuration are placeholders, and all demo people and medical data are fictional.
- The system depends on the third-party packages listed in Section 3.3; a change in their major versions may require changes to this SRS.
- AI answers in the appointment assistant need Internet access on the server and a Gemini API key; without them the built-in FAQ answers.

## 3. External Interface Requirements

### 3.1 User Interfaces

PAAYO is used entirely through a web browser. All pages share one visual language (Paayo theme on Bootstrap 5.3, Bootstrap Icons) and follow these rules:

- **Public pages** (landing, About, Contact) use a public layout with a top navigation bar. **Sign-in, registration and password pages** use a split-screen layout with the Paayo brand image.
- The **sign-in page** has three role tabs — **Clinical staff** (doctors and receptionists), **Admin** and **Patients** — an e-mail field, a password field, "Keep me signed in on this workstation", "Forgot password?" and, on the Patients tab only, a **Register** button.
- **Signed-in pages** use a fixed left sidebar filtered by role and a top bar with the logo, a global search box, the notification bell and the account menu (My Profile for patients, Change Password, Log out). The sidebar collapses on small screens.
- Lists use tables or cards with search boxes, filters, tabs and pagination; searching and filtering refresh only the list (AJAX).
- Status is always shown as a coloured badge: Pending (amber), Approved (blue), Rescheduled (teal), Completed (green), Cancelled (red) and Overdue (orange).
- Successful and failed actions are reported with toast messages; destructive or status-changing actions ask for confirmation in a modal dialog; form errors appear under the field and in a validation summary.
- Every appointment page shows a "What happens next" panel that explains the next step for the current role.

*Table 5. Sidebar Navigation by Role*

| Role | Sidebar items |
|---|---|
| **Patient** | Home • Book an Appointment • My Appointments • My Visit Summaries • Find a Doctor • My Profile • How it works • Contact • About |
| **Doctor** | Home • My Appointments • Calendar • Consultation Notes • My Schedule • How it works • Contact • About |
| **Receptionist** | Home • Book Appointment • Front desk (Appointment Requests with pending badge, All Appointments, Calendar, Patients) • Clinic (Doctors, Doctor Schedules, Messages) • How it works • Contact • About |
| **Administrator** | Same as Receptionist, plus Specializations, Consultation Records, User Accounts, and Receptionists under Clinic |

*Table 6. Main Screens*

| Screen | Purpose and main elements |
|---|---|
| **Landing page** | Public introduction with hero images, features and links to sign in or register; signed-in users are redirected to their dashboard. |
| **Dashboards** | Staff: statistic cards, front-desk request queue with Approve/Decline, today/upcoming/recent appointments, activity feed and a 12-month chart. Doctor: today's visits, overdue visits, upcoming visits, counts and schedule. Patient: next appointment, recent appointments and counts. |
| **Book appointment** | Specialization → doctor → date picker (today to +6 months) → slot buttons (free, taken or past) → reason for visit. Staff also choose the patient. |
| **Appointments list** | Tabs Upcoming / Past / All and per-status tabs with counts; search; doctor and date-range filters; quick actions on each row. |
| **Appointment details** | Patient, doctor, date, time, reason, remarks, status badge, action buttons allowed for the role and the full status history. |
| **Calendar** | Month view of appointments coloured by status; clicking an entry opens its details. |
| **Patients** | List with live search and filters; registration/edit form; profile with recent appointments. |
| **Doctors** | Directory cards with photo, specialization and availability; profile page; add/edit form with photo upload. |
| **Doctor schedules** | Weekly grid (Monday–Sunday) of blocks with slot length and status, edit/deactivate buttons and a slot preview for a chosen date. |
| **Consultations** | Doctor form (diagnosis, notes, prescription, follow-up, status, patient summary, release); list of records; patient history; patient summary view. |
| **User accounts** | Administrator list of accounts with role, status, lock state and linked profile; Receptionists page with receptionist cards; create/edit forms; Unlock. |
| **Help, About, Contact, Messages** | How-it-works guide (appointment life cycle and steps for each role); project information; contact form; staff inbox with read/unread; appointment assistant chat button on every page after sign-in. |
| **Error pages** | Friendly pages for 400, 403 (Access denied), 404, 429 and 500 without technical details. |

![Figure 3-1. Landing Page](images/srs/figure-3-1.png)

*Figure 3-1. Landing Page*

![Figure 3-1-1. Landing Page (continuation)](images/srs/figure-3-1-1.png)

*Figure 3-1-1. Landing Page (continuation)*

![Figure 3-1-2. Landing Page (continuation)](images/srs/figure-3-1-2.png)

*Figure 3-1-2. Landing Page (continuation)*

![Figure 3-1-3. Landing Page (continuation)](images/srs/figure-3-1-3.png)

*Figure 3-1-3. Landing Page (continuation)*

![Figure 3-1-4. Landing Page (continuation)](images/srs/figure-3-1-4.png)

*Figure 3-1-4. Landing Page (continuation)*

![Figure 3-2. Sign-in page with role tabs](images/srs/figure-3-2.png)

*Figure 3-2. Sign-in page with role tabs*

![Figure 3-3. Patient registration](images/srs/figure-3-3.png)

*Figure 3-3. Patient registration*

![Figure 3-4. Administrator dashboard (Statistic cards)](images/srs/figure-3-4.png)

*Figure 3-4. Administrator dashboard (Statistic cards)*

![Figure 3-4-1. Administrator dashboard (Request queue)](images/srs/figure-3-4-1.png)

*Figure 3-4-1. Administrator dashboard (Request queue)*

![Figure 3-4-2. Administrator dashboard (12 month chart)](images/srs/figure-3-4-2.png)

*Figure 3-4-2. Administrator dashboard (12 month chart)*

![Figure 3-5. Doctor dashboard](images/srs/figure-3-5.png)

*Figure 3-5. Doctor dashboard*

![Figure 3-5-1. Doctor dashboard (Today’s and upcoming visits)](images/srs/figure-3-5-1.png)

*Figure 3-5-1. Doctor dashboard (Today’s and upcoming visits)*

![Figure 3-6. Patient dashboard](images/srs/figure-3-6.png)

*Figure 3-6. Patient dashboard*

![Figure 3-6-1. Patient dashboard (Next appointment and counts)](images/srs/figure-3-6-1.png)

*Figure 3-6-1. Patient dashboard (Next appointment and counts)*

![Figure 3-7. Booking with time slots](images/srs/figure-3-7.png)

*Figure 3-7. Booking with time slots*

![Figure 3-8. Front-desk request queue](images/srs/figure-3-8.png)

*Figure 3-8. Front-desk request queue*

![Figure 3-9. Appointment details and status history](images/srs/figure-3-9.png)

*Figure 3-9. Appointment details and status history*

![Figure 3-10. Appointment calendar](images/srs/figure-3-10.png)

*Figure 3-10. Appointment calendar*

![Figure 3-11. Patient list](images/srs/figure-3-11.png)

*Figure 3-11. Patient list*

![Figure 3-12. Doctor directory](images/srs/figure-3-12.png)

*Figure 3-12. Doctor directory*

![Figure 3-13. Weekly doctor schedule](images/srs/figure-3-13.png)

*Figure 3-13. Weekly doctor schedule*

![Figure 3-14. Consultation record form (start consultation)](images/srs/figure-3-14.png)

*Figure 3-14. Consultation record form (start consultation)*

![Figure 3-14-1. Consultation record form](images/srs/figure-3-14-1.png)

*Figure 3-14-1. Consultation record form*

![Figure 3-15. Patient visit summary](images/srs/figure-3-15.png)

*Figure 3-15. Patient visit summary*

![Figure 3-15-1. Patient visit summary (details)](images/srs/figure-3-15-1.png)

*Figure 3-15-1. Patient visit summary (details)*

![Figure 3-16. User account management](images/srs/figure-3-16.png)

*Figure 3-16. User account management*

![Figure 3-17. Receptionists page](images/srs/figure-3-17.png)

*Figure 3-17. Receptionists page*

### 3.2 Hardware Interfaces

PAAYO has no direct hardware interfaces; it does not connect to medical devices, printers, card readers or scanners. It runs on standard server and client hardware:

*Table 7. Hardware Requirements*

| Item | Minimum (development / demo) | Recommended (small clinic server) |
|---|---|---|
| **Processor** | Dual-core 2 GHz | Quad-core |
| **Memory** | 4 GB RAM | 8 GB RAM |
| **Storage** | 2 GB free disk space | 20 GB SSD (database and photo uploads) |
| **Network** | Local machine (localhost) | LAN or Internet connection with HTTPS |
| **Client device** | Any desktop, laptop, tablet or smartphone with a modern browser, at least 360 px wide | — |

### 3.3 Software Interfaces

*Table 8. Software Components*

| Component | Version | Purpose |
|---|---|---|
| **.NET SDK / ASP.NET Core runtime** | 10.0 | Application platform (target framework net10.0) |
| **MySQL Server** | 8.0 | Production database (default schema name paayo\_clinic\_db) |
| **MySql.EntityFrameworkCore** | 10.0.12 | EF Core provider for MySQL |
| **Microsoft.AspNetCore.Identity.EntityFrameworkCore** | 10.0.16 | Users, roles, password hashing, lockout, tokens |
| **Microsoft.EntityFrameworkCore.Design / dotnet-ef** | 10.0.16 / 10.0.12 | Migrations |
| **Bootstrap** | 5.3.3 | Layout and components (served locally) |
| **jQuery, jQuery Validation (Unobtrusive)** | 3.7.1 / 1.21.0 / 4.0.0 | Client-side form validation (served locally) |
| **Bootstrap Icons** | 1.11.3 | Icons (CDN) |
| **Chart.js** | 4.4.4 | Dashboard charts (CDN) |
| **Google Fonts (Inter, Nunito)** | — | Web fonts (CDN) |
| **Google.GenAI** | 2.5.0 | Google Gemini client for the appointment assistant (model gemini-3.5-flash-lite) |
| **Microsoft.Playwright.NUnit / NUnit** | 1.65.2 / 4.4.0 | Automated end-to-end tests |
| **Microsoft.AspNetCore.Mvc.Testing, EF Core SQLite** | 10.0.16 | Hosting the app with an in-memory database during tests |

The application talks to the database only through EF Core. Data shared between components consists of the domain entities listed in Section 2.1 and Appendix B.2. The system has no interface with external clinic, laboratory, billing or government systems. The only external service the server calls is the Google Gemini API, for the appointment assistant (INFO-07).

### 3.4 Communications Interfaces

- Browsers communicate with the server over **HTTP/HTTPS**. HTTP requests are redirected to HTTPS in every environment except Testing, and HSTS is enabled in every environment except Development.
- Pages are HTML generated on the server. Live features (list search and filters, slot lookup, doctor lookup, status changes, calendar events) use **AJAX** requests that return HTML fragments or **JSON**.
- Every POST — including AJAX — must include an anti-forgery token; AJAX requests send it in the **RequestVerificationToken** header.
- Authentication uses an HttpOnly, SameSite=Lax cookie that expires after 8 hours of inactivity (sliding expiration).
- The server connects to MySQL over TCP (default port 3306) using a connection string stored outside source control (user secrets or environment variables), and calls the Gemini API over HTTPS.
- No e-mail, SMS or push-notification channel exists; all notifications are shown inside the application.

## 4. System Features

This section groups the functional requirements by feature. Features F-01 to F-05 of Test Plan TP-001 correspond to Sections 4.3 (Patient Management), 4.6 (Appointment Booking and Status Workflow), 4.5 (Doctor Schedule Management) and 4.7 (Consultation Records); Appendix C traces them to the test cases.

### 4.1 User Authentication and Account Management

#### Description and Priority

Controls who can use the system and what each person can do. Users sign in with an e-mail address and password on the tab of their role; patients can create their own account; the administrator manages all accounts.

**Priority:** High

#### Stimulus/Response Sequences

| Stimulus (user action) | System response |
|---|---|
| User selects a role tab, enters e-mail and password and clicks Sign in | Verifies the password and that the account has the selected role, then opens the role's dashboard (or the local return URL). |
| User enters a wrong password five times | Locks the account for 10 minutes and does not say that the account is locked. From the 4th failed attempt the message adds "After 5 failed attempts, sign-in is locked for 10 minutes." |
| Visitor submits the registration form | Creates the login and the patient record together, signs the patient in and shows "Welcome, &lt;first name&gt;! Your patient account is ready." |
| User requests a password reset | Shows the same confirmation page whether or not the e-mail exists; generates a reset link for active accounts. |
| Administrator deactivates an account | Blocks sign-in immediately and ends the user's existing sessions. |

#### Functional Requirements

| ID | Requirement | Priority |
|---|---|---|
| **AUTH-01** | The system shall authenticate users by e-mail and password and shall enforce the selected role tab on the server: Clinical staff = Doctor or Receptionist, Admin = Administrator, Patients = Patient. A mismatch shall give "Invalid email, password, or selected role." | High |
| **AUTH-02** | The system shall give the same message for an unknown e-mail and a wrong password, and shall tell a user that the account is deactivated only when the correct password was entered. | High |
| **AUTH-03** | The system shall lock an account for 10 minutes after 5 consecutive failed sign-ins. From the 4th failed attempt for the same typed e-mail the message shall add "After 5 failed attempts, sign-in is locked for 10 minutes.", whether or not an account exists; a locked account shall get this same message, so the sign-in page does not reveal that the account exists. | High |
| **AUTH-04** | The system shall let a visitor register as a patient with First Name and Last Name (required, ≤ 60 characters, letters, spaces, periods, apostrophes and hyphens), E-mail (required, valid, ≤ 120, unique), Date of Birth (required, not in the future), Gender, Contact Number (required, valid phone, ≤ 20), Password and Confirm Password. | High |
| **AUTH-05** | Passwords shall have at least 8 characters including an uppercase letter, a lowercase letter, a digit and a non-alphanumeric character. | High |
| **AUTH-06** | Registration shall create the login account and the patient record in one transaction. If an unlinked, active patient record with the same e-mail, last name and date of birth exists (walk-in registered by staff), the account shall be linked to it; if a patient record with that e-mail exists but does not match or is inactive, registration shall be refused with "The clinic already has a patient record with this email address. Please contact the clinic so they can link your account." | High |
| **AUTH-07** | The system shall let any signed-in user log out (POST) and change the password by entering the current password. | High |
| **AUTH-08** | The system shall provide Forgot Password / Reset Password with a one-time token. Without an e-mail service, the link shall be displayed on screen only in the Development environment and never shown otherwise; the server log then records only that a reset was requested, not the link itself. | Medium |
| **AUTH-09** | After sign-in the system shall redirect only to local return URLs (no open redirects). | High |
| **AUTH-10** | The administrator shall list user accounts with search and role filter, showing role, status, lockout, creation date and linked doctor/patient profile; a Receptionists page shall list receptionists only. | Medium |
| **AUTH-11** | The administrator shall create accounts for any role (and through a "Register Receptionist" shortcut whose role is always Receptionist) and edit name, role, active state and an optional new password. All edits shall be saved together or not at all. | High |
| **AUTH-12** | An administrator shall not deactivate his or her own account or remove his or her own Administrator role. | High |
| **AUTH-13** | Deactivating an account shall lock it and invalidate existing sign-in cookies; reactivating shall remove the lock. A login switched off because its patient record is inactive or its doctor is archived shall be reactivated only from the Patients or Doctors page. The administrator shall be able to unlock an active account locked by failed sign-ins. | High |
| **AUTH-14** | Giving an account the Patient role shall link it to an unlinked patient record with the same e-mail or create a basic patient record (with a warning to complete it); giving the Doctor role shall link it to an unlinked doctor profile with the same e-mail or warn that none exists. | Medium |
| **AUTH-15** | A Doctor or Patient login that is not linked to a profile shall see a "no profile" page instead of an error. | Low |

### 4.2 Dashboards, Search and Notifications

#### Description and Priority

Gives each role a home page with the information it needs most, a global search and in-app notifications.

**Priority:** Medium

#### Stimulus/Response Sequences

| Stimulus (user action) | System response |
|---|---|
| User signs in or clicks Home | Shows the dashboard of the user's role. |
| Receptionist clicks Approve or Decline in the dashboard queue | Saves the new status, shows a confirmation message, then reloads the dashboard so the queue and counts are up to date. |
| User types at least 2 characters in the top search box | Shows doctors, patients and appointments the role is allowed to see. |
| User opens the notification bell | Lists the items relevant to the role, each linking to its record. |

#### Functional Requirements

| ID | Requirement | Priority |
|---|---|---|
| **DASH-01** | The staff dashboard shall show active patients, non-archived doctors, total appointments, counts per status, today's non-cancelled appointments, new patients this month, the front-desk queue (Pending requests that are not waiting for a patient's answer, overdue ones first), recent and upcoming appointments, the 8 latest activities and a 12-month chart of total versus completed appointments. | Medium |
| **DASH-02** | The doctor dashboard shall show the doctor's appointments for today, overdue confirmed visits, the next 8 upcoming visits, pending count, visits completed this month, number of patients, draft consultations and active schedule. | Medium |
| **DASH-03** | The patient dashboard shall show the next active appointment, the 5 most recent appointments and the number of released summaries. | Medium |
| **DASH-04** | Global search shall require at least 2 characters and return up to 10 results per type: doctors for everyone; patients and appointments for staff; the doctor's own appointments and their patients for doctors; and the patient's own appointments for patients. | Low |
| **DASH-05** | The notification bell shall show: for staff, up to 5 upcoming Pending requests and the number of unread contact messages; for doctors, confirmed visits in the next 2 days; for patients, changes to their appointments in the last 14 days (including a prompt to answer a proposed new time). | Low |
| **DASH-06** | The staff sidebar shall show a badge with the number of Pending requests that need the front desk. | Low |
| **DASH-07** | The system shall record key actions (sign-in, registrations, bookings, status changes, schedule and profile changes) in an activity log with time and user, without medical details. | Medium |

### 4.3 Patient Management

#### Description and Priority

Keeps one record per patient with personal and contact details. Front-desk staff register and maintain patients; doctors may view patients they are treating; patients maintain their own contact details. Corresponds to Test Plan feature F-01.

**Priority:** High

#### Stimulus/Response Sequences

| Stimulus (user action) | System response |
|---|---|
| Receptionist submits a valid registration form | Saves the patient as Active and opens the profile with "Patient &lt;name&gt; registered successfully." |
| Receptionist submits a form with an invalid field | Shows the error under the field and saves nothing. |
| Receptionist types in the patient search box | Refreshes the list as the user types. |
| Receptionist deactivates a patient | Marks the record Inactive, blocks the patient's login and cancels the patient's open appointments, including overdue ones, except visits that already have a consultation record. |
| Patient edits My Profile | Saves the contact details and shows "Your profile has been updated." |

#### Functional Requirements

| ID | Requirement | Priority |
|---|---|---|
| **PAT-01** | Receptionists and administrators shall register a patient with First Name, Last Name, Date of Birth, Gender and Contact Number (required) and optional E-mail, Address and Emergency Contact Name/Number. New patients shall be Active and stamped with the registration date. | High |
| **PAT-02** | A patient record with an empty required field shall be rejected with the field's required message (e.g. "The Last Name field is required."). | High |
| **PAT-03** | Date of birth shall be from T − 120 years to T inclusive: a future date gives "Date of birth cannot be in the future."; an earlier date gives "Please enter a valid date of birth." | High |
| **PAT-04** | First and last name shall be at most 60 characters; contact numbers 20; e-mail 120; address 250; emergency contact name 120. The form shall not accept input beyond these limits, and the server shall reject a longer value with the maximum-length message (e.g. "The field First Name must be a string with a maximum length of 60."). | High |
| **PAT-05** | A patient e-mail shall be unique among patients ("Another patient already uses this email address."). | High |
| **PAT-06** | Inactive patients shall not appear in the staff booking list, and any booking for them shall be rejected with "This patient record is inactive." | High |
| **PAT-07** | Staff shall search patients by first, last or full name, contact number, e-mail or Patient ID, filter by status and gender, and page through 10 records at a time; when nothing matches the list shall show "No patients match your search." | Medium |
| **PAT-08** | A patient shall update only his or her contact number, address and emergency contact; name, date of birth and gender are shown read-only. The record is always taken from the signed-in account. | High |
| **PAT-09** | Staff shall edit patient records. A patient profile shall show personal details, the 20 most recent appointments and the number of consultations. | High |
| **PAT-10** | Patients shall never be deleted. Deactivation shall block the linked login (ending existing sessions) and cancel all of the patient's open (Pending/Approved/Rescheduled) appointments, including overdue ones, except visits that already have a consultation record, which stay open so they can be completed, reporting how many were cancelled; reactivation shall unblock the login but not restore cancelled appointments. | High |
| **PAT-11** | A doctor shall open a patient's profile only if the doctor has at least one non-cancelled appointment with that patient, and shall see only his or her own appointments with the patient. | High |

### 4.4 Doctor and Specialization Management

#### Description and Priority

Maintains the doctor directory and the list of medical specializations that patients use to find a doctor.

**Priority:** High

#### Stimulus/Response Sequences

| Stimulus (user action) | System response |
|---|---|
| Any signed-in user opens Doctors / Find a Doctor | Shows doctor cards with photo, specialization and availability, with search and filters. |
| Administrator saves a new doctor | Validates the data and photo, optionally creates the doctor's login, and opens the profile. |
| Administrator deletes a doctor with appointment history | Archives the doctor instead and deactivates the doctor's login. |
| Administrator deletes a specialization still used by doctors | Deactivates it instead of deleting it. |

#### Functional Requirements

| ID | Requirement | Priority |
|---|---|---|
| **DOC-01** | Every signed-in user shall browse the doctor directory (9 cards per page) with search by name, license number or specialization and filters by specialization and availability; only the administrator can show archived doctors. | High |
| **DOC-02** | A doctor profile shall show contact details, description, active weekly schedule and counts of upcoming and completed appointments, with a Book button for patients and staff when the doctor is Available, not archived and the specialization is active. | Medium |
| **DOC-03** | The administrator shall add and edit doctors with First and Last Name (≤ 60), E-mail (valid, ≤ 120, unique among doctors), Contact Number, Specialization, Professional Description (≤ 1000), License Number (≤ 40, letters, digits and dashes, unique, stored in uppercase) and Availability (Available, On Leave, Unavailable). | High |
| **DOC-04** | When adding a doctor the administrator may create a login account with an initial password; the profile and account are saved together. When the profile e-mail changes, the login e-mail shall follow and existing sessions shall end. | Medium |
| **DOC-05** | Profile photos shall be JPG, JPEG, PNG or WEBP, not empty and at most 2 MB; the file content shall match the extension; files shall be stored under a random name; replaced photos shall be deleted only after the save succeeds. | Medium |
| **DOC-06** | Deleting a doctor without appointments or consultations shall delete the profile, schedules, login and photo. A doctor with history shall be archived instead (availability Unavailable, schedules Inactive, login deactivated), but only when no upcoming active appointments remain. Archived doctors can be restored. | High |
| **DOC-07** | After a doctor is edited, the system shall warn how many upcoming appointments no longer fit (doctor not Available or time outside the schedule). | Medium |
| **SPEC-01** | Specializations shall have a unique Name (≤ 100), a Description (≤ 500) and a status. Non-administrators see only active specializations. | High |
| **SPEC-02** | The administrator shall create, edit and delete specializations. Deleting one that still has doctors shall deactivate it instead. | Medium |
| **SPEC-03** | Doctors of an inactive specialization shall not be offered for booking, and bookings for them shall be rejected. | High |

### 4.5 Doctor Schedule Management

#### Description and Priority

Defines each doctor's weekly working blocks. Bookable time slots are generated from the active blocks. Corresponds to Test Plan feature F-04.

**Priority:** High

#### Stimulus/Response Sequences

| Stimulus (user action) | System response |
|---|---|
| Administrator or doctor saves a schedule block | Validates time order, length and overlaps, saves it and shows "Schedule added." / "Schedule updated." |
| User deactivates or activates a block | Changes its status (activation is checked for overlaps) and warns about upcoming appointments now outside the schedule. |
| User picks a date in the slot preview | Lists the slots the doctor offers on that date. |

#### Functional Requirements

| ID | Requirement | Priority |
|---|---|---|
| **SCH-01** | A schedule block shall have a doctor, a day of the week, a start time, an end time, a slot length and a status (Active/Inactive). Slots shall be generated from the start time in steps of the slot length and offered only if they end within the block. | High |
| **SCH-02** | The end time shall be later than the start time ("End time must be later than start time.") and the block shall fit at least one slot ("The schedule must be long enough for at least one appointment slot."). | High |
| **SCH-03** | Active blocks of the same doctor and day shall not overlap ("This overlaps an existing &lt;day&gt; schedule (&lt;start&gt; – &lt;end&gt;)."). Reactivating a block shall be checked the same way. | High |
| **SCH-04** | The slot length shall be 15 to 60 minutes ("Slot length must be between 15 and 60 minutes."); the form offers 15, 20, 30, 45 and 60. | High |
| **SCH-05** | Inactive blocks shall generate no booking slots. When a day has no active block left, the slot preview shall show "The doctor has no schedule on &lt;day&gt;s. Please pick another date." and patients shall be offered no slots on that day. | High |
| **SCH-06** | The administrator shall manage every doctor's schedule; a doctor shall manage only his or her own (any attempt on another doctor's block returns Access denied); the receptionist shall only view. | High |
| **SCH-07** | The schedule page shall show a weekly grid (Monday–Sunday) of the selected doctor's blocks, each showing its slot length and status (e.g. "30-min slots · Active"), and a slot preview for a chosen date. | Medium |
| **SCH-08** | Changing or deactivating a block shall never move existing appointments; instead the system shall warn how many upcoming appointments are now outside the schedule. | Medium |

### 4.6 Appointment Management

#### Description and Priority

Covers the whole life of an appointment: booking, approval, rescheduling, cancellation, completion, overdue handling and the status history. Corresponds to Test Plan features F-02 (Appointment Booking) and F-03 (Appointment Status Workflow). Figure B-3 shows the status model.

**Priority:** High

#### Stimulus/Response Sequences

| Stimulus (user action) | System response |
|---|---|
| Patient submits a booking | Re-checks the slot and saves the appointment as Pending with a "Requested" history entry. |
| Receptionist submits a booking for a patient | Saves it as Approved with a "Created" history entry: "Appointment booked and approved." |
| Staff click Approve / Decline | Changes the status (Decline → Cancelled, history "Rejected" with the reason). |
| Staff change the date/time | Moves the appointment to the new free slot as Rescheduled and records the old and new time. |
| Doctor requests a new time for an overdue visit | Moves the appointment to the proposed slot as Pending and asks the patient to accept or decline. |
| Doctor saves a consultation or clicks Complete without notes | Marks the appointment Completed. |

#### Functional Requirements

| ID | Requirement | Priority |
|---|---|---|
| **APP-01** | A booking made by a patient shall be saved as Pending; a booking made by a receptionist or administrator shall be saved as Approved. Patients always book for themselves. A patient request shall be confirmed with "Your appointment request was submitted." | High |
| **APP-02** | The booking form shall load doctors by specialization (only Available, non-archived doctors of active specializations with at least one active block), allow dates from today to T + 6 months, show each slot as free or taken and require a reason for visit of 5–500 characters. Picking a past date shall show "Please choose today or a future date." and offer no slots; a day without an active block shall show "The doctor has no schedule on &lt;day&gt;s. Please pick another date." | High |
| **APP-03** | The server shall reject a date before today ("Appointment date cannot be in the past."), a time already passed ("Appointments cannot be booked in the past.") and a date after T + 6 months ("Appointments can be booked at most 6 months in advance."). | High |
| **APP-04** | The server shall reject a time that is not a slot of the doctor's active schedule ("The selected time is outside the doctor's available schedule.") and a slot that overlaps another Pending, Approved or Rescheduled appointment of the doctor ("The selected time slot is already booked. Please choose another slot."). | High |
| **APP-05** | Availability checks and the insert shall run in one serializable transaction so two simultaneous bookings cannot take the same slot; the losing request shall get a friendly message that the slot is already booked or was just taken. | High |
| **APP-06** | A patient shall not have two overlapping active appointments, even with different doctors ("The patient already has another appointment at this date and time."). | High |
| **APP-07** | A patient shall have at most 5 Pending future requests at once; doctor-proposed times do not count. Staff bookings are not limited. | Medium |
| **APP-08** | Bookings shall be rejected for inactive patients, unknown or archived doctors, doctors who are not Available and doctors of inactive specializations. | High |
| **APP-09** | Every creation and status change shall be stored in the appointment history with from-status, to-status, action, notes, user and time, and shown on the details page. | High |
| **APP-10** | Staff shall approve a Pending or Rescheduled appointment whose time has not passed ("Appointment approved."). Approving an appointment whose time has already passed shall be refused ("This appointment time has already passed."). | High |
| **APP-11** | Staff shall decline a Pending request that is not overdue, with an optional reason; the status shall become Cancelled and the history action "Rejected" ("Appointment request rejected."). | High |
| **APP-12** | Staff shall reschedule a Pending, Approved or Rescheduled appointment to a different free slot; the status shall become Rescheduled, the history shall record "Moved from &lt;old&gt; to &lt;new&gt;" and the old slot shall be freed. A successful change shall show "Appointment rescheduled."; choosing the same date and time shall be refused. | High |
| **APP-13** | Cancellation: a patient may cancel his or her own active appointment before its start time (a time proposed by the doctor is declined instead of cancelled); staff may cancel any active appointment; a doctor may cancel only his or her own overdue visit and must give a reason. A visit that already has a consultation record cannot be cancelled, rescheduled or marked as a no-show; it can only be completed. | High |
| **APP-14** | Completion shall be allowed for Approved or Rescheduled appointments, by the appointment's doctor or an administrator, on or after the appointment date ("An appointment cannot be completed before its scheduled date."), except through "Start consultation early" (CON-08). Pending appointments must be approved first. | High |
| **APP-15** | Completed and Cancelled shall be final. Allowed transitions: Pending → Approved, Rescheduled, Cancelled; Approved → Rescheduled, Completed, Cancelled; Rescheduled → Approved, Rescheduled, Completed, Cancelled; plus the doctor-proposal step Approved/Rescheduled → Pending (APP-17). A final appointment shall offer no Approve or Change date/time action, and a forced request shall be refused (e.g. "A Completed appointment cannot be rescheduled." and "An appointment that is Completed cannot be changed to Approved."). | High |
| **APP-16** | A Pending request whose time has passed shall be shown as Overdue, with the notice "Overdue – this request was not approved in time"; Approve and Decline shall not be offered, a forced approval shall be refused with a message that the request is overdue, the status shall stay Pending, and the request must be rescheduled. A confirmed visit whose time has passed without completion shall also be shown as Overdue; the doctor may record the consultation, and the doctor or staff may mark it as a no-show (stored as Cancelled with action "No-show"). | High |
| **APP-17** | For an overdue confirmed visit the doctor may propose a new time with a reason. The appointment shall move to the proposed slot as Pending and wait for the patient, who may accept (→ Rescheduled) or decline (→ Cancelled). Staff cannot approve or decline such a proposal, and it is not shown in the front-desk queue. | Medium |
| **APP-18** | Appointment data shall be scoped by role: staff see all, doctors only their own, patients only their own. Opening another user's appointment shall return Access denied (403); a non-existent one, Not found (404). | High |
| **APP-19** | The appointment list shall offer Upcoming (default; includes today and unresolved overdue items), Past and All views, status tabs with counts, search by reason, patient or doctor name or ID, doctor and date-range filters and pagination of 10; status buttons shall update rows without reloading the page. | Medium |
| **APP-20** | The calendar shall show appointments of the visible month, scoped by role and coloured by status (Overdue in orange), with links to their details. | Low |
| **APP-21** | If two users change the same appointment at the same time, only one change shall apply; the other shall be refused with a message that the status can no longer be changed or that the user should refresh and try again. | Medium |

### 4.7 Consultation Records

#### Description and Priority

Stores the doctor's confidential clinical notes for an appointment and controls what the patient may see. Corresponds to Test Plan feature F-05.

**Priority:** High

#### Stimulus/Response Sequences

| Stimulus (user action) | System response |
|---|---|
| Doctor clicks Start consultation and saves the form | Saves the record and (by default) marks the appointment Completed in the same transaction: "Consultation record saved." |
| Doctor clicks Start consultation early for a future confirmed visit | Saves the record and completes the appointment now, freeing the future slot (history "Completed early"). |
| Doctor edits a Finalized record | Ignores changes to clinical fields and saves only the patient summary and its release. |
| Patient opens My Visit Summaries | Lists only records released to that patient, showing the summary and follow-up date. |

#### Functional Requirements

| ID | Requirement | Priority |
|---|---|---|
| **CON-01** | The appointment's doctor shall record a consultation for an Approved or Rescheduled appointment on or after its date, or for a Completed appointment, with an option (on by default) to mark the appointment Completed in the same transaction. If completion fails, nothing shall be saved. | High |
| **CON-02** | A doctor shall not create a consultation for another doctor's appointment (Access denied), nor for a Pending appointment. | High |
| **CON-03** | A record shall have Consultation Date (required, not in the future), Diagnosis (required, ≤ 1000), Treatment Notes (≤ 4000), Prescription Notes (≤ 2000), Follow-up Date (after the consultation date), Status (Draft or Finalized), Patient Summary (≤ 2000) and Release-to-patient flag. | High |
| **CON-04** | Once a record is Finalized its clinical fields shall be locked and the edit page shall show "This record is finalized."; only the patient summary and its release may change, and a forced change to a clinical field shall be ignored. Saved edits show "Consultation record updated." | High |
| **CON-05** | A record shall not be released without a patient summary ("Write a patient summary before releasing it."). | High |
| **CON-06** | Patients shall see only the summary, doctor, date and follow-up date of their own released records; any other record shall return Not found (404). Diagnosis, treatment and prescription notes are never shown to patients. | High |
| **CON-07** | Only one record shall exist per appointment; opening Create again shall redirect to the existing record with "A consultation record already exists for this appointment." | High |
| **CON-08** | A doctor may start a consultation early for a confirmed appointment dated after today; saving it shall complete the appointment immediately. | Medium |
| **CON-09** | Doctors shall list and search their own records; administrators shall list and read all records but not edit them; receptionists shall have no access. | High |
| **CON-10** | A doctor shall read the full consultation history of a patient only if the doctor has an Approved, Rescheduled or Completed appointment with that patient. | High |
| **CON-11** | Only the doctor who wrote a consultation record shall edit it; any other doctor shall get Access denied and the record shall stay unchanged. | High |

### 4.8 About, Help and Contact Pages

#### Description and Priority

Public and shared information pages and the clinic's contact channel.

**Priority:** Low

#### Stimulus/Response Sequences

| Stimulus (user action) | System response |
|---|---|
| Visitor opens the site | Shows the landing page; signed-in users go to their dashboard. |
| Visitor submits the contact form | Stores the message and shows "Thank you! Your message has been sent. We'll get back to you soon." |
| Visitor submits more than 5 messages within 10 minutes | Shows the "Too many requests" page (HTTP 429). |
| Signed-in user asks the appointment assistant a question | Shows an answer from Gemini or, when it is unavailable, from the built-in FAQ, labelled with its source. |
| Signed-in user asks the assistant a health question | Shows a fixed reply that no medical advice is given and suggests booking an appointment; the question is not sent to Gemini. |

#### Functional Requirements

| ID | Requirement | Priority |
|---|---|---|
| **INFO-01** | The system shall provide a public landing page, an About page (project description, objectives, features, technologies and developers) and a Help page ("How it works") for signed-in users. | Low |
| **INFO-02** | The Contact page shall accept Name (≤ 100), E-mail (valid, ≤ 120), Subject (3–150) and Message (10–2000) from anyone and store the message; the e-mail is pre-filled for signed-in users. | Low |
| **INFO-03** | The contact form shall accept at most 5 messages per 10 minutes from one IP address. | Medium |
| **INFO-04** | Receptionists and administrators shall read the latest 100 messages and mark them read or unread; a reply button opens a pre-addressed message in the user's own e-mail program. | Low |
| **INFO-05** | Errors shall be shown on friendly pages for 400, 403, 404, 429 and 500 without technical details; exceptions shall be logged on the server. | Medium |
| **INFO-06** | Signed-in users shall be able to ask an appointment assistant about booking, appointment statuses, doctors, clinic hours and contact details. Without an API key, or when Gemini fails or its limit is reached, a built-in FAQ shall answer. | Low |
| **INFO-07** | The assistant shall not give medical advice. Questions recognized as an emergency or a health question shall get a fixed reply and shall not be sent to Gemini. Otherwise only the question (with e-mail addresses and long numbers removed), the user's role and public clinic information shall be sent, never patient records or appointments. | High |
| **INFO-08** | An assistant question shall have at most 500 characters, and each account may ask at most 10 questions per minute. | Medium |

## 5. Other Nonfunctional Requirements

### 5.1 Performance Requirements

| ID | Requirement |
|---|---|
| **PERF-01** | The patient, appointment, consultation and doctor lists shall be paginated on the server (10 rows per page; 9 cards per page in the doctor directory) so page size does not grow with the database. |
| **PERF-02** | Frequent lookups shall use database indexes: appointments by (doctor, date, time), (patient, date) and status; patients by (last name, first name); schedules by (doctor, day); activity logs by time; plus the unique indexes listed in Section 6.1. |
| **PERF-03** | Searching, filtering, slot lookup and status changes shall update only the affected part of the page (AJAX) instead of reloading it. |
| **PERF-04** | A calendar request shall return at most 62 days of appointments; dashboard lists shall be limited to a few rows each (e.g. 6 requests, 8 activities). |
| **PERF-05** | With a single clinic's data on the recommended hardware, ordinary pages should respond within 2 seconds. |

### 5.2 Safety Requirements

PAAYO does not control medical equipment; "safety" here means protecting medical data from loss or silent change.

| ID | Requirement |
|---|---|
| **SAFE-01** | Patients and doctors with history shall never be physically deleted: patients are deactivated and doctors archived. Database foreign keys use Restrict for appointments and consultation records so history cannot be removed by accident. |
| **SAFE-02** | Operations that change several records (booking, registration, doctor create/edit/delete, consultation plus completion, user edits) shall run in database transactions so they succeed or fail as a whole. |
| **SAFE-03** | Status-changing and destructive actions (approve, decline, cancel, complete, no-show, deactivate, delete) shall ask for confirmation first. |
| **SAFE-04** | The clinical notes of a Finalized consultation record shall be read-only (CON-04). |
| **SAFE-05** | Every appointment status change shall be kept in the appointment history (APP-09) for accountability. |
| **SAFE-06** | All date rules shall use one clinic clock in the clinic time zone so "today" and "in the past" are the same for every user regardless of server location. |

### 5.3 Security Requirements

| ID | Requirement |
|---|---|
| **SEC-01** | Passwords shall be stored only as salted hashes by ASP.NET Core Identity; the password policy of AUTH-05 and the lockout of AUTH-03 shall apply. |
| **SEC-02** | Every page except the landing, About, Contact, sign-in, registration, password-reset and error pages shall require sign-in; access shall be authorized by role on the server (Section 2.3, Table 4). |
| **SEC-03** | Record ownership shall be resolved from the signed-in account, never from IDs in the URL or form: patients reach only their own data, doctors only their own appointments, schedules and records and their assigned patients. |
| **SEC-04** | Every POST request shall be protected by an anti-forgery token (CSRF). |
| **SEC-05** | The authentication cookie shall be HttpOnly and SameSite=Lax with an 8-hour sliding expiry; deactivation, role change and e-mail change shall invalidate existing sessions. |
| **SEC-06** | HTTP requests shall be redirected to HTTPS in every environment except Testing, and HSTS headers shall be sent in every environment except Development (Section 3.4). |
| **SEC-07** | Sign-in and password-reset responses shall not reveal whether an e-mail address exists (registration must tell the visitor when an e-mail address is already in use, see AUTH-06); return URLs shall be local only. |
| **SEC-08** | Forms shall bind to view models (no over-posting of fields such as UserId or RegistrationDate); Razor output encoding shall prevent XSS; EF Core parameterized queries shall prevent SQL injection. |
| **SEC-09** | Uploaded images shall be checked for size, extension and file signature and saved under random names inside the uploads folder only (DOC-05). |
| **SEC-10** | The public contact form and the appointment assistant shall be rate-limited (INFO-03, INFO-08). |
| **SEC-11** | Users shall never see exception details; errors are logged on the server (INFO-05). |
| **SEC-12** | Database credentials and the Gemini API key shall be kept out of source control (user secrets or environment variables); demo accounts are created only when a demo password is configured. |

### 5.4 Software Quality Attributes

*Table 9. Quality Attributes*

| Attribute | How PAAYO meets it |
|---|---|
| **Usability** | Consistent layout, role-filtered menus, clear status badges, toasts, confirmation dialogs, inline validation messages, a "What happens next" panel on every appointment and an in-app Help page. |
| **Reliability** | All business rules are enforced on the server (not only in the browser); transactions and serializable booking prevent inconsistent data and double bookings. |
| **Availability** | Runs as a single web application; migrations and seed roles are applied automatically at start-up. |
| **Maintainability** | MVC with a service layer (AppointmentService, ScheduleService, AppointmentStatusRules, etc.), view models and partial views; all appointment rules live in one place. |
| **Testability** | 35 automated Playwright + NUnit end-to-end tests run against an in-memory SQLite database with a frozen clinic clock (Tuesday 8 January 2030, 07:00), so every run gives the same result without MySQL. |
| **Portability** | Runs on any OS supported by .NET 10 and MySQL 8; the interface works on desktop and mobile browsers from 360 px wide. |
| **Accessibility** | Labels on all inputs, aria-labels on icon buttons and sufficient colour contrast; status is shown by text as well as colour. |

### 5.5 Business Rules

| ID | Requirement |
|---|---|
| **BR-01** | Each user account has exactly one role: Administrator, Receptionist, Doctor or Patient. |
| **BR-02** | Appointments have five stored statuses: Pending, Approved, Rescheduled, Completed and Cancelled. "Overdue" is derived from status and time and is never stored. |
| **BR-03** | Patient bookings start as Pending; staff bookings start as Approved. |
| **BR-04** | Pending, Approved and Rescheduled appointments occupy the doctor's slot; Completed and Cancelled do not. |
| **BR-05** | Appointments can be booked from the current time up to 6 months ahead, only inside an active schedule block of an Available doctor of an active specialization. |
| **BR-06** | A doctor cannot have two overlapping active appointments, and neither can a patient. |
| **BR-07** | A patient may have at most 5 Pending future requests at a time. |
| **BR-08** | Declining a request, a no-show and a patient declining a proposed time are stored as Cancelled, with the action recorded in the history. |
| **BR-09** | Completed and Cancelled are final statuses. |
| **BR-10** | An appointment can be completed only on or after its date, unless the doctor starts the consultation early. |
| **BR-11** | An overdue Pending request cannot be approved or declined; it must be rescheduled. |
| **BR-12** | A doctor-proposed new time must be answered by the patient, not by the front desk. |
| **BR-13** | One consultation record per appointment; Finalized clinical notes cannot change; a summary must exist before release. |
| **BR-14** | Schedule blocks: slot length 15–60 minutes, at least one slot long, no overlap with another active block of the same doctor and day. |
| **BR-15** | License numbers and specialization names are unique; patient e-mails are unique among patients and doctor e-mails among doctors. |
| **BR-16** | Deactivating a patient cancels all of his or her open appointments, including overdue ones, except visits that already have a consultation record; archiving a doctor requires that no upcoming active appointments remain. |

## 6. Other Requirements

### 6.1 Database Requirements

- The database shall be MySQL 8 (utf8mb4) created by the EF Core migrations InitialCreate (30 Nov 2026), AppointmentAwaitingPatientConfirmation (5 Dec 2026) and DoctorEmailUnique (11 Dec 2026). Equivalent SQL scripts and sample data are in the Database folder.
- Tables: the ASP.NET Core Identity tables (AspNetUsers, AspNetRoles, AspNetUserRoles and related) plus Specializations, Doctors, Patients, DoctorSchedules, Appointments, AppointmentHistories, ConsultationRecords, ActivityLogs and ContactMessages (Figure B-2).

*Table 10. Keys, Constraints and Delete Behaviour*

| Table | Unique constraints | Relationships and delete behaviour |
|---|---|---|
| **Specializations** | Name | Referenced by Doctors (Restrict) |
| **Doctors** | LicenseNumber; Email; UserId | Specialization (Restrict); login account (Set null on account delete) |
| **Patients** | UserId | Login account (Set null on account delete) |
| **DoctorSchedules** | — | Doctor (Cascade) |
| **Appointments** | — | Patient (Restrict); Doctor (Restrict) |
| **AppointmentHistories** | — | Appointment (Cascade) |
| **ConsultationRecords** | AppointmentId (one per appointment) | Appointment, Patient, Doctor (all Restrict) |
| **AspNetUsers** | Normalized e-mail (RequireUniqueEmail) | Roles through AspNetUserRoles |

- Dates of birth, appointment dates, consultation dates and follow-up dates shall be stored as DATE; times as TIME; enumerations as integers.
- On first start the application shall apply migrations, create the four roles and, when Seed:DemoData is true and a demo password is set, load demo data: 7 specializations (Psychiatry inactive), 6 doctors (4 with logins; one On Leave), 12 patients (one inactive), weekly schedules, sample appointments and consultation records.
- The database should be backed up regularly by the clinic (outside the application).

### 6.2 Legal and Privacy Requirements

- The system handles personal and health information and should be operated in line with the Philippine Data Privacy Act of 2012 (RA 10173): collect only needed data, restrict access by role, and protect data in transit (HTTPS) and at rest (server security).
- Consultation notes shall be visible only to the treating doctor, doctors assigned to the patient and the administrator (read-only); patients see only summaries released to them.
- The activity log shall not contain medical details.
- All seeded people, contact details and medical data are fictional and for demonstration only. Google may use text sent to the free Gemini service to improve its products, and its terms do not allow personal data on the free service or any use in clinical practice. The assistant is therefore for demonstration only; a real clinic would need a different AI service and a privacy review, or the FAQ answers only.

### 6.3 System Limitations

- No e-mail or SMS: password-reset links and notifications are not delivered outside the application.
- Single clinic, single time zone, English only.
- Appointments do not store a duration; the length is taken from the schedule block the appointment falls in.
- No per-date schedule exceptions (holidays); leave is handled through availability status or by deactivating blocks, and affected appointments must be rescheduled by staff.
- No billing, payments, laboratory, pharmacy, insurance or video consultation.
- Icons, charts and web fonts depend on public CDNs (jsDelivr and Google Fonts). The appointment assistant treats each question separately, can make mistakes, and recognizes health questions by keywords, so unusual wording may be missed.
- Self-registered e-mail addresses are not verified.

### 6.4 Future Enhancements

- E-mail/SMS reminders and password-reset delivery.
- Holiday and per-date schedule exceptions, and walk-in queue management.
- Online payments and billing, printable prescriptions, and PDF copies of prescriptions and visit summaries (visit summaries can already be printed from the browser).
- Multi-branch support, multiple languages and a mobile app.
- Audit of who viewed medical records, and exportable reports for the administrator.

## Appendix A: Glossary

*Table 11. Glossary*

| Term | Definition |
|---|---|
| **Appointment** | A booking of one patient with one doctor at a date and slot time. |
| **Appointment history** | The audit trail of an appointment: every creation, status change and reschedule with user, time and notes. |
| **Awaiting patient confirmation** | State of a Pending appointment whose new time was proposed by the doctor and must be accepted or declined by the patient. |
| **Consultation record** | The doctor's clinical notes for one appointment (diagnosis, treatment, prescription, follow-up, patient summary). |
| **Draft / Finalized** | Consultation record status; Finalized locks the clinical notes. |
| **Front desk** | The receptionists (and administrator) who process appointment requests. |
| **No-show** | A confirmed visit the patient did not attend; closed as Cancelled with action "No-show". |
| **Overdue** | Derived label: a Pending request or a confirmed visit whose scheduled time has passed without being approved or completed. |
| **Patient summary** | Plain-language text written by the doctor for the patient; visible to the patient only after release. |
| **Release** | The doctor's decision to make a consultation's patient summary visible to the patient. |
| **Schedule block** | A weekly recurring working period of a doctor, e.g. Monday 9:00 AM–12:00 PM in 30-minute slots. |
| **Slot** | A bookable start time generated from a schedule block. |
| **Staff** | Receptionists and administrators. |
| **T** | The clinic's current date in the clinic time zone. |
| **Walk-in** | A patient registered by the front desk rather than through self-registration. |

## Appendix B: Analysis Models

### B.1 Use Case Diagram

![Figure B-1. Use case diagram of PAAYO](images/srs/figure-b-1.png)

*Figure B-1. Use case diagram of PAAYO*

Each line links an actor to a use case it can perform. Doctors cancel only their own overdue visits (with a reason) and manage only their own schedule; receptionists only view schedules, so they are not linked to UC7; the administrator reads consultation records but does not write them. The Contact form (UC18) is also open to visitors who are not signed in.

### B.2 Entity Relationship Diagram

![Figure B-2. Entity relationship diagram (main attributes)](images/srs/figure-b-2.png)

*Figure B-2. Entity relationship diagram (main attributes)*

### B.3 Appointment Status Model

![Figure B-3. Appointment status model (dashed: doctor-proposed new time)](images/srs/figure-b-3.png)

*Figure B-3. Appointment status model (dashed: doctor-proposed new time)*

Overdue is not a state in this model: it is a label shown for a Pending request or an Approved/Rescheduled visit whose time has passed (APP-16).

### B.4 System Architecture

![Figure B-4. Three-tier MVC architecture](images/srs/figure-b-4.png)

*Figure B-4. Three-tier MVC architecture*

### B.5 Use Case Descriptions

**UC8 — Request appointment**

| Item | Description |
|---|---|
| **Actor** | Patient |
| **Precondition** | Patient is signed in and the account is linked to an active patient record. |
| **Main flow** | 1. Patient opens Book an Appointment. 2. Selects a specialization, doctor and date. 3. System shows the slots, marking taken or past slots. 4. Patient selects a free slot and enters the reason. 5. System validates the booking (APP-03 to APP-08) and saves it as Pending with a "Requested" history entry. 6. System shows the details page. |
| **Alternative flows** | 3a. No schedule that day: "The doctor has no schedule on &lt;day&gt;s. Please pick another date." 5a. Slot taken meanwhile: "The selected time slot is already booked. Please choose another slot." 5b. Five Pending requests already open: request refused. |
| **Postcondition** | Appointment exists as Pending and appears in the front-desk queue. |

**UC10 — Approve or decline request**

| Item | Description |
|---|---|
| **Actor** | Receptionist, Administrator |
| **Precondition** | A Pending request exists whose time has not passed and which is not a doctor proposal. |
| **Main flow** | 1. Staff open Appointment Requests. 2. Click Approve and confirm. 3. System sets Approved, records the history and updates the row. |
| **Alternative flows** | 2a. Staff click Decline, enter a reason and confirm; system sets Cancelled with action "Rejected". 1a. Request is Overdue: Approve and Decline are not offered; staff reschedule it (UC11). |
| **Postcondition** | Status is Approved or Cancelled; the patient sees the change in the notification bell. |

**UC11 — Reschedule appointment**

| Item | Description |
|---|---|
| **Actor** | Receptionist, Administrator |
| **Precondition** | Appointment is Pending, Approved or Rescheduled. |
| **Main flow** | 1. Staff open the appointment and click Change date/time. 2. Choose a new date and free slot and optional remarks. 3. System validates the slot, moves the appointment, sets Rescheduled and records "Moved from … to …". |
| **Alternative flows** | 3a. Same date and time: "Please choose a different date or time." 3b. Slot not free or outside the schedule: error, nothing changes. |
| **Postcondition** | Appointment confirmed at the new time; old slot freed. |

**UC15 — Propose a new time for an overdue visit**

| Item | Description |
|---|---|
| **Actor** | Doctor |
| **Precondition** | An Approved/Rescheduled visit of the doctor whose time has passed without completion. |
| **Main flow** | 1. Doctor opens the overdue visit and clicks Request new time. 2. Chooses a free slot and enters a reason. 3. System moves the appointment to that slot as Pending, awaiting the patient's answer (UC13), and records "Reschedule requested". |
| **Alternative flows** | 1a. The patient was seen: Record consultation (UC14). 1b. The patient did not come: Mark no-show (UC20; also available to staff) — status Cancelled with action "No-show". 1c. Cancel the visit with a reason (UC12). |
| **Postcondition** | The proposal waits for the patient, or the visit is completed or closed. |

**UC13 — Answer doctor's proposed time**

| Item | Description |
|---|---|
| **Actor** | Patient |
| **Precondition** | Patient's appointment is Pending and awaiting the patient's confirmation; proposed time is in the future. |
| **Main flow** | 1. Patient opens the appointment from the notification. 2. Clicks Accept. 3. System sets Rescheduled: "New time accepted. Your appointment is confirmed." |
| **Alternative flows** | 2a. Patient clicks Decline: system sets Cancelled and frees the slot. 2b. Proposed time already passed: accept refused; the clinic will contact the patient. |
| **Postcondition** | Appointment confirmed at the new time or cancelled. |

**UC14 — Record consultation**

| Item | Description |
|---|---|
| **Actor** | Doctor |
| **Precondition** | Doctor's own appointment is Approved/Rescheduled and dated today or earlier (or Completed without a record). |
| **Main flow** | 1. Doctor clicks Start consultation. 2. Enters diagnosis, notes, prescription, follow-up date, status and optional patient summary/release. 3. Saves. 4. System saves the record and marks the appointment Completed in one transaction. |
| **Alternative flows** | 1a. Future confirmed appointment: Start consultation early; saving completes the visit now. 3a. Validation error (e.g. release without summary): nothing saved. 1b. Record already exists: redirected to it. |
| **Postcondition** | Consultation record exists; appointment Completed; patient sees the summary if released. |

**UC4 — Manage patients (register a patient)**

| Item | Description |
|---|---|
| **Actor** | Receptionist, Administrator |
| **Main flow** | 1. Staff open Patients → Register patient. 2. Enter the patient's details. 3. System validates (PAT-01 to PAT-05), saves the patient as Active and opens the profile. |
| **Alternative flows** | 3a. Invalid or duplicate data: errors shown under the fields; nothing saved. |
| **Postcondition** | Patient can be booked; if the person later self-registers with the same e-mail, last name and date of birth, the account is linked to this record. |

**UC7 — Manage doctor schedule**

| Item | Description |
|---|---|
| **Actor** | Administrator (any doctor), Doctor (own) |
| **Main flow** | 1. User opens Doctor Schedules / My Schedule. 2. Adds or edits a block (day, start, end, slot length, status). 3. System validates (SCH-02 to SCH-04) and saves; slots are generated from active blocks. |
| **Alternative flows** | 2a. Deactivate/activate a block. 3a. Overlap or too-short block: error. 3b. Existing appointments now outside the schedule: warning with their number. |

### B.6 Class Diagram

Figure B-5 shows the data classes that hold the clinic records, and Figure B-6 shows the service classes that apply the business rules. A filled diamond means the part is deleted with its owner, a slash marks a calculated value, and a dashed arrow means "uses".

![Figure B-5. Class diagram: data classes](images/srs/figure-b-5.png)

*Figure B-5. Class diagram: data classes*

![Figure B-6. Class diagram: service classes](images/srs/figure-b-6.png)

*Figure B-6. Class diagram: service classes*

## Appendix C: Requirements Traceability and Test Results

Test Plan TP-001 numbers its requirements FR-&lt;code&gt;-&lt;nn&gt; per tested feature. The table below links each of the 35 automated test cases to the Test Plan requirement and to the SRS requirement(s) it verifies. The actual result and PASS/FAIL status of each test case are recorded in Section VIII (Detailed Test Cases) of the Test Plan and Test Cases document, and the raw console output of dotnet test is kept in Docs/test-run-output.txt.

*Table 12. Traceability Matrix*

| Test case | Test Plan FR | SRS requirement(s) | Scenario |
|---|---|---|---|
| TC-PAT-01 | FR-PAT-01 | PAT-01 | Register a patient with valid information |
| TC-PAT-02 | FR-PAT-02 | PAT-02 | Register without a last name |
| TC-PAT-03 | FR-PAT-03 | PAT-03 | Date of birth on and just outside both limits |
| TC-PAT-04 | FR-PAT-04 | PAT-04 | First name of 60 and 61 characters |
| TC-PAT-05 | FR-PAT-05 | PAT-05 | E-mail already used by another patient |
| TC-PAT-06 | FR-PAT-06 | PAT-06, APP-08 | Book an inactive patient |
| TC-PAT-07 | FR-PAT-07 | PAT-07 | Search by partial name and non-matching term |
| TC-PAT-08 | FR-PAT-08 | PAT-08 | Patient updates own contact number |
| TC-BOOK-01 | FR-BOOK-01 | APP-01, APP-19 | Patient request saved as Pending, seen by front desk |
| TC-BOOK-02 | FR-BOOK-02 | APP-01 | Staff booking saved as Approved |
| TC-BOOK-03 | FR-BOOK-03 | APP-02, APP-03 | Yesterday / earlier today rejected |
| TC-BOOK-04 | FR-BOOK-04 | APP-03 | T + 6 months accepted, + 1 day rejected |
| TC-BOOK-05 | FR-BOOK-05 | APP-04 | Same slot booked twice |
| TC-BOOK-06 | FR-BOOK-06 | APP-04, SCH-01 | Day and time outside the schedule |
| TC-BOOK-07 | FR-BOOK-07 | APP-09 | Saved appointment matches input; "Requested" history |
| TC-WF-01 | FR-WF-01 | APP-10, APP-19 | Approve from the list without reload |
| TC-WF-02 | FR-WF-02 | APP-11 | Decline with reason → Cancelled, "Rejected" |
| TC-WF-03 | FR-WF-03 | APP-12 | Reschedule; old slot freed |
| TC-WF-04 | FR-WF-04 | APP-15 | Completed appointment cannot change |
| TC-WF-05 | FR-WF-05 | APP-18, SEC-03 | Patient cannot open/cancel another's appointment |
| TC-WF-06 | FR-WF-06 | APP-14 | Cannot complete before the date |
| TC-WF-07 | FR-WF-07 | APP-16 | Past Pending request shown as Overdue |
| TC-SCH-01 | FR-SCH-01 | SCH-01, SCH-07 | Add Saturday block; 8 slots generated |
| TC-SCH-02 | FR-SCH-02 | SCH-02 | Block shorter than one slot |
| TC-SCH-03 | FR-SCH-03 | SCH-03 | Overlapping Monday block |
| TC-SCH-04 | FR-SCH-04 | SCH-04 | Slot lengths 14, 15, 60, 61 |
| TC-SCH-05 | FR-SCH-05 | SCH-05 | Deactivated block offers no slots |
| TC-SCH-06 | FR-SCH-06 | SCH-06 | Doctor cannot edit another doctor's block |
| TC-CON-01 | FR-CON-01 | CON-01, CON-03 | Record consultation; appointment Completed |
| TC-CON-02 | FR-CON-02 | CON-02 | Record for another doctor's appointment |
| TC-CON-03 | FR-CON-03 | CON-04 | Finalized record locked; summary editable |
| TC-CON-04 | FR-CON-04 | CON-05 | Release without summary rejected |
| TC-CON-05 | FR-CON-05 | CON-06 | Patient sees only released summary; draft 404 |
| TC-CON-06 | FR-CON-06 | CON-07 | No second record for the same appointment |
| TC-CON-07 | FR-CON-07 | CON-11 | Edit another doctor's record; author can edit |

Requirements not covered by TP-001 (authentication and user-account administration, dashboards, global search, notifications, the calendar view, doctor and specialization management, the About, Help and Contact pages, and nonfunctional requirements such as performance, security and responsiveness) are outside the test plan's scope and are verified by manual review.
