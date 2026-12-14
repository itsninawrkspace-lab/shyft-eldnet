using System.ComponentModel.DataAnnotations;

namespace Employee_Leave_and_Overtime_Management_System.Models
{
    // Lookup table: Single, Married, Widowed, Separated.
    // Employees.CivilStatusId → Id. Paternity Leave needs Married.
    public class CivilStatus
    {
        public int Id { get; set; }

        [Required]
        [StringLength(20)]
        public string Name { get; set; } = string.Empty;
    }

    public static class CivilStatusIds
    {
        public const int Single = 1;
        public const int Married = 2;
        public const int Widowed = 3;
        public const int Separated = 4;

        public static readonly (int Id, string Name)[] All =
        {
            (Single, "Single"), (Married, "Married"), (Widowed, "Widowed"), (Separated, "Separated")
        };
    }

    // The two values allowed in Employees.Sex and LeaveTypes.EligibleSex.
    public static class Sexes
    {
        public const string Female = "Female";
        public const string Male = "Male";

        public static string? Clean(string? value) =>
            string.Equals(value, Female, StringComparison.OrdinalIgnoreCase) ? Female
            : string.Equals(value, Male, StringComparison.OrdinalIgnoreCase) ? Male
            : null;
    }
}
