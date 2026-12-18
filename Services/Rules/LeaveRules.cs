using Employee_Leave_and_Overtime_Management_System.Models;

namespace Employee_Leave_and_Overtime_Management_System.Services.Rules
{
    // ------------------------------------------------------------------
    // Philippine leave rules, with no database and no web code.
    // Tests: Shyft.Tests/LeaveRulesTests.cs
    // ------------------------------------------------------------------
    public static class LeaveRules
    {
        // Leave days (SRS LEAVE-3, BR-16): calendar days from "from" to "to",
        // both included. Weekends and holidays count. Fri → Mon is 4 days.
        public static int LeaveDays(DateTime from, DateTime to) =>
            to.Date < from.Date ? 0 : (to.Date - from.Date).Days + 1;

        // Working days from "from" to "to" (both included): Saturdays,
        // Sundays and holidays don't count. Fri → Mon is 2 days.
        public static int WorkingDays(DateTime from, DateTime to, ISet<DateTime> holidays)
        {
            var days = 0;
            for (var d = from.Date; d <= to.Date; d = d.AddDays(1))
            {
                if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
                if (holidays.Contains(d)) continue;
                days++;
            }
            return days;
        }

        // Can this employee file this leave type? Returns why not, or null if yes.
        //   Maternity Leave (RA 11210)    female employees
        //   Paternity Leave (RA 8187)     married male employees
        //   Solo Parent Leave (RA 8972)   solo parents
        public static string? WhyNotEligible(string leaveName, string? eligibleSex, bool marriedOnly, bool soloParentOnly,
                                             string? sex, int? civilStatusId, bool isSoloParent)
        {
            if (eligibleSex != null && !string.Equals(eligibleSex, sex, StringComparison.OrdinalIgnoreCase))
                return sex == null
                    ? $"{leaveName} needs your sex on file. Ask the System Administrator to update your account."
                    : $"{leaveName} is only for {eligibleSex.ToLowerInvariant()} employees.";

            if (marriedOnly && civilStatusId != CivilStatusIds.Married)
                return $"{leaveName} is only for married employees.";

            if (soloParentOnly && !isSoloParent)
                return $"{leaveName} is only for employees registered as solo parents.";

            return null;
        }

        public static string? WhyNotEligible(LeaveType type, Employee employee) =>
            WhyNotEligible(type.LeaveName, type.EligibleSex, type.MarriedOnly, type.SoloParentOnly,
                           employee.Sex, employee.CivilStatusId, employee.IsSoloParent);

        public static bool IsEligible(LeaveType type, Employee employee) => WhyNotEligible(type, employee) == null;

        // Who the leave type is for, in a few words ("Married male employees").
        public static string WhoFor(LeaveType type)
        {
            if (type.SoloParentOnly) return "Solo parents";
            var who = type.EligibleSex == null ? "employees" : $"{type.EligibleSex.ToLowerInvariant()} employees";
            if (type.MarriedOnly) who = "married " + who;
            return char.ToUpper(who[0]) + who[1..];
        }
    }
}
