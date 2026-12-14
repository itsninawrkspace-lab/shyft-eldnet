using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // Lookup table: the reason picked when a request is rejected or returned
    // (Coverage conflict, Not enough leave credits, ...). RequestHistory.ReasonId → Id.
    public class DecisionReason
    {
        public int Id { get; set; }

        [Required]
        [StringLength(60)]
        public string Name { get; set; } = string.Empty;
    }
}
