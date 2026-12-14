using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // A non-working day managed by HR. Leave days skip weekends and these dates.
    public class Holiday
    {
        public int Id { get; set; }

        public DateTime Date { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;
    }
}
