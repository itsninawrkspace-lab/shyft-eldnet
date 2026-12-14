using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // Remaining days of one LeaveCredit. Goes down when HR approves leave
    // (days used = LeaveCredit.Days - RemainingDays).
    public class LeaveBalance
    {
        public int Id { get; set; }

        // Foreign key → LeaveCredits (one balance per credit)
        [Required]
        public int LeaveCreditId { get; set; }

        [Range(0, 365)]
        public int RemainingDays { get; set; }

        public LeaveCredit? LeaveCredit { get; set; }
    }
}
