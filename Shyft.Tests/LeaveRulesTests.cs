using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Services.Rules;

namespace Shyft.Tests;

// Unit tests for working days and Philippine leave eligibility (Services/Rules/LeaveRules.cs).
public class LeaveRulesTests
{
    private static readonly HashSet<DateTime> NoHolidays = new();

    // ---------------- Leave days (calendar days, SRS LEAVE-3) ----------------

    [Fact]
    public void LeaveDays_counts_every_calendar_day()
    {
        // Fri Dec 11 → Mon Dec 14, 2026 = 4 days, the weekend included
        Assert.Equal(4, LeaveRules.LeaveDays(new DateTime(2026, 12, 11), new DateTime(2026, 12, 14)));
    }

    [Fact]
    public void LeaveDays_is_one_for_a_single_day_and_zero_when_reversed()
    {
        Assert.Equal(1, LeaveRules.LeaveDays(new DateTime(2026, 12, 21), new DateTime(2026, 12, 21)));
        Assert.Equal(0, LeaveRules.LeaveDays(new DateTime(2026, 12, 22), new DateTime(2026, 12, 21)));
    }

    // ---------------- Working days ----------------

    [Fact]
    public void WorkingDays_skips_the_weekend()
    {
        // Fri Dec 11 → Mon Dec 14, 2026 = Fri + Mon
        Assert.Equal(2, LeaveRules.WorkingDays(new DateTime(2026, 12, 11), new DateTime(2026, 12, 14), NoHolidays));
    }

    [Fact]
    public void WorkingDays_skips_holidays()
    {
        var holidays = new HashSet<DateTime> { new DateTime(2026, 12, 24), new DateTime(2026, 12, 25) };
        // Mon Dec 21 → Fri Dec 25 = 5 weekdays − 2 holidays
        Assert.Equal(3, LeaveRules.WorkingDays(new DateTime(2026, 12, 21), new DateTime(2026, 12, 25), holidays));
    }

    [Fact]
    public void WorkingDays_is_zero_for_a_weekend_only_leave()
    {
        Assert.Equal(0, LeaveRules.WorkingDays(new DateTime(2026, 12, 12), new DateTime(2026, 12, 13), NoHolidays));
    }

    // ---------------- Eligibility ----------------

    [Theory]
    [InlineData("Female", true)]
    [InlineData("Male", false)]
    [InlineData(null, false)]
    public void Maternity_is_for_female_employees(string? sex, bool eligible)
    {
        var why = LeaveRules.WhyNotEligible("Maternity Leave", "Female", false, false, sex, CivilStatusIds.Single, false);
        Assert.Equal(eligible, why == null);
    }

    [Theory]
    [InlineData("Male", CivilStatusIds.Married, true)]
    [InlineData("Male", CivilStatusIds.Single, false)]
    [InlineData("Female", CivilStatusIds.Married, false)]
    public void Paternity_is_for_married_male_employees(string sex, int civilStatus, bool eligible)
    {
        var why = LeaveRules.WhyNotEligible("Paternity Leave", "Male", true, false, sex, civilStatus, false);
        Assert.Equal(eligible, why == null);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Solo_parent_leave_needs_a_solo_parent(bool soloParent, bool eligible)
    {
        var why = LeaveRules.WhyNotEligible("Solo Parent Leave", null, false, true, "Female", CivilStatusIds.Single, soloParent);
        Assert.Equal(eligible, why == null);
    }

    [Fact]
    public void Service_incentive_leave_is_for_everyone()
    {
        Assert.Null(LeaveRules.WhyNotEligible("Service Incentive Leave", null, false, false, "Male", CivilStatusIds.Single, false));
    }
}
