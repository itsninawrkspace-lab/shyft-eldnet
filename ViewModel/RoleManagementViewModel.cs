
namespace Employee_Leave_and_Overtime_Management_System.ViewModels
{
    public class RoleManagementViewModel
    {
        public int TotalRoles { get; set; }

        public int TotalAssignedAccounts { get; set; }

        public List<RoleItemViewModel> Roles { get; set; } = new();
    }

    public class RoleItemViewModel
    {
        public string RoleName { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public int AssignedUsers { get; set; }
    }
}
