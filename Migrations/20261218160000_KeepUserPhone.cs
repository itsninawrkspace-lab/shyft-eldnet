using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// Puts user_account.USER_PHONE back on databases where the first version of
    /// 20261218150000_RemoveUnusedLoginColumns already dropped it. On databases that
    /// still have the column, nothing changes. (MySQL 5.7 has no
    /// "ADD COLUMN IF NOT EXISTS", so a short temporary procedure checks first.)
    /// </summary>
    public partial class KeepUserPhone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS `shyft_add_user_phone`;");
            migrationBuilder.Sql(@"CREATE PROCEDURE `shyft_add_user_phone`()
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.COLUMNS
        WHERE TABLE_SCHEMA = DATABASE()
          AND TABLE_NAME = 'user_account'
          AND COLUMN_NAME = 'USER_PHONE'
    ) THEN
        ALTER TABLE `user_account` ADD COLUMN `USER_PHONE` longtext NULL AFTER `USER_PASSWORD_HASH`;
    END IF;
END");
            migrationBuilder.Sql("CALL `shyft_add_user_phone`();");
            migrationBuilder.Sql("DROP PROCEDURE `shyft_add_user_phone`;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Nothing to undo: USER_PHONE is part of the ERD and stays.
        }
    }
}
