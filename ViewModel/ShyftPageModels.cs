using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.ViewModel
{
    // View models for the shyft. menu pages (profile, Dept Head and HR pages).

    // ---------------- My Profile (every role) ----------------
    public class ProfileModel
    {
        // Read-only: managed by the System Administrator.
        public string Name { get; set; } = "";
        public string EmployeeId { get; set; } = "";
        public string RoleLabel { get; set; } = "";
        public string Department { get; set; } = "—";
        public string Position { get; set; } = "";
        public DateTime? HireDate { get; set; }
        public string? DepartmentHead { get; set; }

        // The user can change these.
        [Required(ErrorMessage = "Enter your email address.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        [StringLength(100)]
        public string Email { get; set; } = "";

        [Phone(ErrorMessage = "Enter a valid phone number.")]
        [StringLength(20)]
        [Display(Name = "Phone number")]
        public string? Phone { get; set; }

        public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(p => char.ToUpperInvariant(p[0])));
    }

    // Tabs on list pages: label, count badge, link.
    public class TabModel
    {
        public string Label { get; set; } = "";
        public int Count { get; set; }
        public bool Selected { get; set; }
        public string Url { get; set; } = "";
    }

    // ---------------- Department Head ----------------
    public class ReviewsPageModel
    {
        public List<TabModel> Tabs { get; set; } = new();
        public string Tab { get; set; } = "Waiting";
        public List<RequestRowModel> Waiting { get; set; } = new();
        public List<RequestRowModel> Reviewed { get; set; } = new();
    }

    public class TeamPageModel
    {
        public string DeptName { get; set; } = "";
        public List<string> LeaveTypes { get; set; } = new();
        public List<TeamMemberModel> Members { get; set; } = new();
    }

    public class TeamMemberModel
    {
        public string Name { get; set; } = "";
        public string EmployeeId { get; set; } = "";
        public string Position { get; set; } = "";
        public bool IsYou { get; set; }
        public bool OnLeaveToday { get; set; }
        public List<decimal> DaysLeft { get; set; } = new();   // same order as LeaveTypes
    }

    // ---------------- HR ----------------
    public class HrRequestsPageModel
    {
        public List<TabModel> Tabs { get; set; } = new();
        public string Tab { get; set; } = "";
        public List<RequestRowModel> Rows { get; set; } = new();
    }

    public class EmployeesPageModel
    {
        public List<string> LeaveTypes { get; set; } = new();
        public List<EmployeeCreditsModel> Employees { get; set; } = new();
    }

    public class EmployeeCreditsModel
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string EmployeeId { get; set; } = "";
        public string Position { get; set; } = "";
        public string Department { get; set; } = "";
        public string RoleLabel { get; set; } = "";
        public bool Active { get; set; }
        public List<CreditModel> Credits { get; set; } = new();
    }

    public class CreditModel
    {
        public int TypeId { get; set; }
        public string TypeName { get; set; } = "";
        public decimal Total { get; set; }
        public decimal Used { get; set; }
        public decimal Left => Total - Used;
    }

    public class LeaveTypesPageModel
    {
        public List<LeaveTypeRowModel> Types { get; set; } = new();
        public string? NewName { get; set; }
        public decimal? NewDays { get; set; }
        public string? Error { get; set; }
    }

    // HR → Overtime: monthly overtime per employee (for payroll).
    public class OvertimeSummaryModel
    {
        public DateTime Month { get; set; }                 // first day of the month
        public int MaxHoursPerDay { get; set; }
        public List<OvertimeSummaryRow> Rows { get; set; } = new();
        public decimal TotalApproved => Rows.Sum(r => r.ApprovedHours);
        public decimal TotalPending => Rows.Sum(r => r.PendingHours);
    }

    public class OvertimeSummaryRow
    {
        public string EmployeeId { get; set; } = "";
        public string Name { get; set; } = "";
        public string Department { get; set; } = "";
        public int Requests { get; set; }
        public decimal ApprovedHours { get; set; }
        public decimal PendingHours { get; set; }
    }

    public class HolidaysPageModel
    {
        public int Year { get; set; }
        public List<HolidayRowModel> Holidays { get; set; } = new();
    }

    public class HolidayRowModel
    {
        public int Id { get; set; }
        public DateTime Date { get; set; }
        public string Name { get; set; } = "";
    }

    public class LeaveTypeRowModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public decimal DefaultDays { get; set; }
        public decimal UsedByAll { get; set; }
        public int RequestCount { get; set; }                       // requests of this type, any status
        public string WhoFor { get; set; } = "Employees";           // Philippine law eligibility
        // A type that has been filed or used is kept for the records.
        public bool CanDelete => RequestCount == 0 && UsedByAll == 0;
    }

    // ---------------- Request details (who sees it: owner, their Dept Head, HR) ----------------
    public class RequestDetailsModel
    {
        public int Id { get; set; }
        public string Kind { get; set; } = "Leave";
        public string Title { get; set; } = "";
        public string Icon { get; set; } = "calendar";
        public string When { get; set; } = "";
        public string Length { get; set; } = "";
        public string Reason { get; set; } = "";
        public string Status { get; set; } = "";
        public string Recommendation { get; set; } = "None";
        public DateTime FiledAt { get; set; }

        public string OwnerName { get; set; } = "";
        public string OwnerEmployeeId { get; set; } = "";
        public string OwnerDept { get; set; } = "";
        public string OwnerPosition { get; set; } = "";
        public string ReviewPath { get; set; } = "";               // "Ramon Aquino (Dept Head), then HR"

        public bool IsMine { get; set; }
        public bool CanEdit { get; set; }                           // owner + Returned
        public bool CanCancel { get; set; }                         // owner + still open
        public string? LatestRemark { get; set; }                   // last return/reject reason
        public string? LatestRemarkBy { get; set; }
        public string BackUrl { get; set; } = "/Preview/Index";
        public string BackLabel { get; set; } = "My Requests";
        public List<HistoryItemModel> History { get; set; } = new();

        // Medical certificate (only when the leave needs one).
        public string? DocumentType { get; set; }
        public string? DocumentIssued { get; set; }                 // "Cebu Doctors' Hospital · Dec 10, 2026"
        public string? DocumentReceived { get; set; }               // "Received by Jessa Mae · Dec 14" or null
        public bool CanMarkReceived { get; set; }                   // HR, not yet received
    }

    public class HistoryItemModel
    {
        public string Text { get; set; } = "";
        public string By { get; set; } = "";
        public DateTime At { get; set; }
        public string Tone { get; set; } = "neutral";               // dot colour: approved, rejected, returned, pending, neutral
    }
}
