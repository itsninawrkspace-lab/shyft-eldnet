using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.ViewModel
{
    // What the "Request Time Off" form sends back to the server.
    public class LeaveRequestFormViewModel
    {
        [Required(ErrorMessage = "Choose a leave type.")]
        [Display(Name = "Leave type")]
        public int? LeaveTypeId { get; set; }

        [Required(ErrorMessage = "Choose the start date.")]
        [DataType(DataType.Date)]
        [Display(Name = "From")]
        public DateTime? StartDate { get; set; }

        [Required(ErrorMessage = "Choose the end date.")]
        [DataType(DataType.Date)]
        [Display(Name = "To")]
        public DateTime? EndDate { get; set; }

        [Required(ErrorMessage = "Add a short reason.")]
        [StringLength(500, ErrorMessage = "Keep the reason under 500 characters.")]
        public string Reason { get; set; } = string.Empty;

        // Set when revising a Returned request (posted back as a hidden field).
        public int? EditId { get; set; }

        // Supporting document (medical certificate), when the leave type needs one.
        [StringLength(100)]
        [Display(Name = "Issued by (clinic or doctor)")]
        public string? DocIssuedBy { get; set; }

        [DataType(DataType.Date)]
        [Display(Name = "Date issued")]
        public DateTime? DocIssuedOn { get; set; }

        public bool DocWillSubmit { get; set; }

        // Filled by the controller for display only (not posted back).
        public List<LeaveTypeOption> LeaveTypes { get; set; } = new();
        public string RouteNote { get; set; } = string.Empty;

        // Holidays ("yyyy-MM-dd") so the form can show working days as you pick dates.
        public List<string> Holidays { get; set; } = new();

        // Leave types hidden because the employee isn't eligible (e.g. Paternity Leave).
        public int HiddenTypes { get; set; }
        public string? ReturnNote { get; set; }     // "Ramon Aquino: Please add the project name"
    }

    public class LeaveTypeOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal DaysLeft { get; set; }
        public int? DocumentAfterDays { get; set; }   // a medical certificate is needed from this many days
    }

    // What the Overtime and Undertime forms send back to the server.
    // Overtime:  StartTime = start, EndTime = end.
    // Undertime: StartTime = when you leave work, EndTime = your usual end of shift.
    public class TimeRequestFormViewModel
    {
        public string Kind { get; set; } = "Overtime";     // Overtime | Undertime

        [DataType(DataType.Date)]
        public DateTime? Date { get; set; }

        public TimeSpan? StartTime { get; set; }
        public TimeSpan? EndTime { get; set; }

        [StringLength(500, ErrorMessage = "Keep the reason under 500 characters.")]
        public string Reason { get; set; } = string.Empty;

        // Set when revising a Returned request.
        public int? EditId { get; set; }

        // Display only.
        public string RouteNote { get; set; } = string.Empty;
        public string? ReturnNote { get; set; }
        public bool IsOvertime => Kind == "Overtime";
        public string StartLabel => IsOvertime ? "Start time" : "Leave work at";
        public string EndLabel => IsOvertime ? "End time" : "Usual end of shift";
    }

    // One row on the "My Requests" page (leave, overtime and undertime).
    public class LeaveRequestListItem
    {
        public int Id { get; set; }
        public string Kind { get; set; } = "Leave";               // Leave | Overtime | Undertime
        public string? WhenText { get; set; }                      // set for overtime/undertime
        public string? LengthText { get; set; }                    // "3 hrs"
        public string LeaveType { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int Days { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime DateFiled { get; set; }
    }
}
