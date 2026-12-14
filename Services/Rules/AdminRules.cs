namespace Employee_Leave_and_Overtime_Management_System.Services.Rules
{
    // ------------------------------------------------------------------
    // HR and System Administrator rules: leave types, departments, roles.
    // No database here either; the caller passes in the counts it found.
    // Each method returns an error message, or null when the action is allowed.
    // Tests: Shyft.Tests/AdminRulesTests.cs
    // ------------------------------------------------------------------
    public static class AdminRules
    {
        public static readonly string[] AssignableRoles = { "Employee", "HR", "Admin" };

        /// <summary>A name for a leave type or department: required, ≤ 100 characters, unique.</summary>
        public static string? CheckName(string? name, IEnumerable<string> otherNames, string what)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) return what == "leave type" ? "Enter a name for the leave type." : "Enter a department name.";
            if (name.Length > 100) return what == "leave type" ? "Leave type names can be up to 100 characters." : "Department names can be up to 100 characters.";
            if (otherNames.Any(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)))
                return what == "leave type" ? "Another leave type already has that name." : "Another department already has that name.";
            return null;
        }

        /// <summary>Default yearly credits for a leave type: 1 to 365 days.</summary>
        public static string? CheckDefaultDays(decimal? days) =>
            days is null or < 1 or > 365 ? "Default yearly credits must be between 1 and 365 days."
            : days % 1 != 0 ? "Default yearly credits must be a whole number of days."
            : null;

        /// <summary>
        /// When HR changes a leave type's default, an employee still on the old
        /// default gets the new one (never below what they already used).
        /// Credits HR set by hand stay as they are. Returns the new total, or
        /// null when this employee's total should not change.
        /// </summary>
        public static decimal? NewTotalAfterDefaultChange(decimal oldDefault, decimal newDefault, decimal total, decimal used)
        {
            if (newDefault == oldDefault || total != oldDefault) return null;
            return Math.Max(newDefault, used);
        }

        /// <summary>A leave type stays while any request or used credit points to it (records keep it).</summary>
        public static string? CheckDeleteLeaveType(string name, int requestsFiled, bool anyoneUsedIt)
        {
            if (requestsFiled > 0) return $"{name} can’t be deleted: {requestsFiled} request(s) use it. It stays for the records.";
            if (anyoneUsedIt) return $"{name} can’t be deleted: some employees have already used it.";
            return null;
        }

        /// <summary>A department can be deleted only once nobody is in it (inactive accounts count).</summary>
        public static string? CheckDeleteDepartment(string name, int accounts) =>
            accounts > 0
                ? $"{name} can’t be deleted: {accounts} account(s) are still in it. Move them to another department with Change Role on User Accounts first."
                : null;

        /// <summary>Every role except the System Administrator belongs to a department.</summary>
        public static string? CheckRoleAndDept(string role, bool deptExists)
        {
            if (!AssignableRoles.Contains(role)) return "Choose Employee, HR Personnel or System Administrator.";
            if (role != "Admin" && !deptExists) return "Choose a department.";
            return null;
        }

        /// <summary>HR credits for one leave type: 0 to 365, and never below what was already used.</summary>
        public static string? CheckCredits(string typeName, decimal total, decimal used)
        {
            if (total < used || total > 365) return $"{typeName} must be between {used:0.#} (already used) and 365.";
            if (total % 1 != 0) return $"{typeName} must be a whole number of days.";
            return null;
        }
    }
}
