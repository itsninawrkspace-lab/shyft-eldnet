using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // Yearly leave credits: how many days of a leave type an employee is
    // given for a year (starts at the leave type's DefaultDays; HR can adjust).
    public class LeaveCredit
    {
        public int Id { get; set; }

        [Required]
        public int EmployeeId { get; set; }

        [Required]
        public int LeaveTypeId { get; set; }

        [Range(2000, 2100)]
        public int Year { get; set; }

        [Range(0, 365)]
        public int Days { get; set; }

        public Employee? Employee { get; set; }
        public LeaveType? LeaveType { get; set; }

        // The remaining days for these credits (one balance per credit).
        public LeaveBalance? Balance { get; set; }
    }
}
