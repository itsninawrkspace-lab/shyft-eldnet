using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Employee_Leave_and_Overtime_Management_System.Migrations
{
    /// <summary>
    /// Adds DateRegistered to AspNetUsers (ERD: USER_ACCOUNT.DATE_REGISTERED).
    /// Existing accounts get the earliest known date: the first Activity Log
    /// entry that names them, or their employee hire date, whichever is earlier.
    /// Accounts with neither get the date this migration runs.
    /// </summary>
    public partial class DateRegistered : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DateRegistered",
                table: "AspNetUsers",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            // MySQL 5.7 friendly: no CTEs. LEAST returns NULL if either side is
            // NULL, so each side falls back to the other first.
            migrationBuilder.Sql(@"
UPDATE AspNetUsers u
LEFT JOIN (
    SELECT u2.Id AS UserId, MIN(l.CreatedAt) AS FirstSeen
    FROM AspNetUsers u2
    JOIN ActivityLogs l
      ON l.Description LIKE CONCAT('%', u2.FirstName, ' ', u2.LastName, '%')
    GROUP BY u2.Id
) logs ON logs.UserId = u.Id
LEFT JOIN (
    SELECT ApplicationUserId AS UserId, MIN(HireDate) AS Hired
    FROM Employees
    WHERE ApplicationUserId IS NOT NULL AND HireDate > '1900-01-01'
    GROUP BY ApplicationUserId
) emp ON emp.UserId = u.Id
SET u.DateRegistered = COALESCE(
    LEAST(COALESCE(logs.FirstSeen, emp.Hired), COALESCE(emp.Hired, logs.FirstSeen)),
    NOW(6))
WHERE u.DateRegistered < '1900-01-01';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DateRegistered",
                table: "AspNetUsers");
        }
    }
}
