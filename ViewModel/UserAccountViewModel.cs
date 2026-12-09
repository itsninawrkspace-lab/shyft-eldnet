
namespace Employee_Leave_and_Overtime_Management_System.ViewModels
{
    public class UserAccountViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string EmployeeNumber { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = "Unassigned";
        public string Department { get; set; } = "Not assigned";
        public string AccountStatus { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }
}
