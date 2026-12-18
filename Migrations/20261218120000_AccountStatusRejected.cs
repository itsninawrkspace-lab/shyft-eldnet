using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// Account status 3 is called "Rejected" (was "Declined"), to match the
    /// SRS (AUTH-4 and the Glossary). Only the name changes; the id stays 3.
    /// </summary>
    public partial class AccountStatusRejected : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE `account_status` SET `ACCT_STATUS_NAME` = 'Rejected' WHERE `ACCT_STATUS_ID` = 3;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE `account_status` SET `ACCT_STATUS_NAME` = 'Declined' WHERE `ACCT_STATUS_ID` = 3;");
        }
    }
}
