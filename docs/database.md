# Shyft database: ERD and data dictionary

Database: `employmentleaveandovertimemanagementdb` (MySQL 5.7), created by EF Core migrations.
Table and column names follow the ERD in the SRS (Appendix B.2) since migration
`20261218100000_ErdNames`. The C# classes keep their own names; `Data/ErdNames.cs` maps them.

MySQL on Windows shows table names in lowercase (`leave_request` = LEAVE_REQUEST in the ERD).

## ERD

```mermaid
erDiagram
    account_status ||--o{ user_account : "ACCT_STATUS_ID"
    role ||--o{ user_role : "ROLE_ID"
    user_account ||--o{ user_role : "USER_ID"
    user_account ||--o{ user_preference : "USER_ID"
    user_account ||--o{ contact_message : "SENDER_USER_ID"
    user_account ||--o{ contact_reply : "REPLIED_BY_ID"
    contact_message ||--o{ contact_reply : "MSG_ID"
    user_account ||--o{ employee : "USER_ID"
    civil_status ||--o{ employee : "CIVIL_STATUS_ID"
    department ||--o{ employee : "DEPT_ID"
    position ||--o{ employee : "EMP_POSITION"
    employee ||--o{ leave_credit : "EMP_ID"
    leave_type ||--o{ leave_credit : "LTYPE_ID"
    leave_credit ||--o{ leave_balance : "CREDIT_ID"
    employee ||--o{ leave_request : "EMP_ID"
    leave_type ||--o{ leave_request : "LTYPE_ID"
    request_status ||--o{ leave_request : "STATUS_ID"
    user_account ||--o{ leave_document : "RECEIVED_BY_ID"
    leave_request ||--o{ leave_document : "LREQ_ID"
    employee ||--o{ overtime_request : "EMP_ID"
    request_status ||--o{ overtime_request : "STATUS_ID"
    employee ||--o{ undertime_request : "EMP_ID"
    request_status ||--o{ undertime_request : "STATUS_ID"
    user_account ||--o{ request_history : "ACTED_BY_ID"
    decision_reason ||--o{ request_history : "REASON_ID"
    request_status ||--o{ request_history : "STATUS_ID"
```

`holiday`, `app_setting` and `activity_log` have no relationships.
`request_history.REQUEST_TYPE + REQUEST_ID` points to a row in leave_request, overtime_request
or undertime_request (one history table for all three request types).
`employee.EMP_POSITION` points to `position.POS_NAME` (the unique position name).

## Data dictionary

The last column is the C# class and property that uses the column.

