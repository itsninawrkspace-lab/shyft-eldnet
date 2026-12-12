namespace Employee_Leave_and_Overtime_Management_System.ViewModel
{
    // ------------------------------------------------------------------
    // View models for the shyft. dark dashboards (all four roles).
    // The preview fills them with sample data; later the real controllers
    // fill the same classes from the database, so the views never change.
    // ------------------------------------------------------------------

    // Sidebar + top bar. Put in ViewData["Shell"].
    public class ShellModel
    {
        public string UserName { get; set; } = "";
        public string Role { get; set; } = "Employee";   // Employee | DeptHead | HR | Admin
        public string RoleLabel { get; set; } = "Employee";
        public string? DeptName { get; set; }
        public string ActivePage { get; set; } = "dashboard";
        public int UnreadNotifications { get; set; }
        public Dictionary<string, int> MenuCounts { get; set; } = new();

        // Front-end preview only: menu links point to /Preview/... pages.
        public bool Preview { get; set; }

        public string FirstName => UserName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        public string Initials => string.Concat(UserName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(p => char.ToUpperInvariant(p[0])));
    }

    // One request in a list or table.
    public class RequestRowModel
    {
        // Leave | Overtime | Undertime (the real pages need it: each kind has its own table and ids).
        public string Kind { get; set; } = "Leave";
        public int Id { get; set; }
        public string OwnerName { get; set; } = "";
        public string OwnerDept { get; set; } = "";
        public string Title { get; set; } = "";        // "Vacation Leave", "Overtime"...
        public string When { get; set; } = "";         // "Dec 14 – Dec 16, 2026"
        public string Length { get; set; } = "";       // "3 days", "2 hrs"
        public string Icon { get; set; } = "calendar";
        public string Status { get; set; } = "";       // full status
        public string Reason { get; set; } = "";
        public string Recommendation { get; set; } = "None";
        public bool IsMine { get; set; }
        public string? DeductNote { get; set; }        // shown in the HR approve dialog

        public string OwnerInitials => string.Concat(OwnerName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(p => char.ToUpperInvariant(p[0])));
    }

    // The 7-day strip + "who's out" list.
    public class WeekLeaveModel
    {
        public string Label { get; set; } = "On leave this week";
        public List<WeekDayModel> Days { get; set; } = new();
        public List<PersonOnLeaveModel> People { get; set; } = new();
    }

    public class WeekDayModel
    {
        public DateTime Date { get; set; }
        public int Out { get; set; }
        public bool IsToday { get; set; }
    }

    public class PersonOnLeaveModel
    {
        public string Name { get; set; } = "";
        public string Position { get; set; } = "";
        public string Title { get; set; } = "";
        public string When { get; set; } = "";         // "Day 2 of 2", "From Dec 12"

        public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(p => char.ToUpperInvariant(p[0])));
    }

    // A line in "Recent Activity" / "Recent Account Changes" / "Activity Log".
    public class ActivityModel
    {
        public string Actor { get; set; } = "";
        public string RoleLabel { get; set; } = "";
        public string Text { get; set; } = "";
        public string Ago { get; set; } = "";
        public string? Status { get; set; }
    }

    public class BalanceLineModel
    {
        public string Name { get; set; } = "";
        public decimal Left { get; set; }
        public decimal Total { get; set; }
    }

    // ---------------- One model per dashboard ----------------

    public class EmployeeDashModel
    {
        public int Pending { get; set; }
        public int Returned { get; set; }
        public decimal DaysLeft { get; set; }
        public decimal DaysTotal { get; set; }
        public int PercentLeft => DaysTotal > 0 ? (int)Math.Round(DaysLeft / DaysTotal * 100) : 0;
        public List<RequestRowModel> Recent { get; set; } = new();
        public WeekLeaveModel Week { get; set; } = new();
        public List<BalanceLineModel> Balances { get; set; } = new();
    }

    public class DeptHeadDashModel
    {
        public string DeptName { get; set; } = "";
        public int Employees { get; set; }
        public int OnLeaveToday { get; set; }
        public int ReviewedCount { get; set; }
        public List<RequestRowModel> Queue { get; set; } = new();          // all waiting
        public List<RequestRowModel> RecentReviewed { get; set; } = new();
        public WeekLeaveModel Week { get; set; } = new();
    }

    public class HrDashModel
    {
        public int TotalEmployees { get; set; }
        public int OnLeaveToday { get; set; }
        public int PendingHr { get; set; }
        public int ApprovedThisMonth { get; set; }
        public List<RequestRowModel> Queue { get; set; } = new();           // first 4
        public List<ActivityModel> Activity { get; set; } = new();
        public WeekLeaveModel Week { get; set; } = new();
    }

    public class AdminDashModel
    {
        public int TotalAccounts { get; set; }
        public int ActiveAccounts { get; set; }
        public int Departments { get; set; }
        public List<string> DepartmentsWithoutHead { get; set; } = new();
        public int PendingRegistrations { get; set; }
        public List<RegistrationRowModel> Registrations { get; set; } = new();   // newest few
        public List<DeptOverviewModel> DepartmentList { get; set; } = new();
        public List<ActivityModel> AccountChanges { get; set; } = new();
        public List<ActivityModel> Logs { get; set; } = new();
    }
}
