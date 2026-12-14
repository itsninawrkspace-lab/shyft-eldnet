using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// More normalization (keeps the existing data):
    ///  1. AccountStatuses lookup table; AspNetUsers keeps only AccountStatusId (FK).
    ///  2. Positions lookup table; Employees.Position is a FK to Positions.Name.
    ///  3. DecisionReasons lookup table (Coverage conflict, ...).
    ///  4. RequestHistory table: every step of every request, with StatusId,
    ///     ActedById (FK → AspNetUsers) and ReasonId (FK → DecisionReasons).
    ///     Filled from the "[leave#5]"-tagged Activity Log rows already saved.
    /// Works on MySQL 5.7 and 8.0.
    /// </summary>
    public partial class HistoryAndLookups : Migration
    {
        private static readonly string[] Reasons =
        {
            "Coverage conflict",
            "Not enough leave credits",
            "Dates overlap another request",
            "Incomplete or unclear details",
            "Missing supporting document",
            "Filed too late",
            "Other"
        };

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---------- 1. Account statuses ----------
            migrationBuilder.CreateTable(
                name: "AccountStatuses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountStatuses", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "AccountStatuses",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Pending" },
                    { 2, "Approved" },
                    { 3, "Declined" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountStatuses_Name",
                table: "AccountStatuses",
                column: "Name",
                unique: true);

            migrationBuilder.AddColumn<int>(
                name: "AccountStatusId",
                table: "AspNetUsers",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.Sql(
                "UPDATE `AspNetUsers` u JOIN `AccountStatuses` s ON s.`Name` = u.`AccountStatus` SET u.`AccountStatusId` = s.`Id`;");

            migrationBuilder.DropColumn(
                name: "AccountStatus",
                table: "AspNetUsers");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_AccountStatusId",
                table: "AspNetUsers",
                column: "AccountStatusId");

            migrationBuilder.AddForeignKey(
                name: "FK_AspNetUsers_AccountStatuses_AccountStatusId",
                table: "AspNetUsers",
                column: "AccountStatusId",
                principalTable: "AccountStatuses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // ---------- 2. Positions ----------
            migrationBuilder.CreateTable(
                name: "Positions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Positions", x => x.Id);
                    table.UniqueConstraint("AK_Positions_Name", x => x.Name);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            // Tidy the typed positions, then add each one (and the two the system uses).
            migrationBuilder.Sql("UPDATE `Employees` SET `Position` = NULLIF(TRIM(`Position`), '');");
            migrationBuilder.Sql(
                "INSERT INTO `Positions` (`Name`) " +
                "SELECT MIN(`Position`) FROM `Employees` WHERE `Position` IS NOT NULL GROUP BY `Position`;");
            migrationBuilder.Sql(
                "INSERT INTO `Positions` (`Name`) SELECT 'Department Head' FROM DUAL " +
                "WHERE NOT EXISTS (SELECT 1 FROM `Positions` WHERE `Name` = 'Department Head');");
            migrationBuilder.Sql(
                "INSERT INTO `Positions` (`Name`) SELECT 'Employee' FROM DUAL " +
                "WHERE NOT EXISTS (SELECT 1 FROM `Positions` WHERE `Name` = 'Employee');");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_Position",
                table: "Employees",
                column: "Position");

            migrationBuilder.AddForeignKey(
                name: "FK_Employees_Positions_Position",
                table: "Employees",
                column: "Position",
                principalTable: "Positions",
                principalColumn: "Name",
                onDelete: ReferentialAction.Restrict);

            // ---------- 3. Decision reasons ----------
            migrationBuilder.CreateTable(
                name: "DecisionReasons",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DecisionReasons", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            for (var i = 0; i < Reasons.Length; i++)
            {
                migrationBuilder.InsertData(
                    table: "DecisionReasons",
                    columns: new[] { "Id", "Name" },
                    values: new object[] { i + 1, Reasons[i] });
            }

            migrationBuilder.CreateIndex(
                name: "IX_DecisionReasons_Name",
                table: "DecisionReasons",
                column: "Name",
                unique: true);

            // ---------- 4. Request history ----------
            migrationBuilder.CreateTable(
                name: "RequestHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    RequestType = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RequestId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    StatusId = table.Column<int>(type: "int", nullable: false),
                    ActedById = table.Column<string>(type: "varchar(255)", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReasonId = table.Column<int>(type: "int", nullable: true),
                    Remarks = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ActedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequestHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RequestHistories_AspNetUsers_ActedById",
                        column: x => x.ActedById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_RequestHistories_DecisionReasons_ReasonId",
                        column: x => x.ReasonId,
                        principalTable: "DecisionReasons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_RequestHistories_RequestStatuses_StatusId",
                        column: x => x.StatusId,
                        principalTable: "RequestStatuses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_RequestHistories_RequestType_RequestId",
                table: "RequestHistories",
                columns: new[] { "RequestType", "RequestId" });

            migrationBuilder.CreateIndex(
                name: "IX_RequestHistories_StatusId",
                table: "RequestHistories",
                column: "StatusId");

            migrationBuilder.CreateIndex(
                name: "IX_RequestHistories_ActedById",
                table: "RequestHistories",
                column: "ActedById");

            migrationBuilder.CreateIndex(
                name: "IX_RequestHistories_ReasonId",
                table: "RequestHistories",
                column: "ReasonId");

            // Copy the history already saved in the Activity Log ("... [leave#5]").
            migrationBuilder.Sql(@"
INSERT INTO `RequestHistories` (`RequestType`, `RequestId`, `Action`, `StatusId`, `ActedById`, `ReasonId`, `Remarks`, `ActedAt`)
SELECT
    CASE x.Kind WHEN 'overtime' THEN 'Overtime' WHEN 'undertime' THEN 'Undertime' ELSE 'Leave' END,
    x.ReqId,
    x.Act,
    CASE x.Act
        WHEN 'Approved' THEN 3 WHEN 'Rejected' THEN 4 WHEN 'Returned' THEN 5 WHEN 'Cancelled' THEN 6
        WHEN 'Recommended' THEN 2 WHEN 'Not Recommended' THEN 2 WHEN 'Sent to HR' THEN 2
        ELSE 1 END,
    (SELECT u.`Id` FROM `AspNetUsers` u WHERE CONCAT(u.`FirstName`, ' ', u.`LastName`) = x.PerformedBy LIMIT 1),
    (SELECT r.`Id` FROM `DecisionReasons` r WHERE x.Description LIKE CONCAT('%Category: ', r.`Name`, '%') LIMIT 1),
    NULLIF(LEFT(TRIM(REPLACE(
        CASE WHEN LOCATE('Remarks: ', x.Description) > 0 THEN SUBSTRING(x.Description, LOCATE('Remarks: ', x.Description) + 9)
             WHEN LOCATE('Reason: ', x.Description) > 0 THEN SUBSTRING(x.Description, LOCATE('Reason: ', x.Description) + 8)
             ELSE '' END,
        x.TagText, '')), 500), ''),
    x.CreatedAt
FROM (
    SELECT l.`Description`, l.`PerformedBy`, l.`CreatedAt`,
        CONCAT('[', SUBSTRING_INDEX(SUBSTRING_INDEX(l.`Description`, '[', -1), ']', 1), ']') AS TagText,
        LOWER(SUBSTRING_INDEX(SUBSTRING_INDEX(l.`Description`, '[', -1), '#', 1)) AS Kind,
        CAST(SUBSTRING_INDEX(SUBSTRING_INDEX(SUBSTRING_INDEX(l.`Description`, '[', -1), ']', 1), '#', -1) AS UNSIGNED) AS ReqId,
        TRIM(REPLACE(SUBSTRING(l.`Action`, LOCATE(' ', l.`Action`) + 1), 'Request ', '')) AS Act
    FROM `ActivityLogs` l
    WHERE l.`Description` REGEXP '\\[(leave|overtime|undertime)#[0-9]+\\]'
) x
WHERE x.Act IN ('Submitted', 'Resubmitted', 'Sent to HR', 'Recommended', 'Not Recommended',
                'Approved', 'Rejected', 'Returned', 'Cancelled')
  AND (   (x.Kind = 'leave'     AND EXISTS (SELECT 1 FROM `LeaveRequests` q    WHERE q.`Id` = x.ReqId))
       OR (x.Kind = 'overtime'  AND EXISTS (SELECT 1 FROM `OvertimeRequests` q WHERE q.`Id` = x.ReqId))
       OR (x.Kind = 'undertime' AND EXISTS (SELECT 1 FROM `UnderTimeRequest` q WHERE q.`Id` = x.ReqId)))
ORDER BY x.CreatedAt;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "RequestHistories");
            migrationBuilder.DropTable(name: "DecisionReasons");

            migrationBuilder.DropForeignKey(name: "FK_Employees_Positions_Position", table: "Employees");
            migrationBuilder.DropIndex(name: "IX_Employees_Position", table: "Employees");
            migrationBuilder.DropTable(name: "Positions");

            migrationBuilder.AddColumn<string>(
                name: "AccountStatus",
                table: "AspNetUsers",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Approved")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.Sql(
                "UPDATE `AspNetUsers` u JOIN `AccountStatuses` s ON s.`Id` = u.`AccountStatusId` SET u.`AccountStatus` = s.`Name`;");

            migrationBuilder.DropForeignKey(name: "FK_AspNetUsers_AccountStatuses_AccountStatusId", table: "AspNetUsers");
            migrationBuilder.DropIndex(name: "IX_AspNetUsers_AccountStatusId", table: "AspNetUsers");
            migrationBuilder.DropColumn(name: "AccountStatusId", table: "AspNetUsers");
            migrationBuilder.DropTable(name: "AccountStatuses");
        }
    }
}
