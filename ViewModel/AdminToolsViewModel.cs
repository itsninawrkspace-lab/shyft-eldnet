
namespace Employee_Leave_and_Overtime_Management_System.ViewModels
{
    public class SystemSettingsViewModel
    {
        public string SystemName { get; set; } = "Shyft.";

        public int LeaveYear { get; set; } = DateTime.Now.Year;

        public int ReminderDays { get; set; } = 3;

        public bool AllowNewRegistrations { get; set; } = true;
    }

    public class AdminReportsViewModel
    {
        public int TotalAccounts { get; set; }
        public int ActiveAccounts { get; set; }
        public int PendingAccounts { get; set; }

        public int TotalEmployees { get; set; }
        public int TotalDepartments { get; set; }

        public int TotalLeaveRequests { get; set; }
        public int TotalOvertimeRequests { get; set; }
        public int TotalUnderTimeRequests { get; set; }
    }
}
