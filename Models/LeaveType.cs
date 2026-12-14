
using System.ComponentModel.DataAnnotations;
using Employee_Leave_and_Overtime_Management_System.Models.Request;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    public class LeaveType
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string LeaveName { get; set; } = string.Empty;

        [StringLength(250)]
        public string? Description { get; set; }

        // Whole days per year (e.g. 15; Maternity Leave 105)
        [Range(0, 365)]
        public int DefaultDays { get; set; }

        // Navigation properties
        public ICollection<LeaveRequest> LeaveRequests { get; set; }
            = new List<LeaveRequest>();

        public ICollection<LeaveCredit> LeaveCredits { get; set; }
            = new List<LeaveCredit>();
    }
}
