using Employee_Leave_and_Overtime_Management_System.Services.Rules;

namespace Shyft.Tests;

// Unit tests for the HR and System Administrator rules (Services/Rules/AdminRules.cs).
public class AdminRulesTests
{
    private static readonly string[] Types = { "Vacation Leave", "Sick Leave" };

    [Fact]
    public void A_new_unique_name_is_accepted()
    {
        Assert.Null(AdminRules.CheckName("Solo Parent Leave", Types, "leave type"));
    }

    [Theory]
    [InlineData("", "Enter a name for the leave type.")]
    [InlineData("   ", "Enter a name for the leave type.")]
    [InlineData("vacation leave", "Another leave type already has that name.")]   // ignores capitals
    public void Leave_type_names_are_required_and_unique(string name, string expected)
    {
        Assert.Equal(expected, AdminRules.CheckName(name, Types, "leave type"));
    }

    [Fact]
    public void Names_longer_than_100_characters_are_refused()
    {
        Assert.Equal("Department names can be up to 100 characters.", AdminRules.CheckName(new string('x', 101), Array.Empty<string>(), "department"));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(365, true)]
    [InlineData(366, false)]
    public void Default_days_are_between_1_and_365(int? days, bool ok)
    {
        Assert.Equal(ok, AdminRules.CheckDefaultDays(days) == null);
    }

    [Fact]
    public void Employees_on_the_old_default_get_the_new_default()
    {
        Assert.Equal(5, AdminRules.NewTotalAfterDefaultChange(oldDefault: 3, newDefault: 5, total: 3, used: 0));
    }

    [Fact]
    public void Credits_set_by_hand_are_kept()
    {
        Assert.Null(AdminRules.NewTotalAfterDefaultChange(oldDefault: 3, newDefault: 5, total: 4, used: 0));
    }

    [Fact]
    public void A_lower_default_never_goes_below_what_was_used()
    {
        Assert.Equal(4, AdminRules.NewTotalAfterDefaultChange(oldDefault: 15, newDefault: 2, total: 15, used: 4));
    }

    [Fact]
    public void Leave_type_in_use_cannot_be_deleted()
    {
        Assert.Equal("Vacation Leave can’t be deleted: 5 request(s) use it. It stays for the records.",
            AdminRules.CheckDeleteLeaveType("Vacation Leave", 5, false));
        Assert.Equal("Sick Leave can’t be deleted: some employees have already used it.",
            AdminRules.CheckDeleteLeaveType("Sick Leave", 0, true));
        Assert.Null(AdminRules.CheckDeleteLeaveType("Solo Parent Leave", 0, false));
    }

    [Fact]
    public void Department_with_people_cannot_be_deleted()
    {
        Assert.StartsWith("Finance can’t be deleted: 1 account(s) are still in it.", AdminRules.CheckDeleteDepartment("Finance", 1));
        Assert.Null(AdminRules.CheckDeleteDepartment("Marketing", 0));
    }

    [Theory]
    [InlineData("Employee", true, null)]
    [InlineData("HR", false, "Choose a department.")]
    [InlineData("Admin", false, null)]                 // the Admin needs no department
    [InlineData("DeptHead", true, "Choose Employee, HR Personnel or System Administrator.")]   // heads are assigned on Departments
    public void Roles_and_departments(string role, bool deptExists, string? expected)
    {
        Assert.Equal(expected, AdminRules.CheckRoleAndDept(role, deptExists));
    }

    [Theory]
    [InlineData(10, 4, true)]
    [InlineData(4, 4, true)]
    [InlineData(3, 4, false)]
    [InlineData(366, 0, false)]
    public void Credits_stay_between_used_and_365(decimal total, decimal used, bool ok)
    {
        Assert.Equal(ok, AdminRules.CheckCredits("Vacation Leave", total, used) == null);
    }
}
