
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

        // FK → AccountStatuses.Id (1 Pending, 2 Approved, 3 Declined).
        public int AccountStatusId { get; set; } = AccountStatusIds.Approved;
        public global::Employee_Leave_and_Overtime_Management_System.Models.AccountStatus? AccountStatusRef { get; set; }

        // The status name, for code that reads or sets it by name.
        // Not a column: only AccountStatusId is stored. In database queries
        // compare AccountStatusId (e.g. u.AccountStatusId == AccountStatusIds.Pending).
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public string AccountStatus
        {
            get => AccountStatusIds.NameOf(AccountStatusId);
            set => AccountStatusId = AccountStatusIds.IdOf(value);
        }
    }
}
