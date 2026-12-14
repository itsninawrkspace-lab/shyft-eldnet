
using System.ComponentModel.DataAnnotations;
using Employee_Leave_and_Overtime_Management_System.Models;


namespace Employee_Leave_and_Overtime_Management_System.Models.Request
{
    public class LeaveRequest
    {
        public int Id { get; set; }

        // Foreign keys
        [Required]
        public int EmployeeId { get; set; }

        [Required]
        public int LeaveTypeId { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime StartDate { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; }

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

        // Navigation properties
        public Employee? Employee { get; set; }

        public LeaveType? LeaveType { get; set; }
    }
}
