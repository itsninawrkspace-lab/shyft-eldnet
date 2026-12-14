using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // Lookup table for the status of a request (leave, overtime, undertime).
    // The request tables keep only StatusId (FK → RequestStatuses.Id).
    public class RequestStatus
    {
        public int Id { get; set; }

        [Required]
        [StringLength(30)]
        public string Name { get; set; } = string.Empty;
    }

    // The fixed ids of the rows in RequestStatuses (seeded by the migration).
    public static class StatusIds
    {
        public const int PendingHead = 1;   // "Pending"            waiting for the Department Head
        public const int PendingHR = 2;     // "Pending HR Review"  waiting for HR
        public const int Approved = 3;
        public const int Rejected = 4;
        public const int Returned = 5;
        public const int Cancelled = 6;

        public static readonly int[] Open = { PendingHead, PendingHR, Returned };

        public static string NameOf(int id) => id switch
        {
            PendingHead => "Pending",
            PendingHR => "Pending HR Review",
            Approved => "Approved",
            Rejected => "Rejected",
            Returned => "Returned",
            Cancelled => "Cancelled",
            _ => "Pending"
        };

        public static int IdOf(string? name) => name switch
        {
            "Pending HR Review" => PendingHR,
            "Approved" => Approved,
            "Rejected" => Rejected,
            "Returned" => Returned,
            "Cancelled" => Cancelled,
            _ => PendingHead
        };
    }
}
