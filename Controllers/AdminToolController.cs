
using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.ViewModels;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminToolsController : Controller
    {
        private readonly EmploymentLeaveAndOvertimeManagementDbContext _context;

        public AdminToolsController(
            EmploymentLeaveAndOvertimeManagementDbContext context)
        {
            _context = context;
        }

        // ROLES MANAGEMENT
        [HttpGet]
        public async Task<IActionResult> Roles(
            [FromServices] RoleManager<IdentityRole> roleManager,
            [FromServices] UserManager<ApplicationUser> userManager)
        {
            var roleDescriptions = new Dictionary<string, string>
            {
                ["Admin"] =
                    "Controls user accounts, registration approvals, role assignments, departments, and system access.",

                ["HR"] =
                    "Reviews requests endorsed by Department Heads and makes final approval or rejection decisions.",

                ["DepartmentHead"] =
                    "Reviews requests from employees within the assigned department, provides remarks, and endorses or returns requests.",

                ["Employee"] =
                    "Submits leave, overtime, and undertime requests and monitors personal request status and history."
            };

            var model = new RoleManagementViewModel();

            var roles = await roleManager.Roles
                .OrderBy(r => r.Name)
                .ToListAsync();

            var uniqueAssignedUsers = new HashSet<string>();

            foreach (var role in roles)
            {
                var roleName = role.Name ?? string.Empty;

                var users = await userManager.GetUsersInRoleAsync(roleName);

                foreach (var user in users)
                {
                    uniqueAssignedUsers.Add(user.Id);
                }

                model.Roles.Add(new RoleItemViewModel
                {
                    RoleName = roleName,
                    Description = roleDescriptions.TryGetValue(
                        roleName, out var description)
                            ? description
                            : "No description available.",
                    AssignedUsers = users.Count
                });
            }

            model.TotalRoles = roles.Count;
            model.TotalAssignedAccounts = uniqueAssignedUsers.Count;

            return View("Roles", model);
        }

        // ACTIVITY LOGS
        [HttpGet]
        public async Task<IActionResult> ActivityLogs()
        {
            var logs = await _context.ActivityLogs
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync();

            return View("ActivityLogs", logs);
        }

        // SYSTEM SETTINGS - DISPLAY
        [HttpGet]
        public async Task<IActionResult> SystemSettings()
        {
            var settings = await _context.SystemSettings.ToListAsync();

            var model = new SystemSettingsViewModel
            {
                SystemName = GetSetting(
                    settings, "SystemName", "Shyft."),

                LeaveYear = int.TryParse(
                    GetSetting(
                        settings,
                        "LeaveYear",
                        DateTime.Now.Year.ToString()),
                    out int year) ? year : DateTime.Now.Year,

                ReminderDays = int.TryParse(
                    GetSetting(settings, "ReminderDays", "3"),
                    out int days) ? days : 3,

                AllowNewRegistrations = bool.TryParse(
                    GetSetting(
                        settings,
                        "AllowNewRegistrations",
                        "true"),
                    out bool allowed) && allowed
            };

            return View("SystemSettings", model);
        }

        // SYSTEM SETTINGS - SAVE
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SystemSettings(
            SystemSettingsViewModel model)
        {
            if (string.IsNullOrWhiteSpace(model.SystemName))
            {
                ModelState.AddModelError(
                    nameof(model.SystemName),
                    "System name is required.");
            }

            if (model.LeaveYear < 2000 || model.LeaveYear > 2100)
            {
                ModelState.AddModelError(
                    nameof(model.LeaveYear),
                    "Enter a valid leave year.");
            }

            if (model.ReminderDays < 0 || model.ReminderDays > 365)
            {
                ModelState.AddModelError(
                    nameof(model.ReminderDays),
                    "Reminder days must be between 0 and 365.");
            }

            if (!ModelState.IsValid)
            {
                return View("SystemSettings", model);
            }

            await SaveSetting("SystemName", model.SystemName.Trim());
            await SaveSetting("LeaveYear", model.LeaveYear.ToString());
            await SaveSetting("ReminderDays", model.ReminderDays.ToString());

            await SaveSetting(
                "AllowNewRegistrations",
                model.AllowNewRegistrations.ToString());

            _context.ActivityLogs.Add(new ActivityLog
            {
                Action = "Updated System Settings",
                Description =
                    "The administrator updated the system configuration.",
                PerformedBy =
                    User.Identity?.Name ?? "Administrator",
                CreatedAt = DateTime.Now
            });

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "System settings saved successfully.";

            return RedirectToAction(nameof(SystemSettings));
        }

        // SYSTEM REPORTS
        [HttpGet]
        public async Task<IActionResult> SystemReports()
        {
            var model = new AdminReportsViewModel
            {
                TotalAccounts = await _context.Users.CountAsync(),

                ActiveAccounts = await _context.Users.CountAsync(
                    x => x.IsActive && x.AccountStatus == "Approved"),

                PendingAccounts = await _context.Users.CountAsync(
                    x => x.AccountStatus == "Pending"),

                TotalEmployees = await _context.Employees.CountAsync(),

                TotalDepartments = await _context.Departments.CountAsync(),

                TotalLeaveRequests = await _context.LeaveRequests.CountAsync(),

                TotalOvertimeRequests =
                    await _context.OvertimeRequests.CountAsync(),

                TotalUnderTimeRequests =
                    await _context.UnderTimeRequest.CountAsync()
            };

            return View("SystemReports", model);
        }

        // GET SYSTEM SETTING VALUE
        private static string GetSetting(
            List<SystemSetting> settings,
            string key,
            string defaultValue)
        {
            return settings
                .FirstOrDefault(x => x.SettingKey == key)?
                .SettingValue ?? defaultValue;
        }

        // ADD OR UPDATE SYSTEM SETTING
        private async Task SaveSetting(string key, string value)
        {
            var setting = await _context.SystemSettings
                .FirstOrDefaultAsync(x => x.SettingKey == key);

            if (setting == null)
            {
                _context.SystemSettings.Add(new SystemSetting
                {
                    SettingKey = key,
                    SettingValue = value
                });
            }
            else
            {
                setting.SettingValue = value;
            }
        }
    }
}
