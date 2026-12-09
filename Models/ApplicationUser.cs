
using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? EmployeeNumber { get; set; }

        public bool IsActive { get; set; } = true;

        [Required]
        [MaxLength(20)]
        public string AccountStatus { get; set; } = "Approved";
    }
}
