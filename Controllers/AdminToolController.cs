
using Employee_Leave_and_Overtime_Management_System.Helpers;
using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.ViewModel;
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

        // ACTIVITY LOGS (new dark design, real database)
        // URL: /AdminTools/ActivityLogs?tab=All|Requests|Accounts
        // Uses the same page as the preview: Views/Pages/ActivityLog.cshtml
        [HttpGet]
        public async Task<IActionResult> ActivityLogs(
            string? tab,
            [FromServices] UserManager<ApplicationUser> userManager)
        {
            var logs = await _context.ActivityLogs
                .OrderByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.Id)   // same minute: newest entry first
                .ToListAsync();

            var groups = new (string Label, string? Kind)[]
            {
                ("All", null), ("Requests", "Request"), ("Accounts", "Account")
            };

            tab = groups.Any(g => g.Label == tab) ? tab! : "All";
            var kind = groups.First(g => g.Label == tab).Kind;

            var model = new LogsPageModel
            {
                Tabs = groups.Select(g => new TabModel
                {
                    Label = g.Label,
                    Selected = g.Label == tab,
                    Url = "/AdminTools/ActivityLogs?tab=" + g.Label
                }).ToList(),

                Rows = logs
                    .Select(l => new LogRowModel
                    {
                        When = l.CreatedAt.ToString("MMM d, yyyy · h:mm tt"),
                        Ago = ShyftUi.Ago(l.CreatedAt),
                        Actor = l.PerformedBy,
                        RoleLabel = l.Action == "New Account Registration"
                            ? "New sign-up"
                            : KindOf(l.Action) == "Account" ? "System Administrator" : "",
                        Text = Services.RequestCenter.Untag(l.Description),
                        Status = StatusOf(l.Action),
                        Kind = KindOf(l.Action)
                    })
                    .Where(r => kind == null || r.Kind == kind)
                    .ToList()
            };

            var admin = await userManager.GetUserAsync(User);

            ViewData["Shell"] = new ShellModel
            {
                UserName = admin == null
                    ? User.Identity?.Name ?? "Administrator"
                    : (admin.FirstName + " " + admin.LastName).Trim(),
                Role = "Admin",
                RoleLabel = "System Administrator",
                ActivePage = "logs",
                Preview = false
            };

            return View("~/Views/Pages/ActivityLog.cshtml", model);
        }

        // Account and department changes are "Account"; leave/overtime decisions are "Request".
        private static string KindOf(string action)
        {
            // "Head Assigned" is an account change; leave/overtime/undertime entries are requests.
            if (action.StartsWith("Leave") || action.StartsWith("Overtime") || action.StartsWith("Undertime"))
                return "Request";
            string[] accountWords = { "Account", "Registration", "Role", "Department", "Head", "Setting", "Contact", "Employee IDs" };
            return accountWords.Any(w => action.Contains(w, StringComparison.OrdinalIgnoreCase))
                ? "Account"
                : "Request";
        }

        // The badge shown next to an entry.
        private static string? StatusOf(string action) => action switch
        {
            "Account Created" or "Account Activated" or "Registration Approved"
                or "Role Changed" or "Head Assigned" => "Active",
            "Account Deactivated" => "Inactive",
            "Registration Declined" => "Rejected",
            "New Account Registration" => "Pending",
            "Department Added" or "Head Removed" => "Needs head",
            _ when action.EndsWith(" Approved") => "Approved",
            _ when action.EndsWith(" Rejected") || action.EndsWith(" Not Recommended") => "Rejected",
            _ when action.EndsWith(" Returned") => "Returned",
            _ when action.EndsWith(" Recommended") => "Recommended",
            _ when action.EndsWith(" Submitted") || action.EndsWith(" Resubmitted") => "Pending",
            _ when action.EndsWith(" Cancelled") => "Cancelled",
            _ => null
        };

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
                    x => x.IsActive && x.AccountStatusId == AccountStatusIds.Approved),

                PendingAccounts = await _context.Users.CountAsync(
                    x => x.AccountStatusId == AccountStatusIds.Pending),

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
