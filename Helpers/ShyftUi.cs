using Employee_Leave_and_Overtime_Management_System.Controllers;

namespace Employee_Leave_and_Overtime_Management_System.Helpers
{
    // Small display rules shared by every shyft. page, copied from the prototype.
    public static class ShyftUi
    {
        public static string RoleLabel(string role) => role switch
        {
            "DeptHead" => "Department Head",
            "HR" => "HR Personnel",
            "Admin" => "System Administrator",
            _ => "Employee"
        };

        // Full status as people read it (the database keeps a short form).
        public static string FullStatus(string status) => status switch
        {
            LeaveStatus.PendingHead => "Pending Dept Head Review",
            LeaveStatus.Returned => "Returned for Revision",
            _ => status
        };

        // "Pending HR Review" -> "Pending", "Returned for Revision" -> "Returned"
        public static string ShortStatus(string status)
        {
            var full = FullStatus(status);
            if (full.StartsWith("Pending")) return "Pending";
            if (full.StartsWith("Returned")) return "Returned";
            return full;
        }

        public static string BadgeClass(string? label) => label switch
        {
            "Approved" or "Active" => "badge-approved",
            "Rejected" or "Recommend Rejection" or "Not Recommended" => "badge-rejected",
            "Pending" or "Needs head" or "Waiting" or "Sign-up" or "Check email" => "badge-pending",
            "Returned" => "badge-returned",
            "Recommended" or "Recommend Approval" => "badge-recommended",
            _ => "badge-neutral"
        };

        // "3m ago", "1h ago", "Yesterday", then the date ("Oct 28").
        public static string When(DateTime when) =>
            (DateTime.Now - when).TotalDays < 2 ? Ago(when) : when.ToString("MMM d");

        public static string Ago(DateTime when)
        {
            var s = Math.Max(0, (DateTime.Now - when).TotalSeconds);
            if (s < 60) return "Just now";
            if (s < 3600) return $"{(int)(s / 60)}m ago";
            if (s < 86400) return $"{(int)(s / 3600)}h ago";
            if (s < 172800) return "Yesterday";
            return $"{(int)(s / 86400)} days ago";
        }

        public static string Plural(decimal n, string word) => $"{n:0.#} {word}{(n == 1 ? "" : "s")}";

        public static string Greeting()
        {
            var h = DateTime.Now.Hour;
            return h < 12 ? "Good morning" : h < 18 ? "Good afternoon" : "Good evening";
        }
    }
}
