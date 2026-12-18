using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.ViewModel
{
    // View models for the System Administrator pages, HR Reports and Notifications.
    // The preview fills them with sample data; the real controllers can fill the
    // same classes from the database later, so the views don't change.

    public class OptionModel
    {
        public string Value { get; set; } = "";
        public string Text { get; set; } = "";
    }

    // ---------------- User Accounts ----------------
    public class AccountsPageModel
    {
        public string Tab { get; set; } = "All";
        public string? Query { get; set; }
        public List<TabModel> Tabs { get; set; } = new();
        public List<AccountRowModel> Accounts { get; set; } = new();
        public List<RegistrationRowModel> Registrations { get; set; } = new();
        public List<OptionModel> Departments { get; set; } = new();

        // Create Account form; shown again with errors when it fails.
        public CreateAccountForm Form { get; set; } = new();
        public bool ShowCreateForm { get; set; }

        // Where the page's forms post. The preview keeps the defaults;
        // the real (database) pages set /Admin and /Admin/UserAccounts.
        public string BaseUrl { get; set; } = "/Preview";
        public string ListUrl { get; set; } = "/Preview/Accounts";
        public string DepartmentsUrl { get; set; } = "/Preview/Departments";
    }

    public class AccountRowModel
    {
        public string Id { get; set; } = "";
        public string EmployeeId { get; set; } = "";
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public string Role { get; set; } = "";
        public string RoleLabel { get; set; } = "";
        public string? DeptId { get; set; }
        public string Department { get; set; } = "—";
        public string Position { get; set; } = "";
        public bool Active { get; set; }
        public bool IsMe { get; set; }
        public bool IsHead { get; set; }
        public string? Phone { get; set; }
        public DateTime? Hired { get; set; }
        public string? Sex { get; set; }
        public int? CivilStatusId { get; set; }
        public bool IsSoloParent { get; set; }
        public bool HasHistory { get; set; }   // filed/reviewed something: deactivate only, no delete

        public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(p => char.ToUpperInvariant(p[0])));
    }

    // The Sex / Civil status / Solo parent fields (Create Account and Edit Details).
    // Prefix "Form." for the create form (binds to CreateAccountForm), "" for edit.
    public class EligibilityFieldsModel
    {
        public string Prefix { get; set; } = "";
        public string IdPrefix { get; set; } = "";
        public string? Sex { get; set; }
        public int? CivilStatusId { get; set; }
        public bool IsSoloParent { get; set; }
    }

    public class RegistrationRowModel
    {
        public int Id { get; set; }
        // Real accounts use the Identity user id (a string) instead of Id.
        public string? UserId { get; set; }
        public string Key => UserId ?? Id.ToString();
        public string Name { get; set; } = "";
        public string Email { get; set; } = "";
        public string Ago { get; set; } = "";
    }

    public class CreateAccountForm
    {
        [Required(ErrorMessage = "Enter the first name.")]
        [StringLength(50)]
        [Display(Name = "First name")]
        public string FirstName { get; set; } = "";

        [Required(ErrorMessage = "Enter the last name.")]
        [StringLength(50)]
        [Display(Name = "Last name")]
        public string LastName { get; set; } = "";

        [Required(ErrorMessage = "Enter a work email.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        [StringLength(100)]
        [Display(Name = "Work email")]
        public string Email { get; set; } = "";

        // Employee | HR | Admin. Department Heads are assigned on the Departments page.
        [Required(ErrorMessage = "Choose a role.")]
        public string Role { get; set; } = "Employee";

        [Display(Name = "Department")]
        public string? DeptId { get; set; }

        [Required(ErrorMessage = "Enter the position.")]
        [StringLength(100)]
        public string Position { get; set; } = "";

        // For leave eligibility (not needed for a System Administrator).
        public string? Sex { get; set; }               // Female | Male

        [Display(Name = "Civil status")]
        public int? CivilStatusId { get; set; } = 1;   // Single

        [Display(Name = "Solo parent")]
        public bool IsSoloParent { get; set; }
    }

    // ---------------- Departments ----------------
    public class DepartmentsPageModel
    {
        public List<DeptRowModel> Departments { get; set; } = new();
        public string? NewName { get; set; }
        public string? Error { get; set; }

        // Where the page's forms post (preview defaults; real pages use /Departments).
        public string BaseUrl { get; set; } = "/Preview";
        public string AccountsUrl { get; set; } = "/Preview/Accounts";
    }

    public class DeptRowModel
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string? HeadId { get; set; }
        public string? HeadName { get; set; }
        public int Members { get; set; }
        public int WaitingForHead { get; set; }
        public int AllMembers { get; set; }                          // active + inactive accounts
        public List<OptionModel> Candidates { get; set; } = new();   // active Employees in this department
        // Only an empty department can be deleted, so no account is left without one.
        public bool CanDelete => AllMembers == 0;
    }

    // ---------------- Activity Log ----------------
    public class LogsPageModel
    {
        public List<TabModel> Tabs { get; set; } = new();
        public List<LogRowModel> Rows { get; set; } = new();
    }

    public class LogRowModel
    {
        public string When { get; set; } = "";
        public string Ago { get; set; } = "";
        public string Actor { get; set; } = "";
        public string RoleLabel { get; set; } = "";
        public string Text { get; set; } = "";
        public string? Status { get; set; }
        public string Kind { get; set; } = "";
    }

    // ---------------- Admin dashboard extras ----------------
    public class DeptOverviewModel
    {
        public string Name { get; set; } = "";
        public string? HeadName { get; set; }
        public int Members { get; set; }
    }

    // ---------------- HR Reports ----------------
    public class HrReportsModel
    {
        public int Year { get; set; }
        public DateTime GeneratedAt { get; set; }
        public int Employees { get; set; }
        public int TotalRequests { get; set; }
        public int Approved { get; set; }
        public int Rejected { get; set; }
        public int Open { get; set; }
        public int ApprovalRate { get; set; }        // % of decided requests that were approved
        public decimal OvertimeHours { get; set; }   // approved
        public decimal UndertimeHours { get; set; }  // approved
        public List<TypeReportRow> ByType { get; set; } = new();
        public List<DeptReportRow> ByDept { get; set; } = new();
        public List<OptionModel> ByStatus { get; set; } = new();   // Text = label, Value = count

        // Request report with filters (SRS RPT-1, RPT-2)
        public DateTime From { get; set; }
        public DateTime To { get; set; }
        public int? DeptId { get; set; }
        public string? Kind { get; set; }          // Leave | Overtime | Undertime, null = all
        public string? Status { get; set; }        // Pending | Approved | Rejected | Returned | Cancelled, null = all
        public string? FilterError { get; set; }
        public List<OptionModel> Departments { get; set; } = new();   // Value = id, Text = name
        public List<ReportRequestRow> Matches { get; set; } = new();
        public int MatchApproved { get; set; }
        public int MatchRejected { get; set; }
        public int MatchPending { get; set; }
    }

    public class ReportRequestRow
    {
        public int Id { get; set; }
        public string Kind { get; set; } = "";
        public string Employee { get; set; } = "";
        public string Department { get; set; } = "";
        public string Title { get; set; } = "";
        public string When { get; set; } = "";
        public string Length { get; set; } = "";
        public string Status { get; set; } = "";
        public DateTime Filed { get; set; }
    }

    public class TypeReportRow
    {
        public string Name { get; set; } = "";
        public decimal Credits { get; set; }
        public decimal Used { get; set; }
        public decimal Pending { get; set; }
        public int PercentUsed => Credits > 0 ? (int)Math.Round(Used / Credits * 100) : 0;
    }

    public class DeptReportRow
    {
        public string Name { get; set; } = "";
        public string Head { get; set; } = "—";
        public int Employees { get; set; }
        public decimal DaysUsed { get; set; }
        public int Approved { get; set; }
        public int Pending { get; set; }
        public int OnLeaveToday { get; set; }
    }

    // ---------------- Notifications (every role) ----------------
    public class NotificationsPageModel
    {
        public List<NotificationRowModel> Items { get; set; } = new();

        // Where "Mark all as read" posts (null: the page marks them read itself).
        public string? MarkReadUrl { get; set; }

        // Where opening one row posts its Key (marks just that one read).
        public string? ReadOneUrl { get; set; }
    }

    // One stage of a request in an expanded notification.
    // Tone: done (yellow), ok (green), bad (red), warn (orange), wait / skip (grey).
    public record NotifStep(string Name, string Status, string Tone);

    // One "label: value" line in an expanded notification.
    public record NotifFact(string Label, string Value);

    // One message in a contact conversation (the original or a reply).
    public record NotifReply(string By, string When, string Body, bool Mine);

    public class NotificationRowModel
    {
        public string Text { get; set; } = "";
        public string Ago { get; set; } = "";
        public bool Unread { get; set; }
        public string? Badge { get; set; }     // Approved, Rejected, Waiting ...
        public string? By { get; set; }        // HR, Dept Head
        public string? Details { get; set; }   // shown when expanded
        public string? Link { get; set; }      // the request it is about
        public string? LinkText { get; set; }
        public string Key { get; set; } = "";
        public List<NotifStep> Steps { get; set; } = new();
        public string? NoteFrom { get; set; }
        public string? Note { get; set; }
        public List<NotifFact> Facts { get; set; } = new();
        public List<NotifReply> Thread { get; set; } = new();   // contact message + replies
        public string? ReplyUrl { get; set; }                   // reply box posts here (Admin / HR)
        public string? Headline { get; set; }
        public string? IntroLead { get; set; }
        public string? IntroDates { get; set; }
        public string? IntroTail { get; set; }
        public string? Reason { get; set; }
        public string? Closing { get; set; }
    }
}
