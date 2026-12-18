using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// Stores 5 columns as dates without a time:
    /// user_account.DATE_REGISTERED, employee.EMP_HIRE_DATE and
    /// leave_request.LREQ_START_DATE / LREQ_END_DATE / LREQ_DATE_FILED.
    /// The time part is cleared first (so MySQL's strict mode doesn't stop the change),
    /// then the column type becomes "date". Event times (history, logs, messages,
    /// lockout, overtime and undertime) keep their time.
    /// </summary>
    public partial class DateOnlyColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE `user_account` SET `DATE_REGISTERED` = DATE(`DATE_REGISTERED`);");
            migrationBuilder.Sql("UPDATE `employee` SET `EMP_HIRE_DATE` = DATE(`EMP_HIRE_DATE`);");
            migrationBuilder.Sql(@"UPDATE `leave_request` SET
                `LREQ_START_DATE` = DATE(`LREQ_START_DATE`),
                `LREQ_END_DATE` = DATE(`LREQ_END_DATE`),
                `LREQ_DATE_FILED` = DATE(`LREQ_DATE_FILED`);");

            migrationBuilder.Sql("ALTER TABLE `user_account` MODIFY COLUMN `DATE_REGISTERED` date NOT NULL DEFAULT '0001-01-01';");
            migrationBuilder.Sql("ALTER TABLE `employee` MODIFY COLUMN `EMP_HIRE_DATE` date NOT NULL DEFAULT '0001-01-01';");
            migrationBuilder.Sql(@"ALTER TABLE `leave_request`
                MODIFY COLUMN `LREQ_START_DATE` date NOT NULL,
                MODIFY COLUMN `LREQ_END_DATE` date NOT NULL,
                MODIFY COLUMN `LREQ_DATE_FILED` date NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE `user_account` MODIFY COLUMN `DATE_REGISTERED` datetime(6) NOT NULL DEFAULT '0001-01-01 00:00:00.000000';");
            migrationBuilder.Sql("ALTER TABLE `employee` MODIFY COLUMN `EMP_HIRE_DATE` datetime(6) NOT NULL DEFAULT '0001-01-01 00:00:00.000000';");
            migrationBuilder.Sql(@"ALTER TABLE `leave_request`
                MODIFY COLUMN `LREQ_START_DATE` datetime(6) NOT NULL,
                MODIFY COLUMN `LREQ_END_DATE` datetime(6) NOT NULL,
                MODIFY COLUMN `LREQ_DATE_FILED` datetime(6) NOT NULL;");
        }
    }
}
