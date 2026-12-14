using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// Philippine leave rules (keeps the existing data):
    ///  1. CivilStatuses lookup table; Employees get Sex, CivilStatusId (FK) and IsSoloParent.
    ///  2. LeaveTypes get the eligibility rules (EligibleSex, MarriedOnly, SoloParentOnly)
    ///     and DocumentAfterDays; adds Paternity (7), Solo Parent (7) and Service Incentive (5) Leave.
    ///  3. Holidays table (HR manages it), with the 2026 and 2027 Philippine holidays.
    /// Works on MySQL 5.7 and 8.0.
    /// </summary>
    public partial class PhLeaveRules : Migration
    {
        // 2026 and 2027 Philippine holidays (regular and special non-working days).
        // HR can add, change or remove them on the Holidays page.
        private static readonly (string Date, string Name)[] Holidays =
        {
            ("2026-01-01", "New Year's Day"),
            ("2026-02-17", "Chinese New Year"),
            ("2026-04-02", "Maundy Thursday"),
            ("2026-04-03", "Good Friday"),
            ("2026-04-09", "Araw ng Kagitingan"),
            ("2026-05-01", "Labor Day"),
            ("2026-06-12", "Independence Day"),
            ("2026-08-21", "Ninoy Aquino Day"),
            ("2026-08-31", "National Heroes Day"),
            ("2026-11-01", "All Saints' Day"),
            ("2026-11-30", "Bonifacio Day"),
            ("2026-12-08", "Feast of the Immaculate Conception"),
            ("2026-12-24", "Christmas Eve"),
            ("2026-12-25", "Christmas Day"),
            ("2026-12-30", "Rizal Day"),
            ("2026-12-31", "Last Day of the Year"),
            ("2027-01-01", "New Year's Day"),
            ("2027-02-06", "Chinese New Year"),
            ("2027-03-25", "Maundy Thursday"),
            ("2027-03-26", "Good Friday"),
            ("2027-04-09", "Araw ng Kagitingan"),
            ("2027-05-01", "Labor Day"),
            ("2027-06-12", "Independence Day"),
            ("2027-08-21", "Ninoy Aquino Day"),
            ("2027-08-30", "National Heroes Day"),
            ("2027-11-01", "All Saints' Day"),
            ("2027-11-30", "Bonifacio Day"),
            ("2027-12-08", "Feast of the Immaculate Conception"),
            ("2027-12-24", "Christmas Eve"),
            ("2027-12-25", "Christmas Day"),
            ("2027-12-30", "Rizal Day"),
            ("2027-12-31", "Last Day of the Year")
        };

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---------- 1. Civil statuses + employee fields ----------
            migrationBuilder.CreateTable(
                name: "CivilStatuses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CivilStatuses", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "CivilStatuses",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Single" },
                    { 2, "Married" },
                    { 3, "Widowed" },
                    { 4, "Separated" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_CivilStatuses_Name",
                table: "CivilStatuses",
                column: "Name",
                unique: true);

            migrationBuilder.AddColumn<string>(
                name: "Sex",
                table: "Employees",
                type: "varchar(6)",
                maxLength: 6,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "CivilStatusId",
                table: "Employees",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSoloParent",
                table: "Employees",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Employees_CivilStatusId",
                table: "Employees",
                column: "CivilStatusId");

            migrationBuilder.AddForeignKey(
                name: "FK_Employees_CivilStatuses_CivilStatusId",
                table: "Employees",
                column: "CivilStatusId",
                principalTable: "CivilStatuses",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // ---------- 2. Leave type rules ----------
            migrationBuilder.AddColumn<string>(
                name: "EligibleSex",
                table: "LeaveTypes",
                type: "varchar(6)",
                maxLength: 6,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<bool>(
                name: "MarriedOnly",
                table: "LeaveTypes",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SoloParentOnly",
                table: "LeaveTypes",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "DocumentAfterDays",
                table: "LeaveTypes",
                type: "int",
                nullable: true);

            migrationBuilder.Sql("UPDATE `LeaveTypes` SET `EligibleSex` = 'Female', `DocumentAfterDays` = 1 WHERE `LeaveName` = 'Maternity Leave';");
            migrationBuilder.Sql("UPDATE `LeaveTypes` SET `DocumentAfterDays` = 3 WHERE `LeaveName` = 'Sick Leave';");

            migrationBuilder.Sql(
                "INSERT INTO `LeaveTypes` (`LeaveName`, `Description`, `DefaultDays`, `EligibleSex`, `MarriedOnly`, `SoloParentOnly`) " +
                "SELECT 'Paternity Leave', 'For married fathers when their wife gives birth (RA 8187: 7 days).', 7, 'Male', 1, 0 FROM DUAL " +
                "WHERE NOT EXISTS (SELECT 1 FROM `LeaveTypes` WHERE `LeaveName` = 'Paternity Leave');");
            migrationBuilder.Sql(
                "INSERT INTO `LeaveTypes` (`LeaveName`, `Description`, `DefaultDays`, `EligibleSex`, `MarriedOnly`, `SoloParentOnly`) " +
                "SELECT 'Solo Parent Leave', 'Parental leave for solo parents (RA 8972 as amended: 7 days).', 7, NULL, 0, 1 FROM DUAL " +
                "WHERE NOT EXISTS (SELECT 1 FROM `LeaveTypes` WHERE `LeaveName` = 'Solo Parent Leave');");
            migrationBuilder.Sql(
                "INSERT INTO `LeaveTypes` (`LeaveName`, `Description`, `DefaultDays`, `EligibleSex`, `MarriedOnly`, `SoloParentOnly`) " +
                "SELECT 'Service Incentive Leave', 'Yearly leave after one year of service (Labor Code: 5 days).', 5, NULL, 0, 0 FROM DUAL " +
                "WHERE NOT EXISTS (SELECT 1 FROM `LeaveTypes` WHERE `LeaveName` = 'Service Incentive Leave');");

            // ---------- 3. Holidays ----------
            migrationBuilder.CreateTable(
                name: "Holidays",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Date = table.Column<DateTime>(type: "date", nullable: false),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Holidays", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Holidays_Date",
                table: "Holidays",
                column: "Date",
                unique: true);

            foreach (var (date, name) in Holidays)
            {
                migrationBuilder.Sql(
                    $"INSERT INTO `Holidays` (`Date`, `Name`) VALUES ('{date}', '{name.Replace("'", "''")}');");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "Holidays");

            migrationBuilder.DropColumn(name: "EligibleSex", table: "LeaveTypes");
            migrationBuilder.DropColumn(name: "MarriedOnly", table: "LeaveTypes");
            migrationBuilder.DropColumn(name: "SoloParentOnly", table: "LeaveTypes");
            migrationBuilder.DropColumn(name: "DocumentAfterDays", table: "LeaveTypes");

            migrationBuilder.DropForeignKey(name: "FK_Employees_CivilStatuses_CivilStatusId", table: "Employees");
            migrationBuilder.DropIndex(name: "IX_Employees_CivilStatusId", table: "Employees");
            migrationBuilder.DropColumn(name: "Sex", table: "Employees");
            migrationBuilder.DropColumn(name: "CivilStatusId", table: "Employees");
            migrationBuilder.DropColumn(name: "IsSoloParent", table: "Employees");

            migrationBuilder.DropTable(name: "CivilStatuses");
        }
    }
}
