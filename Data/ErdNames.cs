using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Models.Request;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EmploymentLeaveAndOvertimeManagement.Data
{
    /// <summary>
    /// The table and column names from our ERD (Appendix B.2).
    /// The C# classes keep their own names (LeaveRequest.StartDate); only the
    /// database uses the ERD names (leave_request.LREQ_START_DATE).
    /// Applied at the end of OnModelCreating. Migration 20261218100000_ErdNames
    /// renamed the existing tables to these names.
    /// </summary>
    public static class ErdNames
    {
        // C# class → (table, C# property → column)
        public static readonly Dictionary<Type, (string Table, Dictionary<string, string> Columns)> Map = new()
        {
            [typeof(ApplicationUser)] = ("user_account", new Dictionary<string, string> { ["Id"] = "USER_ID", ["EmployeeNumber"] = "USER_EMP_NUMBER", ["AccountStatusId"] = "ACCT_STATUS_ID", ["Email"] = "USER_EMAIL", ["PasswordHash"] = "USER_PASSWORD_HASH", ["FirstName"] = "USER_FNAME", ["LastName"] = "USER_LNAME", ["PhoneNumber"] = "USER_PHONE", ["IsActive"] = "USER_IS_ACTIVE", ["DateRegistered"] = "DATE_REGISTERED", ["UserName"] = "USER_NAME", ["NormalizedUserName"] = "USER_NORMALIZED_NAME", ["NormalizedEmail"] = "USER_NORMALIZED_EMAIL", ["EmailConfirmed"] = "USER_EMAIL_CONFIRMED", ["SecurityStamp"] = "USER_SECURITY_STAMP", ["ConcurrencyStamp"] = "USER_CONCURRENCY_STAMP", ["PhoneNumberConfirmed"] = "USER_PHONE_CONFIRMED", ["TwoFactorEnabled"] = "USER_TWO_FACTOR_ENABLED", ["LockoutEnd"] = "USER_LOCKOUT_END", ["LockoutEnabled"] = "USER_LOCKOUT_ENABLED", ["AccessFailedCount"] = "USER_FAILED_COUNT" }),
            [typeof(IdentityRole)] = ("role", new Dictionary<string, string> { ["Id"] = "ROLE_ID", ["Name"] = "ROLE_NAME", ["NormalizedName"] = "ROLE_NORMALIZED_NAME", ["ConcurrencyStamp"] = "ROLE_CONCURRENCY_STAMP" }),
            [typeof(IdentityUserRole<string>)] = ("user_role", new Dictionary<string, string> { ["UserId"] = "USER_ID", ["RoleId"] = "ROLE_ID" }),
            [typeof(AccountStatus)] = ("account_status", new Dictionary<string, string> { ["Id"] = "ACCT_STATUS_ID", ["Name"] = "ACCT_STATUS_NAME" }),
            [typeof(UserPreference)] = ("user_preference", new Dictionary<string, string> { ["Id"] = "PREF_ID", ["UserId"] = "USER_ID", ["Name"] = "PREF_NAME", ["Value"] = "PREF_VALUE" }),
            [typeof(ContactMessage)] = ("contact_message", new Dictionary<string, string> { ["Id"] = "MSG_ID", ["SenderUserId"] = "SENDER_USER_ID", ["SenderName"] = "SENDER_NAME", ["SenderEmail"] = "SENDER_EMAIL", ["Topic"] = "MSG_TOPIC", ["SentToRole"] = "MSG_SENT_TO_ROLE", ["Body"] = "MSG_BODY", ["SentAt"] = "MSG_SENT_AT" }),
            [typeof(ContactReply)] = ("contact_reply", new Dictionary<string, string> { ["Id"] = "REPLY_ID", ["ContactMessageId"] = "MSG_ID", ["RepliedById"] = "REPLIED_BY_ID", ["Body"] = "REPLY_BODY", ["RepliedAt"] = "REPLY_DATE" }),
            [typeof(Employee)] = ("employee", new Dictionary<string, string> { ["Id"] = "EMP_ID", ["ApplicationUserId"] = "USER_ID", ["DepartmentId"] = "DEPT_ID", ["Position"] = "EMP_POSITION", ["CivilStatusId"] = "CIVIL_STATUS_ID", ["FirstName"] = "EMP_FNAME", ["LastName"] = "EMP_LNAME", ["Email"] = "EMP_EMAIL", ["PhoneNumber"] = "EMP_PHONE", ["Sex"] = "EMP_SEX", ["IsSoloParent"] = "EMP_IS_SOLO_PARENT", ["HireDate"] = "EMP_HIRE_DATE" }),
            [typeof(Department)] = ("department", new Dictionary<string, string> { ["Id"] = "DEPT_ID", ["DepartmentName"] = "DEPT_NAME", ["Description"] = "DEPT_DESCRIPTION" }),
            [typeof(Position)] = ("position", new Dictionary<string, string> { ["Id"] = "POS_ID", ["Name"] = "POS_NAME" }),
            [typeof(CivilStatus)] = ("civil_status", new Dictionary<string, string> { ["Id"] = "CIVIL_STATUS_ID", ["Name"] = "CIVIL_STATUS_NAME" }),
            [typeof(LeaveType)] = ("leave_type", new Dictionary<string, string> { ["Id"] = "LTYPE_ID", ["LeaveName"] = "LTYPE_NAME", ["Description"] = "LTYPE_DESCRIPTION", ["DefaultDays"] = "LTYPE_DEFAULT_DAYS", ["EligibleSex"] = "LTYPE_ELIGIBLE_SEX", ["MarriedOnly"] = "LTYPE_MARRIED_ONLY", ["SoloParentOnly"] = "LTYPE_SOLO_PARENT_ONLY", ["DocumentAfterDays"] = "LTYPE_DOC_AFTER_DAYS", ["DocumentName"] = "LTYPE_DOC_NAME" }),
            [typeof(LeaveCredit)] = ("leave_credit", new Dictionary<string, string> { ["Id"] = "CREDIT_ID", ["EmployeeId"] = "EMP_ID", ["LeaveTypeId"] = "LTYPE_ID", ["Year"] = "CREDIT_YEAR", ["Days"] = "CREDIT_DAYS" }),
            [typeof(LeaveBalance)] = ("leave_balance", new Dictionary<string, string> { ["Id"] = "BAL_ID", ["LeaveCreditId"] = "CREDIT_ID", ["RemainingDays"] = "BAL_REMAINING_DAYS" }),
            [typeof(LeaveRequest)] = ("leave_request", new Dictionary<string, string> { ["Id"] = "LREQ_ID", ["EmployeeId"] = "EMP_ID", ["LeaveTypeId"] = "LTYPE_ID", ["StatusId"] = "STATUS_ID", ["StartDate"] = "LREQ_START_DATE", ["EndDate"] = "LREQ_END_DATE", ["Reason"] = "LREQ_REASON", ["DateFiled"] = "LREQ_DATE_FILED" }),
            [typeof(LeaveDocument)] = ("leave_document", new Dictionary<string, string> { ["Id"] = "DOC_ID", ["LeaveRequestId"] = "LREQ_ID", ["ReceivedById"] = "RECEIVED_BY_ID", ["DocumentType"] = "DOC_TYPE", ["SubmittedVia"] = "DOC_SUBMITTED_VIA", ["SubmittedAt"] = "DOC_SUBMITTED_AT", ["ReceivedAt"] = "DOC_RECEIVED_AT" }),
            [typeof(OvertimeRequest)] = ("overtime_request", new Dictionary<string, string> { ["Id"] = "OT_ID", ["EmployeeId"] = "EMP_ID", ["StatusId"] = "STATUS_ID", ["OvertimeDate"] = "OT_DATE", ["StartTime"] = "OT_START_TIME", ["EndTime"] = "OT_END_TIME", ["Hours"] = "OT_HOURS", ["Reason"] = "OT_REASON", ["DateFiled"] = "OT_DATE_FILED" }),
            [typeof(UnderTimeRequest)] = ("undertime_request", new Dictionary<string, string> { ["Id"] = "UT_ID", ["EmployeeId"] = "EMP_ID", ["StatusId"] = "STATUS_ID", ["RequestDate"] = "UT_DATE", ["RequestedStartTime"] = "UT_START_TIME", ["RequestedEndTime"] = "UT_END_TIME", ["Reason"] = "UT_REASON", ["DateFiled"] = "UT_DATE_FILED" }),
            [typeof(RequestStatus)] = ("request_status", new Dictionary<string, string> { ["Id"] = "STATUS_ID", ["Name"] = "STATUS_NAME" }),
            [typeof(RequestHistory)] = ("request_history", new Dictionary<string, string> { ["Id"] = "HIST_ID", ["RequestType"] = "REQUEST_TYPE", ["RequestId"] = "REQUEST_ID", ["StatusId"] = "STATUS_ID", ["ActedById"] = "ACTED_BY_ID", ["ReasonId"] = "REASON_ID", ["Action"] = "HIST_ACTION", ["Remarks"] = "HIST_REMARKS", ["ActedAt"] = "HIST_DATE" }),
            [typeof(DecisionReason)] = ("decision_reason", new Dictionary<string, string> { ["Id"] = "REASON_ID", ["Name"] = "REASON_NAME" }),
            [typeof(Holiday)] = ("holiday", new Dictionary<string, string> { ["Id"] = "HOLIDAY_ID", ["Date"] = "HOLIDAY_DATE", ["Name"] = "HOLIDAY_NAME" }),
            [typeof(SystemSetting)] = ("app_setting", new Dictionary<string, string> { ["Id"] = "SETTING_ID", ["SettingKey"] = "SETTING_KEY", ["SettingValue"] = "SETTING_VALUE" }),
            [typeof(ActivityLog)] = ("activity_log", new Dictionary<string, string> { ["Id"] = "LOG_ID", ["Action"] = "LOG_ACTION", ["Description"] = "LOG_DESCRIPTION", ["PerformedBy"] = "LOG_PERFORMED_BY", ["CreatedAt"] = "LOG_DATE" }),
        };

        public static void Apply(ModelBuilder modelBuilder)
        {
            foreach (var (type, (table, columns)) in Map)
            {
                var entity = modelBuilder.Entity(type);
                entity.ToTable(table);

                foreach (var (property, column) in columns)
                {
                    entity.Property(property).HasColumnName(column);
                }
            }
        }
    }
}
