
using System.ComponentModel.DataAnnotations;
using Employee_Leave_and_Overtime_Management_System.Models.Request;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    public class Employee
    {
        public int Id { get; set; }

        // Link to the user's Identity account
        public string? ApplicationUserId { get; set; }
        public ApplicationUser? ApplicationUser { get; set; }

        [Required]
        [StringLength(50)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string LastName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(100)]
        public string Email { get; set; } = string.Empty;

        [StringLength(20)]
        public string? PhoneNumber { get; set; }

        [StringLength(100)]
        public string? Position { get; set; }

        public DateTime HireDate { get; set; }

        // Foreign key
        public int DepartmentId { get; set; }

        // Navigation property
        public Department? Department { get; set; }

        // For leave eligibility (Maternity, Paternity, Solo Parent).
        [StringLength(6)]
        public string? Sex { get; set; }                 // "Female" / "Male"

        public int? CivilStatusId { get; set; }          // FK → CivilStatuses
        public CivilStatus? CivilStatus { get; set; }

        public bool IsSoloParent { get; set; }

        public ICollection<LeaveCredit> LeaveCredits { get; set; }
            = new List<LeaveCredit>();

        public ICollection<LeaveRequest> LeaveRequests { get; set; }
            = new List<LeaveRequest>();

        public ICollection<OvertimeRequest> OvertimeRequests { get; set; }
            = new List<OvertimeRequest>();

        public ICollection<UnderTimeRequest> UnderTimeRequests { get; set; }
            = new List<UnderTimeRequest>();
    }
}
