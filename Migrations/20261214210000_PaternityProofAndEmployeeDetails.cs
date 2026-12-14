using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    ///  1. LeaveTypes.DocumentName: what the supporting document is.
    ///     Sick / Maternity: Medical certificate. Paternity: Child's birth certificate (always needed).
    ///  2. Fills in the existing employees' details for leave eligibility:
    ///     everyone is Female; civil status Single / Married (and one in four a solo parent)
    ///     for those without one. The Admin can change them in Edit Details.
    /// </summary>
    public partial class PaternityProofAndEmployeeDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DocumentName",
                table: "LeaveTypes",
                type: "varchar(60)",
                maxLength: 60,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.Sql("UPDATE `LeaveTypes` SET `DocumentName` = 'Medical certificate' WHERE `LeaveName` IN ('Sick Leave', 'Maternity Leave');");
            migrationBuilder.Sql("UPDATE `LeaveTypes` SET `DocumentName` = 'Child''s birth certificate', `DocumentAfterDays` = 1 WHERE `LeaveName` = 'Paternity Leave';");

            // Existing employees: all female; civil status decided for those without one.
            migrationBuilder.Sql("UPDATE `Employees` SET `Sex` = 'Female';");
            migrationBuilder.Sql(
                "UPDATE `Employees` SET " +
                "`CivilStatusId` = CASE MOD(`Id`, 4) WHEN 0 THEN 2 WHEN 2 THEN 2 ELSE 1 END, " +
                "`IsSoloParent` = CASE MOD(`Id`, 4) WHEN 3 THEN 1 ELSE 0 END " +
                "WHERE `CivilStatusId` IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "DocumentName", table: "LeaveTypes");
            migrationBuilder.Sql("UPDATE `LeaveTypes` SET `DocumentAfterDays` = NULL WHERE `LeaveName` = 'Paternity Leave';");
        }
    }
}
