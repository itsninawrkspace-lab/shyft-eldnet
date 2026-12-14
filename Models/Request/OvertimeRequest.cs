
using System.ComponentModel.DataAnnotations;
using Employee_Leave_and_Overtime_Management_System.Models;


namespace Employee_Leave_and_Overtime_Management_System.Models.Request
{
    public class OvertimeRequest
    {
        public int Id { get; set; }

        // Foreign key
        [Required]
        public int EmployeeId { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime OvertimeDate { get; set; }

        [Required]
        public TimeSpan StartTime { get; set; }

        [Required]
        public TimeSpan EndTime { get; set; }

        [Range(0.5, 24)]
        public decimal Hours { get; set; }

        [Required]
        [StringLength(500)]
        public string Reason { get; set; } = string.Empty;

        // Foreign key → RequestStatuses (Pending, Pending HR Review, Approved, ...)
        [Required]
        public int StatusId { get; set; } = StatusIds.PendingHead;

        public RequestStatus? RequestStatus { get; set; }

        // The status name for the pages (not a column; it reads/writes StatusId).
        // In database queries compare StatusId, e.g. r.StatusId == StatusIds.Approved.
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public string Status
        {
            get => StatusIds.NameOf(StatusId);
            set => StatusId = StatusIds.IdOf(value);
        }

        public DateTime DateFiled { get; set; } = DateTime.Now;

        // Navigation property
        public Employee? Employee { get; set; }
    }
}
