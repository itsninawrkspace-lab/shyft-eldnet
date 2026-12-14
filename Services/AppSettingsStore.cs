using Employee_Leave_and_Overtime_Management_System.Models;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Services
{
    // Reads and saves app-wide settings (the AppSettings table).
    public static class AppSettingsStore
    {
        public const string MaxOvertimeHoursPerDay = "MaxOvertimeHoursPerDay";
        public const int DefaultMaxOvertimeHours = 4;

        public static async Task<int> GetIntAsync(EmploymentLeaveAndOvertimeManagementDbContext db, string key, int fallback)
        {
            var value = await db.SystemSettings
                .Where(s => s.SettingKey == key)
                .Select(s => s.SettingValue)
                .FirstOrDefaultAsync();

            return int.TryParse(value, out var n) ? n : fallback;
        }

        // Adds or changes the setting; the caller saves.
        public static async Task SetAsync(EmploymentLeaveAndOvertimeManagementDbContext db, string key, string value)
        {
            var setting = await db.SystemSettings.FirstOrDefaultAsync(s => s.SettingKey == key);

            if (setting == null)
                db.SystemSettings.Add(new SystemSetting { SettingKey = key, SettingValue = value });
            else
                setting.SettingValue = value;
        }
    }
}
