using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// Removes 4 login columns Shyft never uses from user_account:
    /// USER_EMAIL_CONFIRMED, USER_PHONE, USER_PHONE_CONFIRMED and
    /// USER_TWO_FACTOR_ENABLED. The phone number stays in employee.EMP_PHONE.
    /// </summary>
    public partial class RemoveUnusedLoginColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"ALTER TABLE `user_account`
                DROP COLUMN `USER_EMAIL_CONFIRMED`,
                DROP COLUMN `USER_PHONE`,
                DROP COLUMN `USER_PHONE_CONFIRMED`,
                DROP COLUMN `USER_TWO_FACTOR_ENABLED`;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"ALTER TABLE `user_account`
                ADD COLUMN `USER_EMAIL_CONFIRMED` tinyint(1) NOT NULL DEFAULT 0,
                ADD COLUMN `USER_PHONE` longtext NULL,
                ADD COLUMN `USER_PHONE_CONFIRMED` tinyint(1) NOT NULL DEFAULT 0,
                ADD COLUMN `USER_TWO_FACTOR_ENABLED` tinyint(1) NOT NULL DEFAULT 0;");
        }
    }
}
