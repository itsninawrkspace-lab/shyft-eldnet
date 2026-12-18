using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// request_history.HIST_DATE keeps the date, hour and minute (:00 seconds,
    /// datetime(6) -> datetime), like LOG_DATE.
    /// </summary>
    public partial class HistDateToMinute : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE `request_history` SET `HIST_DATE` = DATE_FORMAT(`HIST_DATE`, '%Y-%m-%d %H:%i:00');");
            migrationBuilder.Sql("ALTER TABLE `request_history` MODIFY COLUMN `HIST_DATE` datetime NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE `request_history` MODIFY COLUMN `HIST_DATE` datetime(6) NOT NULL;");
        }
    }
}
