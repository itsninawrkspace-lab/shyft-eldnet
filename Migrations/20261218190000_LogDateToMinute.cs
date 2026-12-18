using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// activity_log.LOG_DATE keeps the date, hour and minute: existing times get
    /// :00 seconds and the column drops its fractions of a second (datetime(6) -> datetime).
    /// New logs are saved the same way (see the converter in the DbContext).
    /// </summary>
    public partial class LogDateToMinute : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE `activity_log` SET `LOG_DATE` = DATE_FORMAT(`LOG_DATE`, '%Y-%m-%d %H:%i:00');");
            migrationBuilder.Sql("ALTER TABLE `activity_log` MODIFY COLUMN `LOG_DATE` datetime NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE `activity_log` MODIFY COLUMN `LOG_DATE` datetime(6) NOT NULL;");
        }
    }
}
