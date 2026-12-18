using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// Removes the concurrency stamps: user_account.USER_CONCURRENCY_STAMP and
    /// role.ROLE_CONCURRENCY_STAMP. Shyft has one System Administrator, so the
    /// "two people editing the same row" check is not kept.
    /// </summary>
    public partial class RemoveConcurrencyStamps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE `user_account` DROP COLUMN `USER_CONCURRENCY_STAMP`;");
            migrationBuilder.Sql("ALTER TABLE `role` DROP COLUMN `ROLE_CONCURRENCY_STAMP`;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE `user_account` ADD COLUMN `USER_CONCURRENCY_STAMP` longtext NULL;");
            migrationBuilder.Sql("ALTER TABLE `role` ADD COLUMN `ROLE_CONCURRENCY_STAMP` longtext NULL;");
        }
    }
}
