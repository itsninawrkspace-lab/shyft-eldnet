using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// Like LOG_DATE: these times keep the date, hour and minute. Existing values get
    /// :00 seconds and the columns drop fractions of a second (datetime(6) -> datetime).
    /// contact_message.MSG_SENT_AT, contact_reply.REPLY_DATE,
    /// leave_document.DOC_SUBMITTED_AT and DOC_RECEIVED_AT.
    /// </summary>
    public partial class MoreTimesToMinute : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE `contact_message` SET `MSG_SENT_AT` = DATE_FORMAT(`MSG_SENT_AT`, '%Y-%m-%d %H:%i:00');");
            migrationBuilder.Sql("UPDATE `contact_reply` SET `REPLY_DATE` = DATE_FORMAT(`REPLY_DATE`, '%Y-%m-%d %H:%i:00');");
            migrationBuilder.Sql("UPDATE `leave_document` SET `DOC_SUBMITTED_AT` = DATE_FORMAT(`DOC_SUBMITTED_AT`, '%Y-%m-%d %H:%i:00'), " +
                                 "`DOC_RECEIVED_AT` = DATE_FORMAT(`DOC_RECEIVED_AT`, '%Y-%m-%d %H:%i:00');");   // NULL stays NULL

            migrationBuilder.Sql("ALTER TABLE `contact_message` MODIFY COLUMN `MSG_SENT_AT` datetime NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE `contact_reply` MODIFY COLUMN `REPLY_DATE` datetime NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE `leave_document` MODIFY COLUMN `DOC_SUBMITTED_AT` datetime NOT NULL, " +
                                 "MODIFY COLUMN `DOC_RECEIVED_AT` datetime NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE `contact_message` MODIFY COLUMN `MSG_SENT_AT` datetime(6) NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE `contact_reply` MODIFY COLUMN `REPLY_DATE` datetime(6) NOT NULL;");
            migrationBuilder.Sql("ALTER TABLE `leave_document` MODIFY COLUMN `DOC_SUBMITTED_AT` datetime(6) NOT NULL, " +
                                 "MODIFY COLUMN `DOC_RECEIVED_AT` datetime(6) NULL;");
        }
    }
}
