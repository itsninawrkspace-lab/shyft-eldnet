using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// Normalizes the database (keeps the existing data):
    ///  1. RequestStatuses lookup table; LeaveRequests, OvertimeRequests and
    ///     UnderTimeRequest keep only StatusId (FK) instead of a text Status.
    ///  2. LeaveTypes.DefaultDays becomes a whole number (int); adds Maternity Leave (105 days).
    ///  3. LeaveCredits (yearly days given) + LeaveBalances (remaining days, FK → LeaveCredits).
    ///  4. SystemSettings is renamed AppSettings; per-user values move to UserPreferences (FK → AspNetUsers).
    ///  5. Drops the unused Identity tables (claims, logins, tokens).
    /// Works on MySQL 5.7 and 8.0.
    /// </summary>
    public partial class NormalizeDatabase : Migration
    {
        private static readonly string[] RequestTables = { "LeaveRequests", "OvertimeRequests", "UnderTimeRequest" };

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---------- 1. Request statuses ----------
            migrationBuilder.CreateTable(
                name: "RequestStatuses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestStatuses", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "RequestStatuses",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Pending" },
                    { 2, "Pending HR Review" },
                    { 3, "Approved" },
                    { 4, "Rejected" },
                    { 5, "Returned" },
                    { 6, "Cancelled" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_RequestStatuses_Name",
                table: "RequestStatuses",
                column: "Name",
                unique: true);

            foreach (var table in RequestTables)
            {
                migrationBuilder.AddColumn<int>(
                    name: "StatusId",
                    table: table,
                    type: "int",
                    nullable: false,
                    defaultValue: 1);

                // Old text status → its id (anything unknown stays 1 = Pending).
                migrationBuilder.Sql(
                    $"UPDATE `{table}` r JOIN `RequestStatuses` s ON s.`Name` = r.`Status` SET r.`StatusId` = s.`Id`;");

                migrationBuilder.DropColumn(
                    name: "Status",
                    table: table);

                migrationBuilder.CreateIndex(
                    name: $"IX_{table}_StatusId",
                    table: table,
                    column: "StatusId");

                migrationBuilder.AddForeignKey(
                    name: $"FK_{table}_RequestStatuses_StatusId",
                    table: table,
                    column: "StatusId",
                    principalTable: "RequestStatuses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            }

            // ---------- 2. Leave types: whole days, Maternity Leave ----------
            migrationBuilder.AlterColumn<int>(
                name: "DefaultDays",
                table: "LeaveTypes",
                type: "int",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(65,30)");

            migrationBuilder.Sql(
                "INSERT INTO `LeaveTypes` (`LeaveName`, `Description`, `DefaultDays`) " +
                "SELECT 'Maternity Leave', 'Childbirth or pregnancy (RA 11210: 105 days).', 105 FROM DUAL " +
                "WHERE NOT EXISTS (SELECT 1 FROM `LeaveTypes` WHERE `LeaveName` = 'Maternity Leave');");

            // ---------- 3. LeaveCredits (yearly) + LeaveBalances (remaining) ----------
            migrationBuilder.CreateTable(
                name: "LeaveCredits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    LeaveTypeId = table.Column<int>(type: "int", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Days = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeaveCredits", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LeaveCredits_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LeaveCredits_LeaveTypes_LeaveTypeId",
                        column: x => x.LeaveTypeId,
                        principalTable: "LeaveTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveCredits_EmployeeId_LeaveTypeId_Year",
                table: "LeaveCredits",
                columns: new[] { "EmployeeId", "LeaveTypeId", "Year" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LeaveCredits_LeaveTypeId",
                table: "LeaveCredits",
                column: "LeaveTypeId");

            // This year's credits = the old TotalDays.
            migrationBuilder.Sql(
                "INSERT INTO `LeaveCredits` (`EmployeeId`, `LeaveTypeId`, `Year`, `Days`) " +
                "SELECT `EmployeeId`, `LeaveTypeId`, YEAR(CURDATE()), ROUND(MAX(`TotalDays`)) " +
                "FROM `LeaveBalances` GROUP BY `EmployeeId`, `LeaveTypeId`;");

            migrationBuilder.AddColumn<int>(
                name: "LeaveCreditId",
                table: "LeaveBalances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RemainingDays",
                table: "LeaveBalances",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Remaining = old TotalDays - UsedDays; keep one balance per credit.
            migrationBuilder.Sql(
                "UPDATE `LeaveBalances` b JOIN `LeaveCredits` c " +
                "ON c.`EmployeeId` = b.`EmployeeId` AND c.`LeaveTypeId` = b.`LeaveTypeId` AND c.`Year` = YEAR(CURDATE()) " +
                "SET b.`LeaveCreditId` = c.`Id`, b.`RemainingDays` = GREATEST(0, ROUND(b.`TotalDays` - b.`UsedDays`));");
            migrationBuilder.Sql(
                "DELETE b1 FROM `LeaveBalances` b1 JOIN `LeaveBalances` b2 " +
                "ON b1.`LeaveCreditId` = b2.`LeaveCreditId` AND b1.`Id` > b2.`Id`;");
            migrationBuilder.Sql("DELETE FROM `LeaveBalances` WHERE `LeaveCreditId` = 0;");

            migrationBuilder.DropForeignKey(
                name: "FK_LeaveBalances_Employees_EmployeeId",
                table: "LeaveBalances");

            migrationBuilder.DropForeignKey(
                name: "FK_LeaveBalances_LeaveTypes_LeaveTypeId",
                table: "LeaveBalances");

            migrationBuilder.DropIndex(
                name: "IX_LeaveBalances_EmployeeId",
                table: "LeaveBalances");

            migrationBuilder.DropIndex(
                name: "IX_LeaveBalances_LeaveTypeId",
                table: "LeaveBalances");

            migrationBuilder.DropColumn(name: "EmployeeId", table: "LeaveBalances");
            migrationBuilder.DropColumn(name: "LeaveTypeId", table: "LeaveBalances");
            migrationBuilder.DropColumn(name: "TotalDays", table: "LeaveBalances");
            migrationBuilder.DropColumn(name: "UsedDays", table: "LeaveBalances");

            migrationBuilder.CreateIndex(
                name: "IX_LeaveBalances_LeaveCreditId",
                table: "LeaveBalances",
                column: "LeaveCreditId",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_LeaveBalances_LeaveCredits_LeaveCreditId",
                table: "LeaveBalances",
                column: "LeaveCreditId",
                principalTable: "LeaveCredits",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            // ---------- 4. AppSettings + UserPreferences ----------
            migrationBuilder.RenameTable(
                name: "SystemSettings",
                newName: "AppSettings");

            migrationBuilder.RenameIndex(
                name: "IX_SystemSettings_SettingKey",
                table: "AppSettings",
                newName: "IX_AppSettings_SettingKey");

            migrationBuilder.CreateTable(
                name: "UserPreferences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    UserId = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Value = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserPreferences_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_UserPreferences_UserId_Name",
                table: "UserPreferences",
                columns: new[] { "UserId", "Name" },
                unique: true);

            // Move the per-user rows ("notif-read:<id>", "default-pw:<id>") out of AppSettings.
            migrationBuilder.Sql(
                "INSERT INTO `UserPreferences` (`UserId`, `Name`, `Value`) " +
                "SELECT u.`Id`, 'NotificationsReadAt', LEFT(s.`SettingValue`, 100) FROM `AppSettings` s " +
                "JOIN `AspNetUsers` u ON u.`Id` = SUBSTRING(s.`SettingKey`, 12) WHERE s.`SettingKey` LIKE 'notif-read:%';");
            migrationBuilder.Sql(
                "INSERT INTO `UserPreferences` (`UserId`, `Name`, `Value`) " +
                "SELECT u.`Id`, 'DefaultPassword', '1' FROM `AppSettings` s " +
                "JOIN `AspNetUsers` u ON u.`Id` = SUBSTRING(s.`SettingKey`, 12) WHERE s.`SettingKey` LIKE 'default-pw:%';");
            migrationBuilder.Sql(
                "DELETE FROM `AppSettings` WHERE `SettingKey` LIKE 'notif-read:%' OR `SettingKey` LIKE 'default-pw:%';");

            // ---------- 5. Unused Identity tables ----------
            migrationBuilder.DropTable(name: "AspNetRoleClaims");
            migrationBuilder.DropTable(name: "AspNetUserClaims");
            migrationBuilder.DropTable(name: "AspNetUserLogins");
            migrationBuilder.DropTable(name: "AspNetUserTokens");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Puts the old structure back (statuses and balances are converted back).

            // 5. Identity tables
            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    RoleId = table.Column<string>(type: "varchar(255)", nullable: false).Annotation("MySql:CharSet", "utf8mb4"),
                    ClaimType = table.Column<string>(type: "longtext", nullable: true).Annotation("MySql:CharSet", "utf8mb4"),
                    ClaimValue = table.Column<string>(type: "longtext", nullable: true).Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey("FK_AspNetRoleClaims_AspNetRoles_RoleId", x => x.RoleId, "AspNetRoles", "Id", onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.CreateIndex("IX_AspNetRoleClaims_RoleId", "AspNetRoleClaims", "RoleId");

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    UserId = table.Column<string>(type: "varchar(255)", nullable: false).Annotation("MySql:CharSet", "utf8mb4"),
                    ClaimType = table.Column<string>(type: "longtext", nullable: true).Annotation("MySql:CharSet", "utf8mb4"),
                    ClaimValue = table.Column<string>(type: "longtext", nullable: true).Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey("FK_AspNetUserClaims_AspNetUsers_UserId", x => x.UserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.CreateIndex("IX_AspNetUserClaims_UserId", "AspNetUserClaims", "UserId");

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "varchar(255)", nullable: false).Annotation("MySql:CharSet", "utf8mb4"),
                    ProviderKey = table.Column<string>(type: "varchar(255)", nullable: false).Annotation("MySql:CharSet", "utf8mb4"),
                    ProviderDisplayName = table.Column<string>(type: "longtext", nullable: true).Annotation("MySql:CharSet", "utf8mb4"),
                    UserId = table.Column<string>(type: "varchar(255)", nullable: false).Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey("FK_AspNetUserLogins_AspNetUsers_UserId", x => x.UserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");
            migrationBuilder.CreateIndex("IX_AspNetUserLogins_UserId", "AspNetUserLogins", "UserId");

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "varchar(255)", nullable: false).Annotation("MySql:CharSet", "utf8mb4"),
                    LoginProvider = table.Column<string>(type: "varchar(255)", nullable: false).Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(255)", nullable: false).Annotation("MySql:CharSet", "utf8mb4"),
                    Value = table.Column<string>(type: "longtext", nullable: true).Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey("FK_AspNetUserTokens_AspNetUsers_UserId", x => x.UserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            // 4. AppSettings → SystemSettings (per-user rows go back in as keys)
            migrationBuilder.Sql(
                "INSERT INTO `AppSettings` (`SettingKey`, `SettingValue`) " +
                "SELECT CONCAT(CASE `Name` WHEN 'NotificationsReadAt' THEN 'notif-read:' ELSE 'default-pw:' END, `UserId`), `Value` FROM `UserPreferences`;");
            migrationBuilder.DropTable(name: "UserPreferences");
            migrationBuilder.RenameIndex(name: "IX_AppSettings_SettingKey", table: "AppSettings", newName: "IX_SystemSettings_SettingKey");
            migrationBuilder.RenameTable(name: "AppSettings", newName: "SystemSettings");

            // 3. LeaveBalances back to EmployeeId, LeaveTypeId, TotalDays, UsedDays
            migrationBuilder.AddColumn<int>(name: "EmployeeId", table: "LeaveBalances", type: "int", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<int>(name: "LeaveTypeId", table: "LeaveBalances", type: "int", nullable: false, defaultValue: 0);
            migrationBuilder.AddColumn<decimal>(name: "TotalDays", table: "LeaveBalances", type: "decimal(65,30)", nullable: false, defaultValue: 0m);
            migrationBuilder.AddColumn<decimal>(name: "UsedDays", table: "LeaveBalances", type: "decimal(65,30)", nullable: false, defaultValue: 0m);
            migrationBuilder.Sql(
                "UPDATE `LeaveBalances` b JOIN `LeaveCredits` c ON c.`Id` = b.`LeaveCreditId` " +
                "SET b.`EmployeeId` = c.`EmployeeId`, b.`LeaveTypeId` = c.`LeaveTypeId`, b.`TotalDays` = c.`Days`, b.`UsedDays` = c.`Days` - b.`RemainingDays`;");
            migrationBuilder.DropForeignKey(name: "FK_LeaveBalances_LeaveCredits_LeaveCreditId", table: "LeaveBalances");
            migrationBuilder.DropIndex(name: "IX_LeaveBalances_LeaveCreditId", table: "LeaveBalances");
            migrationBuilder.DropColumn(name: "LeaveCreditId", table: "LeaveBalances");
            migrationBuilder.DropColumn(name: "RemainingDays", table: "LeaveBalances");
            migrationBuilder.DropTable(name: "LeaveCredits");
            migrationBuilder.CreateIndex("IX_LeaveBalances_EmployeeId", "LeaveBalances", "EmployeeId");
            migrationBuilder.CreateIndex("IX_LeaveBalances_LeaveTypeId", "LeaveBalances", "LeaveTypeId");
            migrationBuilder.AddForeignKey("FK_LeaveBalances_Employees_EmployeeId", "LeaveBalances", "EmployeeId", "Employees", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            migrationBuilder.AddForeignKey("FK_LeaveBalances_LeaveTypes_LeaveTypeId", "LeaveBalances", "LeaveTypeId", "LeaveTypes", principalColumn: "Id", onDelete: ReferentialAction.Cascade);

            // 2. DefaultDays back to decimal (Maternity Leave stays)
            migrationBuilder.AlterColumn<decimal>(
                name: "DefaultDays",
                table: "LeaveTypes",
                type: "decimal(65,30)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            // 1. Status text back
            foreach (var table in RequestTables)
            {
                migrationBuilder.AddColumn<string>(
                    name: "Status",
                    table: table,
                    type: "varchar(20)",
                    maxLength: 20,
                    nullable: false,
                    defaultValue: "Pending")
                    .Annotation("MySql:CharSet", "utf8mb4");
                migrationBuilder.Sql(
                    $"UPDATE `{table}` r JOIN `RequestStatuses` s ON s.`Id` = r.`StatusId` SET r.`Status` = s.`Name`;");
                migrationBuilder.DropForeignKey(name: $"FK_{table}_RequestStatuses_StatusId", table: table);
                migrationBuilder.DropIndex(name: $"IX_{table}_StatusId", table: table);
                migrationBuilder.DropColumn(name: "StatusId", table: table);
            }

            migrationBuilder.DropTable(name: "RequestStatuses");
        }
    }
}
