# Shyft database: ERD and data dictionary

Database: `employmentleaveandovertimemanagementdb` (MySQL 5.7 / 8.0), created by EF Core migrations.
Last updated with migration `20261214210000_PaternityProofAndEmployeeDetails`.

## ERD

```mermaid
erDiagram
    AccountStatuses ||--o{ AspNetUsers : "AccountStatusId"
    AspNetUsers ||--o{ AspNetUserRoles : ""
    AspNetRoles ||--o{ AspNetUserRoles : ""
    AspNetUsers ||--o| Employees : "ApplicationUserId"
    AspNetUsers ||--o{ UserPreferences : "UserId"
    AspNetUsers ||--o{ RequestHistories : "ActedById"
    Departments ||--o{ Employees : "DepartmentId"
    Positions ||--o{ Employees : "Position (Name)"
    Employees ||--o{ LeaveCredits : "EmployeeId"
    LeaveTypes ||--o{ LeaveCredits : "LeaveTypeId"
    LeaveCredits ||--|| LeaveBalances : "LeaveCreditId"
    Employees ||--o{ LeaveRequests : "EmployeeId"
    LeaveTypes ||--o{ LeaveRequests : "LeaveTypeId"
    Employees ||--o{ OvertimeRequests : "EmployeeId"
    Employees ||--o{ UnderTimeRequest : "EmployeeId"
    RequestStatuses ||--o{ LeaveRequests : "StatusId"
    RequestStatuses ||--o{ OvertimeRequests : "StatusId"
    RequestStatuses ||--o{ UnderTimeRequest : "StatusId"
    RequestStatuses ||--o{ RequestHistories : "StatusId"
    DecisionReasons ||--o{ RequestHistories : "ReasonId"
    CivilStatuses ||--o{ Employees : "CivilStatusId"
    LeaveRequests ||--o| LeaveDocuments : "LeaveRequestId"
    AspNetUsers ||--o{ LeaveDocuments : "ReceivedById"
    AspNetUsers ||--o{ ContactMessages : "SenderUserId"
    ContactMessages ||--o{ ContactReplies : "ContactMessageId"
    AspNetUsers ||--o{ ContactReplies : "RepliedById"
```

`Holidays` has no relationships: leave days skip weekends and the dates in it.

`RequestHistories.RequestType + RequestId` points to a row in LeaveRequests, OvertimeRequests or
UnderTimeRequest (one history table for all three request types).

## Data dictionary

### Lookup tables

| Table | Column | Type | Key | Notes |
|---|---|---|---|---|
| **RequestStatuses** | Id | int | PK | 1 Pending, 2 Pending HR Review, 3 Approved, 4 Rejected, 5 Returned, 6 Cancelled |
| | Name | varchar(30) | Unique | |
| **AccountStatuses** | Id | int | PK | 1 Pending, 2 Approved, 3 Declined |
| | Name | varchar(20) | Unique | |
| **DecisionReasons** | Id | int | PK | 1 Coverage conflict … 7 Other |
| | Name | varchar(60) | Unique | Picked when a request is rejected or returned |
| **Positions** | Id | int | PK | |
| | Name | varchar(100) | Unique (AK) | Employees.Position points here; new positions are added automatically |
| **CivilStatuses** | Id | int | PK | 1 Single, 2 Married, 3 Widowed, 4 Separated |
| | Name | varchar(20) | Unique | |
| **Holidays** | Id | int | PK | Managed by HR (HR → Holidays) |
| | Date | date | Unique | Not counted as a leave day |
| | Name | varchar(100) | | e.g. Rizal Day |
| **LeaveTypes** | Id | int | PK | |
| | LeaveName | varchar | | Vacation, Sick, Maternity (105 days, RA 11210), … |
| | Description | varchar | | |
| | DefaultDays | int | | Yearly days given to each employee |
| | EligibleSex | varchar(6) | | Female (Maternity), Male (Paternity), null = anyone |
| | MarriedOnly | bool | | Paternity Leave |
| | SoloParentOnly | bool | | Solo Parent Leave |
| | DocumentAfterDays | int | | Document needed from this many working days (Sick 3, Maternity 1, Paternity 1) |
| | DocumentName | varchar(60) | | Medical certificate (Sick, Maternity), Child's birth certificate (Paternity) |

### People and organization

