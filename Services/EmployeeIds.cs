using System.Security.Cryptography;
using Employee_Leave_and_Overtime_Management_System.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Services
{
    // Employee IDs (also used to log in):
    //   Employee            EMP-<6 random digits>   e.g. EMP-396243
    //   Department Head     DMH-<6 random digits>   e.g. DMH-582014
    //   HR Personnel        HR-0001, HR-0002 ...    (in order)
    //   System Administrator ADM-0001, ADM-0002 ... (in order)
    // An Employee who becomes a head keeps the same digits (EMP-396243 -> DMH-396243).
    public static class EmployeeIds
    {
        // Database role name -> ID prefix.
        public static string Prefix(string role) => role switch
        {
            "Admin" => "ADM",
            "HR" => "HR",
            "DepartmentHead" => "DMH",
            _ => "EMP"
        };

        // True when the ID already has the right prefix for the role.
        public static bool Fits(string? employeeNumber, string role) =>
            employeeNumber != null &&
            employeeNumber.StartsWith(Prefix(role) + "-", StringComparison.OrdinalIgnoreCase);

        // A new, unused ID for the role. keepDigitsOf: an old ID whose digits
        // should be reused when possible (EMP-396243 -> DMH-396243).
        public static async Task<string> NewAsync(
            UserManager<ApplicationUser> users, string role, string? keepDigitsOf = null)
        {
            var prefix = Prefix(role);

            var used = (await users.Users
                    .Where(u => u.EmployeeNumber != null)
                    .Select(u => u.EmployeeNumber!)
                    .ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // HR and Admin: the next number in order.
            if (prefix is "HR" or "ADM")
            {
                var next = used
                    .Where(n => n.StartsWith(prefix + "-", StringComparison.OrdinalIgnoreCase))
                    .Select(n => int.TryParse(n[(prefix.Length + 1)..], out var x) ? x : 0)
                    .DefaultIfEmpty(0)
                    .Max() + 1;

                string id;
                do
                {
                    id = $"{prefix}-{next++:0000}";
                } while (used.Contains(id));

                return id;
            }

            // Employee and Department Head: 6 random digits.
            var digits = Digits(keepDigitsOf);

            if (digits != null && !used.Contains($"{prefix}-{digits}"))
                return $"{prefix}-{digits}";

            string number;
            do
            {
                number = $"{prefix}-{RandomNumberGenerator.GetInt32(100000, 1000000)}";
            } while (used.Contains(number));

            return number;
        }

        // "EMP-396243" -> "396243", "396243" -> "396243", otherwise null.
        public static string? Digits(string? employeeNumber)
        {
            if (string.IsNullOrWhiteSpace(employeeNumber))
                return null;

            var last = employeeNumber.Split('-').Last();
            return last.Length == 6 && last.All(char.IsDigit) ? last : null;
        }
    }
}
