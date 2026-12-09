
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Employee_Leave_and_Overtime_Management_System.ViewModels
{
    public class PendingUserViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string AccountStatus { get; set; } = string.Empty;
    }

    public class AdminApprovalViewModel
    {
        [Required]
        public string UserId { get; set; } = string.Empty;

        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please select a role.")]
        public string SelectedRole { get; set; } = "Employee";

        public int? DepartmentId { get; set; }

        public ICollection<SelectListItem> Departments { get; set; }
            = new List<SelectListItem>();
    }
}