| Table | Column | Type | Key | C# property |
|---|---|---|---|---|
| **user_account** | USER_ID | varchar(255) | PK | ApplicationUser.Id |
|  | USER_EMP_NUMBER | varchar(20) |  | ApplicationUser.EmployeeNumber |
|  | ACCT_STATUS_ID | int(11) | FK → account_status.ACCT_STATUS_ID | ApplicationUser.AccountStatusId |
|  | USER_EMAIL | varchar(256) |  | ApplicationUser.Email |
|  | USER_PASSWORD_HASH | longtext, |  | ApplicationUser.PasswordHash |
|  | USER_FNAME | longtext |  | ApplicationUser.FirstName |
|  | USER_LNAME | longtext |  | ApplicationUser.LastName |
|  | USER_PHONE | longtext, |  | ApplicationUser.PhoneNumber |
|  | USER_IS_ACTIVE | tinyint(1) |  | ApplicationUser.IsActive |
|  | DATE_REGISTERED | datetime(6) |  | ApplicationUser.DateRegistered |
|  | USER_NAME | varchar(256) |  | ApplicationUser.UserName |
|  | USER_NORMALIZED_NAME | varchar(256) | Unique | ApplicationUser.NormalizedUserName |
|  | USER_NORMALIZED_EMAIL | varchar(256) |  | ApplicationUser.NormalizedEmail |
|  | USER_EMAIL_CONFIRMED | tinyint(1) |  | ApplicationUser.EmailConfirmed |
|  | USER_SECURITY_STAMP | longtext, |  | ApplicationUser.SecurityStamp |
|  | USER_CONCURRENCY_STAMP | longtext, |  | ApplicationUser.ConcurrencyStamp |
|  | USER_PHONE_CONFIRMED | tinyint(1) |  | ApplicationUser.PhoneNumberConfirmed |
|  | USER_TWO_FACTOR_ENABLED | tinyint(1) |  | ApplicationUser.TwoFactorEnabled |
|  | USER_LOCKOUT_END | datetime(6) |  | ApplicationUser.LockoutEnd |
|  | USER_LOCKOUT_ENABLED | tinyint(1) |  | ApplicationUser.LockoutEnabled |
|  | USER_FAILED_COUNT | int(11) |  | ApplicationUser.AccessFailedCount |
| **role** | ROLE_ID | varchar(255) | PK | IdentityRole.Id |
|  | ROLE_NAME | varchar(256) |  | IdentityRole.Name |
|  | ROLE_NORMALIZED_NAME | varchar(256) | Unique | IdentityRole.NormalizedName |
|  | ROLE_CONCURRENCY_STAMP | longtext, |  | IdentityRole.ConcurrencyStamp |
| **user_role** | USER_ID | varchar(255) | PK, FK → user_account.USER_ID | IdentityUserRole<string>.UserId |
|  | ROLE_ID | varchar(255) | PK, FK → role.ROLE_ID | IdentityUserRole<string>.RoleId |
| **account_status** | ACCT_STATUS_ID | int(11) | PK | AccountStatus.Id |
|  | ACCT_STATUS_NAME | varchar(20) | Unique | AccountStatus.Name |
| **user_preference** | PREF_ID | int(11) | PK | UserPreference.Id |
|  | USER_ID | varchar(255) | FK → user_account.USER_ID | UserPreference.UserId |
|  | PREF_NAME | varchar(50) |  | UserPreference.Name |
|  | PREF_VALUE | varchar(100) |  | UserPreference.Value |
| **contact_message** | MSG_ID | int(11) | PK | ContactMessage.Id |
|  | SENDER_USER_ID | varchar(255) | FK → user_account.USER_ID | ContactMessage.SenderUserId |
|  | SENDER_NAME | varchar(100) |  | ContactMessage.SenderName |
|  | SENDER_EMAIL | varchar(256) |  | ContactMessage.SenderEmail |
|  | MSG_TOPIC | varchar(20) |  | ContactMessage.Topic |
|  | MSG_SENT_TO_ROLE | varchar(20) |  | ContactMessage.SentToRole |
|  | MSG_BODY | varchar(1000) |  | ContactMessage.Body |
|  | MSG_SENT_AT | datetime(6) |  | ContactMessage.SentAt |
| **contact_reply** | REPLY_ID | int(11) | PK | ContactReply.Id |
|  | MSG_ID | int(11) | FK → contact_message.MSG_ID | ContactReply.ContactMessageId |
|  | REPLIED_BY_ID | varchar(255) | FK → user_account.USER_ID | ContactReply.RepliedById |
|  | REPLY_BODY | varchar(1000) |  | ContactReply.Body |
|  | REPLY_DATE | datetime(6) |  | ContactReply.RepliedAt |
| **employee** | EMP_ID | int(11) | PK | Employee.Id |
|  | USER_ID | varchar(255) | FK → user_account.USER_ID | Employee.ApplicationUserId |
|  | DEPT_ID | int(11) | FK → department.DEPT_ID | Employee.DepartmentId |
|  | EMP_POSITION | varchar(100) | FK → position.POS_NAME | Employee.Position |
|  | CIVIL_STATUS_ID | int(11) | FK → civil_status.CIVIL_STATUS_ID | Employee.CivilStatusId |
|  | EMP_FNAME | varchar(50) |  | Employee.FirstName |
|  | EMP_LNAME | varchar(50) |  | Employee.LastName |
|  | EMP_EMAIL | varchar(100) |  | Employee.Email |
|  | EMP_PHONE | varchar(20) |  | Employee.PhoneNumber |
|  | EMP_SEX | varchar(6) |  | Employee.Sex |
|  | EMP_IS_SOLO_PARENT | tinyint(1) |  | Employee.IsSoloParent |
|  | EMP_HIRE_DATE | datetime(6) |  | Employee.HireDate |
| **department** | DEPT_ID | int(11) | PK | Department.Id |
|  | DEPT_NAME | varchar(100) |  | Department.DepartmentName |
|  | DEPT_DESCRIPTION | varchar(250) |  | Department.Description |
| **position** | POS_ID | int(11) | PK | Position.Id |
|  | POS_NAME | varchar(100) | Unique | Position.Name |
| **civil_status** | CIVIL_STATUS_ID | int(11) | PK | CivilStatus.Id |
|  | CIVIL_STATUS_NAME | varchar(20) | Unique | CivilStatus.Name |
| **leave_type** | LTYPE_ID | int(11) | PK | LeaveType.Id |
|  | LTYPE_NAME | varchar(100) |  | LeaveType.LeaveName |
|  | LTYPE_DESCRIPTION | varchar(250) |  | LeaveType.Description |
|  | LTYPE_DEFAULT_DAYS | int(11) |  | LeaveType.DefaultDays |
|  | LTYPE_ELIGIBLE_SEX | varchar(6) |  | LeaveType.EligibleSex |
|  | LTYPE_MARRIED_ONLY | tinyint(1) |  | LeaveType.MarriedOnly |
|  | LTYPE_SOLO_PARENT_ONLY | tinyint(1) |  | LeaveType.SoloParentOnly |
|  | LTYPE_DOC_AFTER_DAYS | int(11) |  | LeaveType.DocumentAfterDays |
|  | LTYPE_DOC_NAME | varchar(60) |  | LeaveType.DocumentName |
| **leave_credit** | CREDIT_ID | int(11) | PK | LeaveCredit.Id |
|  | EMP_ID | int(11) | FK → employee.EMP_ID | LeaveCredit.EmployeeId |
|  | LTYPE_ID | int(11) | FK → leave_type.LTYPE_ID | LeaveCredit.LeaveTypeId |
|  | CREDIT_YEAR | int(11) |  | LeaveCredit.Year |
|  | CREDIT_DAYS | int(11) |  | LeaveCredit.Days |
| **leave_balance** | BAL_ID | int(11) | PK | LeaveBalance.Id |
|  | CREDIT_ID | int(11) | FK → leave_credit.CREDIT_ID, Unique | LeaveBalance.LeaveCreditId |
|  | BAL_REMAINING_DAYS | int(11) |  | LeaveBalance.RemainingDays |
| **leave_request** | LREQ_ID | int(11) | PK | LeaveRequest.Id |
|  | EMP_ID | int(11) | FK → employee.EMP_ID | LeaveRequest.EmployeeId |
|  | LTYPE_ID | int(11) | FK → leave_type.LTYPE_ID | LeaveRequest.LeaveTypeId |
|  | STATUS_ID | int(11) | FK → request_status.STATUS_ID | LeaveRequest.StatusId |
|  | LREQ_START_DATE | datetime(6) |  | LeaveRequest.StartDate |
|  | LREQ_END_DATE | datetime(6) |  | LeaveRequest.EndDate |
|  | LREQ_REASON | varchar(500) |  | LeaveRequest.Reason |
|  | LREQ_DATE_FILED | datetime(6) |  | LeaveRequest.DateFiled |
| **leave_document** | DOC_ID | int(11) | PK | LeaveDocument.Id |
|  | LREQ_ID | int(11) | FK → leave_request.LREQ_ID, Unique | LeaveDocument.LeaveRequestId |
|  | RECEIVED_BY_ID | varchar(255) | FK → user_account.USER_ID | LeaveDocument.ReceivedById |
|  | DOC_TYPE | varchar(60) |  | LeaveDocument.DocumentType |
|  | DOC_SUBMITTED_VIA | varchar(10) |  | LeaveDocument.SubmittedVia |
|  | DOC_SUBMITTED_AT | datetime(6) |  | LeaveDocument.SubmittedAt |
|  | DOC_RECEIVED_AT | datetime(6) |  | LeaveDocument.ReceivedAt |
| **overtime_request** | OT_ID | int(11) | PK | OvertimeRequest.Id |
|  | EMP_ID | int(11) | FK → employee.EMP_ID | OvertimeRequest.EmployeeId |
|  | STATUS_ID | int(11) | FK → request_status.STATUS_ID | OvertimeRequest.StatusId |
|  | OT_DATE | datetime(6) |  | OvertimeRequest.OvertimeDate |
|  | OT_START_TIME | time(6) |  | OvertimeRequest.StartTime |
|  | OT_END_TIME | time(6) |  | OvertimeRequest.EndTime |
|  | OT_HOURS | decimal(65,30) |  | OvertimeRequest.Hours |
|  | OT_REASON | varchar(500) |  | OvertimeRequest.Reason |
|  | OT_DATE_FILED | datetime(6) |  | OvertimeRequest.DateFiled |
| **undertime_request** | UT_ID | int(11) | PK | UnderTimeRequest.Id |
|  | EMP_ID | int(11) | FK → employee.EMP_ID | UnderTimeRequest.EmployeeId |
|  | STATUS_ID | int(11) | FK → request_status.STATUS_ID | UnderTimeRequest.StatusId |
|  | UT_DATE | datetime(6) |  | UnderTimeRequest.RequestDate |
|  | UT_START_TIME | time(6) |  | UnderTimeRequest.RequestedStartTime |
|  | UT_END_TIME | time(6) |  | UnderTimeRequest.RequestedEndTime |
|  | UT_REASON | varchar(500) |  | UnderTimeRequest.Reason |
|  | UT_DATE_FILED | datetime(6) |  | UnderTimeRequest.DateFiled |
| **request_status** | STATUS_ID | int(11) | PK | RequestStatus.Id |
|  | STATUS_NAME | varchar(30) | Unique | RequestStatus.Name |
| **request_history** | HIST_ID | int(11) | PK | RequestHistory.Id |
|  | REQUEST_TYPE | varchar(10) |  | RequestHistory.RequestType |
|  | REQUEST_ID | int(11) |  | RequestHistory.RequestId |
|  | STATUS_ID | int(11) | FK → request_status.STATUS_ID | RequestHistory.StatusId |
|  | ACTED_BY_ID | varchar(255) | FK → user_account.USER_ID | RequestHistory.ActedById |
|  | REASON_ID | int(11) | FK → decision_reason.REASON_ID | RequestHistory.ReasonId |
|  | HIST_ACTION | varchar(30) |  | RequestHistory.Action |
|  | HIST_REMARKS | varchar(500) |  | RequestHistory.Remarks |
|  | HIST_DATE | datetime(6) |  | RequestHistory.ActedAt |
| **decision_reason** | REASON_ID | int(11) | PK | DecisionReason.Id |
|  | REASON_NAME | varchar(60) | Unique | DecisionReason.Name |
| **holiday** | HOLIDAY_ID | int(11) | PK | Holiday.Id |
|  | HOLIDAY_DATE | date | Unique | Holiday.Date |
|  | HOLIDAY_NAME | varchar(100) |  | Holiday.Name |
| **app_setting** | SETTING_ID | int(11) | PK | SystemSetting.Id |
|  | SETTING_KEY | varchar(100) | Unique | SystemSetting.SettingKey |
|  | SETTING_VALUE | varchar(500) |  | SystemSetting.SettingValue |
| **activity_log** | LOG_ID | int(11) | PK | ActivityLog.Id |
|  | LOG_ACTION | varchar(100) |  | ActivityLog.Action |
|  | LOG_DESCRIPTION | varchar(500) |  | ActivityLog.Description |
|  | LOG_PERFORMED_BY | varchar(150) |  | ActivityLog.PerformedBy |
|  | LOG_DATE | datetime(6) |  | ActivityLog.CreatedAt |

`user_account` columns from USER_NAME to USER_FAILED_COUNT are standard ASP.NET Identity columns
(log-in name, lockout after 5 wrong passwords, security stamps).