| Table | Column | Type | Key | Notes |
|---|---|---|---|---|
| **AspNetUsers** | Id | varchar(255) | PK | ASP.NET Identity user (login) |
| | FirstName, LastName | varchar | | |
| | EmployeeNumber | varchar(20) | | EMP-/DMH-/HR- + 6 digits, ADM-0001 |
| | IsActive | bool | | Deactivated accounts can't log in |
| | DateRegistered | datetime | | When the account was created (ERD: DATE_REGISTERED) |
| | AccountStatusId | int | FK → AccountStatuses | |
| | Email, PasswordHash, … | | | Standard Identity columns |
| **AspNetRoles / AspNetUserRoles** | | | | Roles: Admin, HR, DepartmentHead, Employee |
| **Departments** | Id | int | PK | |
| | DepartmentName | varchar(100) | | |
| | Description | varchar(250) | | |
| **Employees** | Id | int | PK | |
| | ApplicationUserId | varchar(255) | FK → AspNetUsers | |
| | FirstName, LastName, Email, PhoneNumber | varchar | | |
| | Position | varchar(100) | FK → Positions.Name | |
| | HireDate | datetime | | |
| | DepartmentId | int | FK → Departments | |
| | Sex | varchar(6) | | Female / Male (leave eligibility) |
| | CivilStatusId | int | FK → CivilStatuses | |
| | IsSoloParent | bool | | |

### Leave credits and balances

| Table | Column | Type | Key | Notes |
|---|---|---|---|---|
| **LeaveCredits** | Id | int | PK | Days given per employee, leave type and year |
| | EmployeeId | int | FK → Employees | Unique with LeaveTypeId + Year |
| | LeaveTypeId | int | FK → LeaveTypes | |
| | Year | int | | |
| | Days | int | | |
| **LeaveBalances** | Id | int | PK | Remaining days (one per credit) |
| | LeaveCreditId | int | FK → LeaveCredits, unique | |
| | RemainingDays | int | | Lowered only when HR approves a leave |

### Requests and their history

| Table | Column | Type | Key | Notes |
|---|---|---|---|---|
| **LeaveRequests** | Id | int | PK | |
| | EmployeeId | int | FK → Employees | |
| | LeaveTypeId | int | FK → LeaveTypes | |
| | StartDate, EndDate | datetime | | |
| | Reason | varchar | | |
| | StatusId | int | FK → RequestStatuses | |
| | DateFiled | datetime | | |
| **OvertimeRequests** | Id, EmployeeId, OvertimeDate, StartTime, EndTime, Hours, Reason, StatusId, DateFiled | | | StatusId FK → RequestStatuses |
| **UnderTimeRequest** | Id, EmployeeId, RequestDate, RequestedStartTime, RequestedEndTime, Reason, StatusId, DateFiled | | | StatusId FK → RequestStatuses |
| **LeaveDocuments** | Id | int | PK | Supporting document of a leave (no file stored) |
| | LeaveRequestId | int | FK → LeaveRequests, unique | |
| | DocumentType | varchar(60) | | Medical certificate |
| | SubmittedVia | varchar(10) | | Email (HR is notified) or Personal (handed to HR) |
| | SubmittedAt | datetime | | When the employee filed it |
| | ReceivedById | varchar(255) | FK → AspNetUsers | The HR who received the paper |
| | ReceivedAt | datetime | | Null = not handed in yet (HR can't approve) |
| **RequestHistories** | Id | int | PK | One row per step of a request |
| | RequestType | varchar(10) | Index | Leave / Overtime / Undertime |
| | RequestId | int | Index | Id in that request table |
| | Action | varchar(30) | | Submitted, Resubmitted, Sent to HR, Recommended, Not Recommended, Approved, Rejected, Returned, Cancelled |
| | StatusId | int | FK → RequestStatuses | Status after this step |
| | ActedById | varchar(255) | FK → AspNetUsers (null = system) | |
| | ReasonId | int | FK → DecisionReasons (nullable) | |
| | Remarks | varchar(500) | | The reviewer's note |
| | ActedAt | datetime | | |

### Settings and logs

| Table | Column | Type | Key | Notes |
|---|---|---|---|---|
| **AppSettings** (was SystemSettings) | Id | int | PK | App-wide settings |
| | SettingKey | varchar(100) | Unique | e.g. MaxOvertimeHoursPerDay, SystemName |
| | SettingValue | varchar(500) | | |
| **UserPreferences** | Id | int | PK | Per-user values |
| | UserId | varchar(255) | FK → AspNetUsers | Unique with Name |
| | Name | varchar(50) | | DefaultPassword, NotificationsReadAt, Read:&lt;key&gt; |
| | Value | varchar(100) | | |
| **ContactMessages** | Id | int | PK | Sent from About & Contact |
| | SenderUserId | varchar(255) | FK → AspNetUsers (null = no account) | |
| | SenderName, SenderEmail | varchar | | |
| | Topic | varchar(20) | | account, leave, bug, other |
| | SentToRole | varchar(20) | | Admin or HR (who sees and replies) |
| | Body | varchar(1000) | | |
| | SentAt | datetime | | |
| **ContactReplies** | Id | int | PK | Replies shown in the sender's Notifications |
| | ContactMessageId | int | FK → ContactMessages | |
| | RepliedById | varchar(255) | FK → AspNetUsers | |
| | Body | varchar(1000) | | |
| | RepliedAt | datetime | | |
| **ActivityLogs** | Id, Action, Description, PerformedBy, CreatedAt | | | Audit trail of everything done in the system |
