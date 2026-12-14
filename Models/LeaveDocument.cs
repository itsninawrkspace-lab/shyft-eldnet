using System.ComponentModel.DataAnnotations;
using Employee_Leave_and_Overtime_Management_System.Models.Request;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // A supporting document for a leave (e.g. a medical certificate).
    // No file is uploaded: the employee says how they're sending it
    // (through email, or handing it to HR personally). An emailed one
    // notifies HR. HR marks it received before the leave can be approved.
    //   Required when the leave is at least LeaveTypes.DocumentAfterDays working days
    //   (Sick Leave: 3 days, Maternity Leave: always).
    public class LeaveDocument
    {
        public int Id { get; set; }

        public int LeaveRequestId { get; set; }                 // FK → LeaveRequests (one per leave)
        public LeaveRequest? LeaveRequest { get; set; }

        [Required]
        [StringLength(60)]
        public string DocumentType { get; set; } = "Medical certificate";

        // "Email" (sent to HR's email) or "Personal" (handed to HR in person).
        [Required]
        [StringLength(10)]
        public string SubmittedVia { get; set; } = DocumentSubmission.Personal;

        public DateTime SubmittedAt { get; set; } = DateTime.Now;   // when the employee said so

        public string? ReceivedById { get; set; }               // FK → AspNetUsers (the HR who received it)
        public ApplicationUser? ReceivedBy { get; set; }

        public DateTime? ReceivedAt { get; set; }               // null = HR hasn't received it yet
    }

    public static class DocumentSubmission
    {
        public const string Email = "Email";
        public const string Personal = "Personal";

        public static string? Clean(string? value) =>
            string.Equals(value, Email, StringComparison.OrdinalIgnoreCase) ? Email
            : string.Equals(value, Personal, StringComparison.OrdinalIgnoreCase) ? Personal
            : null;

        public static string Describe(string via) =>
            via == Email ? "Sent through email" : "Handed to HR personally";
    }
}
