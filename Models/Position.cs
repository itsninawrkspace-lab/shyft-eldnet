using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // Lookup table of job positions (Department Head, QA Tester, ...).
    // Employees.Position is a foreign key to Positions.Name, so every employee's
    // position must be a row here. A position typed for a new account is added
    // automatically (see the DbContext's SaveChanges).
    public class Position
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;
    }
}
