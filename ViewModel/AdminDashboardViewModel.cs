
namespace Employee_Leave_and_Overtime_Management_System.ViewModels
{
    public class AdminDashboardViewModel
    {
        public int TotalAccounts { get; set; }
        public int ActiveAccounts { get; set; }
        public int TotalDepartments { get; set; }
        public int DepartmentsWithoutHead { get; set; }
        public int PendingRegistrations { get; set; }

        public List<AdminRecentAccountViewModel> RecentAccounts { get; set; }
            = new List<AdminRecentAccountViewModel>();
    }

    public class AdminRecentAccountViewModel
    {
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string Change { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }
}
