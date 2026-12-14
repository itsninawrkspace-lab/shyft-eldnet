using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// Prexel Karl is male (married), so he is the employee who can file Paternity Leave.
    /// Matched by name so it works on every groupmate's database.
    /// </summary>
    public partial class PrexelMale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE `Employees` SET `Sex` = 'Male', `CivilStatusId` = 2, `IsSoloParent` = 0 " +
                "WHERE `FirstName` = 'Prexel' AND `LastName` = 'Karl';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE `Employees` SET `Sex` = 'Female' WHERE `FirstName` = 'Prexel' AND `LastName` = 'Karl';");
        }
    }
}
