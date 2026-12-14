using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// LeaveDocuments: instead of "issued by / date issued", the employee says how the
    /// medical certificate is sent (SubmittedVia: Email or Personal) and when (SubmittedAt).
    /// </summary>
    public partial class DocumentSubmission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SubmittedVia",
                table: "LeaveDocuments",
                type: "varchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "Personal")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "SubmittedAt",
                table: "LeaveDocuments",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(2026, 12, 14));

            migrationBuilder.DropColumn(name: "IssuedBy", table: "LeaveDocuments");
            migrationBuilder.DropColumn(name: "IssuedOn", table: "LeaveDocuments");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IssuedBy",
                table: "LeaveDocuments",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "IssuedOn",
                table: "LeaveDocuments",
                type: "date",
                nullable: false,
                defaultValue: new DateTime(2026, 12, 14));

            migrationBuilder.DropColumn(name: "SubmittedVia", table: "LeaveDocuments");
            migrationBuilder.DropColumn(name: "SubmittedAt", table: "LeaveDocuments");
        }
    }
}
