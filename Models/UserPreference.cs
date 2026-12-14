using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // Small per-user values, e.g. when the user last opened Notifications
    // ("NotificationsReadAt") or that they still use the default password
    // ("DefaultPassword"). One row per user and name.
    public class UserPreference
    {
        public int Id { get; set; }

        // Foreign key → AspNetUsers
        [Required]
        public string UserId { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string Name { get; set; } = string.Empty;

        [StringLength(100)]
        public string Value { get; set; } = string.Empty;

        public ApplicationUser? User { get; set; }

        public const string NotificationsReadAt = "NotificationsReadAt";
        public const string DefaultPassword = "DefaultPassword";
        public const string ReadPrefix = "Read:";   // "Read:<key>" = one notification opened
    }
}
