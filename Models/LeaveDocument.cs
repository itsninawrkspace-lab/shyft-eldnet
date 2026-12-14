using System.ComponentModel.DataAnnotations;
using Employee_Leave_and_Overtime_Management_System.Models.Request;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // A supporting document for a leave (e.g. a medical certificate).
    // No file is uploaded: the employee gives its details when filing and hands
    // the paper to HR; HR marks it received before the leave can be approved.
    //   Required when the leave is at least LeaveTypes.DocumentAfterDays working days
    //   (Sick Leave: 3 days, Maternity Leave: always).
    public class LeaveDocument
    {
        public int Id { get; set; }

        public int LeaveRequestId { get; set; }                 // FK → LeaveRequests (one per leave)
        public LeaveRequest? LeaveRequest { get; set; }

        [Required]
        [StringLength(60)]
        public string DocumentType { get; set; } = "Medical certificate";

        [Required]
        [StringLength(100)]
        public string IssuedBy { get; set; } = string.Empty;    // clinic / doctor

        public DateTime IssuedOn { get; set; }

        public string? ReceivedById { get; set; }               // FK → AspNetUsers (the HR who received it)
        public ApplicationUser? ReceivedBy { get; set; }

        public DateTime? ReceivedAt { get; set; }               // null = not handed in yet
    }
}
