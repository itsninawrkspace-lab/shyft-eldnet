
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

        // ---------- Who may file it (Philippine law) ----------
        // "Female" (Maternity), "Male" (Paternity) or null (anyone).
        [StringLength(6)]
        public string? EligibleSex { get; set; }

        // Paternity Leave: married employees only.
        public bool MarriedOnly { get; set; }

        // Solo Parent Leave: employees marked as solo parents only.
        public bool SoloParentOnly { get; set; }

        // A supporting document (e.g. medical certificate) is needed when the
        // leave is this many working days or longer. Null = never.
        [Range(1, 365)]
        public int? DocumentAfterDays { get; set; }

        // What that document is: "Medical certificate" (Sick, Maternity),
        // "Child's birth certificate" (Paternity).
        [StringLength(60)]
        public string? DocumentName { get; set; }

        // Navigation properties
        public ICollection<LeaveRequest> LeaveRequests { get; set; }
            = new List<LeaveRequest>();

        public ICollection<LeaveCredit> LeaveCredits { get; set; }
            = new List<LeaveCredit>();
    }
}
