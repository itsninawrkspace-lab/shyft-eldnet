
using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    public class ActivityLog
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Action { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string Description { get; set; } = string.Empty;

        [StringLength(150)]
        public string PerformedBy { get; set; } = "Administrator";

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
