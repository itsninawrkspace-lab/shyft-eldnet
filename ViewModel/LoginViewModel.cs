
using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.ViewModels
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Enter your Employee ID.")]
        [StringLength(20, ErrorMessage = "Employee ID can be up to 20 characters.")]
        public string LoginIdentifier { get; set; } = string.Empty;

        [Required(ErrorMessage = "Enter your password.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool RememberMe { get; set; }
    }
}
