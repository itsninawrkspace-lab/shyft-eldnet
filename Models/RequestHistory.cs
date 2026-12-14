using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // One step in a request's life: filed, recommended, approved, returned ...
    // This is the official history of every leave, overtime and undertime request
    // (it replaces reading the "[leave#5]" tags in the Activity Log).
    //
    //   RequestType + RequestId  which request (Leave / Overtime / Undertime and its Id)
    //   StatusId                 the request's status after this step   (FK → RequestStatuses)
    //   ActedById                who did it                              (FK → AspNetUsers, null = the system)
    //   ReasonId                 the picked reason, when rejected/returned (FK → DecisionReasons)
    public class RequestHistory
    {
        public int Id { get; set; }

        [Required]
        [StringLength(10)]
        public string RequestType { get; set; } = "Leave";

        public int RequestId { get; set; }

        // Submitted, Resubmitted, Recommended, Not Recommended, Sent to HR,
        // Approved, Rejected, Returned, Cancelled
        [Required]
        [StringLength(30)]
        public string Action { get; set; } = string.Empty;

        public int StatusId { get; set; }
        public RequestStatus? Status { get; set; }

        public string? ActedById { get; set; }
        public ApplicationUser? ActedBy { get; set; }

        public int? ReasonId { get; set; }
        public DecisionReason? Reason { get; set; }

        [StringLength(500)]
        public string? Remarks { get; set; }

        public DateTime ActedAt { get; set; } = DateTime.Now;
    }
}
