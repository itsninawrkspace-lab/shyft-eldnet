using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // Lookup table for an account's status. AspNetUsers keeps only
    // AccountStatusId (FK → AccountStatuses.Id).
    public class AccountStatus
    {
        public int Id { get; set; }

        [Required]
        [StringLength(20)]
        public string Name { get; set; } = string.Empty;
    }

    // The fixed ids of the rows in AccountStatuses (seeded by the migration).
    public static class AccountStatusIds
    {
        public const int Pending = 1;
        public const int Approved = 2;
        public const int Declined = 3;

        public static string NameOf(int id) => id switch
        {
            Pending => "Pending",
            Declined => "Declined",
            _ => "Approved"
        };

        public static int IdOf(string? name) => name switch
        {
            "Pending" => Pending,
            "Declined" => Declined,
            _ => Approved
        };
    }
}
