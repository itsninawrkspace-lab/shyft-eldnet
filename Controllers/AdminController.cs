using Employee_Leave_and_Overtime_Management_System.Helpers;
using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Services;
using Employee_Leave_and_Overtime_Management_System.Services.Rules;
using Employee_Leave_and_Overtime_Management_System.ViewModel;
using Employee_Leave_and_Overtime_Management_System.ViewModels;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace Employee_Leave_and_Overtime_Management_System.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly EmploymentLeaveAndOvertimeManagementDbContext _dbContext;

        public AdminController(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            EmploymentLeaveAndOvertimeManagementDbContext dbContext)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _dbContext = dbContext;
        }

        // =====================================================
        // ADMIN DASHBOARD
        // URL: /Admin/Index
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            // Load user accounts.
            var users = await _userManager.Users
                .OrderByDescending(u => u.Id)
                .ToListAsync();

            // Load departments and their employee records.
            var departments = await _dbContext.Departments
                .Include(d => d.Employees)
                .ThenInclude(e => e.ApplicationUser)
                .OrderBy(d => d.DepartmentName)
                .ToListAsync();

            // Load recent activity records.
            var logs = await _dbContext.ActivityLogs
                .OrderByDescending(a => a.Id)
                .Take(8)
                .ToListAsync();

            // Find departments without a Department Head.
            var departmentsWithoutHead = departments
                .Where(d => !d.Employees.Any(e =>
                    e.Position == "Department Head"))
                .Select(d => d.DepartmentName)
                .ToList();

            // Accounts made by the System Administrator that still use the
            // default password (the person hasn't logged in and set their own yet).
            var firstLogin = (await _dbContext.UserPreferences
                    .Where(p => p.Name == UserPreference.DefaultPassword)
                    .Select(p => p.UserId)
                    .ToListAsync())
                .ToHashSet();

            // Prepare the dashboard model.
            var model = new AdminDashModel
            {
                TotalAccounts = users.Count,

                ActiveAccounts = users.Count(u =>
                    u.IsActive && u.AccountStatus == "Approved"),

                Departments = departments.Count,

                DepartmentsWithoutHead = departmentsWithoutHead,

                // (Self sign-up is off, so these "requests" are new accounts
                // waiting for their first login.)
                PendingRegistrations = users.Count(u => u.IsActive && firstLogin.Contains(u.Id)),

                Registrations = users
                    .Where(u => u.IsActive && firstLogin.Contains(u.Id))
                    .Take(5)
                    .Select(u => new RegistrationRowModel
                    {
                        Name = (u.FirstName + " " + u.LastName).Trim(),
                        Email = u.EmployeeNumber ?? u.Email ?? "",
                        Ago = "Not logged in yet"
                    })
                    .ToList(),

                DepartmentList = departments.Select(d =>
                {
                    var head = d.Employees.FirstOrDefault(e =>
                        e.Position == "Department Head");

                    return new DeptOverviewModel
                    {
                        Name = d.DepartmentName,

                        HeadName = head == null
                            ? "No department head"
                            : (head.FirstName + " " + head.LastName).Trim(),

                        Members = d.Employees.Count
                    };
                }).ToList(),

                AccountChanges = new List<ActivityModel>(),

                // Latest activity: what happened, who did it, and when.
                Logs = logs.Select(a => new ActivityModel
                {
                    Actor = a.PerformedBy,
                    RoleLabel = a.Action,
                    Text = RequestCenter.Untag(a.Description),
                    Ago = ShyftUi.When(a.CreatedAt),
                    Status = ""
                }).ToList()
            };

            // Recent account changes (created, edited, role changed, (de)activated, deleted),
            // from the Activity Log, with real dates.
            var accountLogs = await _dbContext.ActivityLogs
                .Where(l => l.Action.StartsWith("Account ") || l.Action == "Role Changed" ||
                            l.Action == "Head Assigned" || l.Action == "Head Removed")
                .OrderByDescending(l => l.Id)
                .Take(6)
                .ToListAsync();

            foreach (var l in accountLogs)
            {
                model.AccountChanges.Add(new ActivityModel
                {
                    Actor = l.PerformedBy,
                    RoleLabel = l.Action,
                    Text = l.Description,
                    Ago = ShyftUi.When(l.CreatedAt),
                    Status = l.Action switch
                    {
                        "Account Created" => "New",
                        "Account Activated" => "Active",
                        "Account Deactivated" => "Inactive",
                        "Account Deleted" => "Deleted",
                        _ => ""
                    }
                });
            }

            // Initialize the Shyft layout.
            var admin = await _userManager.GetUserAsync(User);

            ViewData["Shell"] = new ShellModel
            {
                UserName = admin == null
                    ? User.Identity?.Name ?? "Administrator"
                    : (admin.FirstName + " " + admin.LastName).Trim(),

                Role = "Admin",
                RoleLabel = "System Administrator",
                ActivePage = "dashboard",
                Preview = false
            };

            // Open the actual Shyft Admin dashboard.
            return View("~/Views/Dashboards/Admin.cshtml", model);
        }

        // =====================================================
        // USER ACCOUNTS (new dark design, real database)
        // URL: /Admin/UserAccounts?tab=All|Active|Inactive|Registrations&q=...
        // Uses the same page as the preview: Views/Pages/Accounts.cshtml
        // =====================================================

        // Role names stored in the database (AspNetRoles).
        private const string RoleAdmin = "Admin";
        private const string RoleHr = "HR";
        private const string RoleHead = "DepartmentHead";
        private const string RoleEmployee = "Employee";
        private const string HeadPosition = "Department Head";

        [HttpGet]
        public async Task<IActionResult> UserAccounts(
            string? tab, string? q, bool create = false)
        {
            var model = await BuildAccountsPage(tab, q);
            model.ShowCreateForm = create;

            await UseAdminShell("accounts");
            return View("~/Views/Pages/Accounts.cshtml", model);
        }

        // Fills the User Accounts page from the database.
        private async Task<AccountsPageModel> BuildAccountsPage(
            string? tab, string? q)
        {
            var me = _userManager.GetUserId(User);
            var query = (q ?? "").Trim();

            var users = await _userManager.Users
                .OrderBy(u => u.FirstName)
                .ThenBy(u => u.LastName)
                .ToListAsync();

            var employees = await _dbContext.Employees
                .Include(e => e.Department)
                .Where(e => e.ApplicationUserId != null)
                .ToListAsync();

            var departments = await _dbContext.Departments
                .OrderBy(d => d.DepartmentName)
                .Select(d => new OptionModel
                {
                    Value = d.Id.ToString(),
                    Text = d.DepartmentName
                })
                .ToListAsync();

            var accounts = new List<AccountRowModel>();
            var renamed = new List<string>();
            var withHistory = await HistoryUserIds();

            // Every account is listed: the System Administrator creates them all,
            // so nothing waits in a "pending" list.
            foreach (var user in users)
            {
                var dbRoles = await _userManager.GetRolesAsync(user);
                var role = ToShellRole(dbRoles);

                // Older accounts have IDs like "396243": give them the
                // role's prefix (EMP-396243, DMH-..., HR-..., ADM-0001).
                if (role.Length > 0)
                {
                    var dbRole = role == "DeptHead" ? RoleHead : role;
                    var oldId = user.EmployeeNumber;
                    var newId = await Renumber(user, dbRole);

                    if (newId != null)
                        renamed.Add($"{FullName(user)}: {oldId ?? "none"} → {newId}");
                }
                var employee = employees.FirstOrDefault(e =>
                    e.ApplicationUserId == user.Id);

                accounts.Add(new AccountRowModel
                {
                    Id = user.Id,
                    EmployeeId = user.EmployeeNumber ?? "—",
                    Name = FullName(user),
                    Email = user.Email ?? "",
                    Role = role,
                    RoleLabel = role.Length == 0
                        ? "No role yet"
                        : ShyftUi.RoleLabel(role),
                    DeptId = role == RoleAdmin
                        ? null
                        : employee?.DepartmentId.ToString(),
                    Department = role == RoleAdmin
                        ? "—"
                        : employee?.Department?.DepartmentName ?? "—",
                    Position = employee?.Position ?? "",
                    Active = user.IsActive,
                    IsMe = user.Id == me,
                    IsHead = role == "DeptHead",
                    Phone = employee?.PhoneNumber ?? user.PhoneNumber,
                    Hired = employee?.HireDate,
                    Sex = employee?.Sex,
                    CivilStatusId = employee?.CivilStatusId,
                    IsSoloParent = employee?.IsSoloParent ?? false,
                    HasHistory = withHistory.Contains(user.Id)
                });
            }

            bool Match(AccountRowModel a) => query.Length == 0 ||
                a.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                a.EmployeeId.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                a.Email.Contains(query, StringComparison.OrdinalIgnoreCase);

            var groups = new (string Label, Func<AccountRowModel, bool> Filter)[]
            {
                ("All", _ => true),
                ("Active", a => a.Active),
                ("Inactive", a => !a.Active)
            };

            tab = groups.Any(g => g.Label == tab) ? tab! : "All";

            string TabUrl(string t) => "/Admin/UserAccounts?tab=" + t +
                (query.Length > 0 ? "&q=" + Uri.EscapeDataString(query) : "");

            var model = new AccountsPageModel
            {
                Tab = tab,
                Query = query,
                Departments = departments,
                BaseUrl = "/Admin",
                ListUrl = "/Admin/UserAccounts",
                DepartmentsUrl = "/Departments/Index",
                Tabs = groups.Select(g => new TabModel
                {
                    Label = g.Label,
                    Selected = g.Label == tab,
                    Url = TabUrl(g.Label)
                }).ToList()
            };

            var filter = groups.FirstOrDefault(g => g.Label == tab).Filter
                ?? (_ => false);

            model.Accounts = accounts.Where(a => filter(a) && Match(a)).ToList();

            if (renamed.Count > 0)
            {
                await AddLog("Employee IDs Updated", "New ID format: " + string.Join("; ", renamed));
                await _dbContext.SaveChangesAsync();

                TempData["Notice"] = "Employee IDs now use the new format (they log in with the new ID): " +
                    string.Join(" · ", renamed);
            }

            return model;
        }

        // =====================================================
        // CREATE ACCOUNT
        // GET  /Admin/CreateAccount  -> opens the form on User Accounts
        // POST /Admin/CreateAccount  -> the form in the Create Account window
        // =====================================================

        [HttpGet]
        public IActionResult CreateAccount()
        {
            return Redirect("/Admin/UserAccounts?create=true");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAccount(
            [Bind(Prefix = "Form")] CreateAccountForm form)
        {
            if (ModelState.IsValid)
            {
                var error = await CreateAccountInDatabase(form);

                if (error == null)
                {
                    return Redirect("/Admin/UserAccounts");
                }

                ModelState.AddModelError(string.Empty, error);
            }

            // Show the list again with the form open and its errors.
            var model = await BuildAccountsPage(null, null);
            model.Form = form;
            model.ShowCreateForm = true;

            await UseAdminShell("accounts");
            return View("~/Views/Pages/Accounts.cshtml", model);
        }

        // Returns an error message, or null when the account was created.
        private async Task<string?> CreateAccountInDatabase(
            CreateAccountForm form)
        {
            var department = await FindDepartment(form.DeptId);

            var ruleError = AdminRules.CheckRoleAndDept(
                form.Role, department != null);

            if (ruleError != null)
                return ruleError;

            var email = form.Email.Trim();

            // Needed for Maternity / Paternity / Solo Parent Leave.
            var sex = Sexes.Clean(form.Sex);
            if (form.Role != RoleAdmin && sex == null)
                return "Choose Female or Male (it decides Maternity or Paternity Leave).";

            var civilStatus = CivilStatusIds.All.Any(c => c.Id == form.CivilStatusId)
                ? form.CivilStatusId
                : CivilStatusIds.Single;

            if (await _userManager.FindByEmailAsync(email) != null)
                return "An account with this email already exists.";

            var employeeNumber = await GenerateEmployeeNumber(form.Role);

            if (employeeNumber == null)
                return "Unable to give an Employee ID. Please try again.";

            var password = DefaultPassword;

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FirstName = form.FirstName.Trim(),
                LastName = form.LastName.Trim(),
                EmployeeNumber = employeeNumber,
                IsActive = true,
                AccountStatus = "Approved"
            };

            // The default password ("12345") is shorter than the password rules allow,
            // so it is set directly (the rules still apply when the user changes it).
            user.PasswordHash = _userManager.PasswordHasher.HashPassword(user, password);
            var created = await _userManager.CreateAsync(user);

            if (!created.Succeeded)
                return string.Join(" ", created.Errors.Select(e => e.Description));

            var roleResult = await _userManager.AddToRoleAsync(user, form.Role);

            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                return string.Join(" ", roleResult.Errors.Select(e => e.Description));
            }

            // Everyone except the System Administrator belongs to a department.
            if (department != null && form.Role != RoleAdmin)
            {
                _dbContext.Employees.Add(new Employee
                {
                    ApplicationUserId = user.Id,
                    FirstName = user.FirstName,
                    LastName = user.LastName,
                    Email = email,
                    Position = form.Position.Trim(),
                    HireDate = DateTime.Today,
                    DepartmentId = department.Id,
                    Sex = sex,
                    CivilStatusId = civilStatus,
                    IsSoloParent = form.IsSoloParent
                });
            }

            await AddLog("Account Created",
                $"Created {RoleText(form.Role)} account for {FullName(user)} ({employeeNumber})");

            // Reminds them to change it (My Profile → Change Password) until they do.
            _dbContext.UserPreferences.Add(new UserPreference
            {
                UserId = user.Id,
                Name = UserPreference.DefaultPassword,
                Value = "1"
            });

            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch
            {
                await _userManager.DeleteAsync(user);
                return "The employee record could not be saved, so the account was not created.";
            }

            // Not a toast: the admin needs time to copy the details.
            TempData["Notice"] =
                $"Account created for {FullName(user)}. Employee ID: {employeeNumber}. " +
                $"Default password: {password}. They’ll be reminded to change it in My Profile.";

            return null;
        }

        // =====================================================
        // DELETE ACCOUNT
        // POST /Admin/DeleteAccount/{id}
        // Only for an account with no history (e.g. created by mistake).
        // Accounts with history are deactivated instead, so records stay.
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAccount(string id, string? back)
        {
            var user = await _userManager.FindByIdAsync(id);

            if (user == null)
                return BackWith("That account no longer exists.", false, back);

            if (user.Id == _userManager.GetUserId(User))
                return BackWith("You can’t delete your own account.", false, back);

            var roles = await _userManager.GetRolesAsync(user);

            if (roles.Contains(RoleAdmin) &&
                (await _userManager.GetUsersInRoleAsync(RoleAdmin)).Count(u => u.IsActive && u.Id != user.Id) == 0)
            {
                return BackWith("The system needs at least one active System Administrator.", false, back);
            }

            var history = await HistoryUserIds();
            if (history.Contains(user.Id))
                return BackWith($"{FullName(user)} has request history, so the account can’t be deleted. Deactivate it instead.", false, back);

            var name = FullName(user);
            var number = user.EmployeeNumber ?? "no ID";

            // Their employee record (and its leave credits and balances) goes first.
            _dbContext.Employees.RemoveRange(await _dbContext.Employees
                .Where(e => e.ApplicationUserId == user.Id)
                .ToListAsync());
            await _dbContext.SaveChangesAsync();

            var deleted = await _userManager.DeleteAsync(user);
            if (!deleted.Succeeded)
                return BackWith(string.Join(" ", deleted.Errors.Select(e => e.Description)), false, back);

            await AddLog("Account Deleted", $"Deleted {name}'s account ({number})");
            await _dbContext.SaveChangesAsync();

            return BackWith($"{name}’s account was deleted.", true, back);
        }

        // Users who filed, reviewed or handled anything (their accounts can only be deactivated).
        private async Task<HashSet<string>> HistoryUserIds()
        {
            var filers = await _dbContext.LeaveRequests.Select(r => r.EmployeeId)
                .Union(_dbContext.OvertimeRequests.Select(r => r.EmployeeId))
                .Union(_dbContext.UnderTimeRequest.Select(r => r.EmployeeId))
                .ToListAsync();

            var ids = await _dbContext.Employees
                .Where(e => filers.Contains(e.Id) && e.ApplicationUserId != null)
                .Select(e => e.ApplicationUserId!)
                .ToListAsync();

            ids.AddRange(await _dbContext.RequestHistories.Where(h => h.ActedById != null).Select(h => h.ActedById!).Distinct().ToListAsync());
            ids.AddRange(await _dbContext.LeaveDocuments.Where(d => d.ReceivedById != null).Select(d => d.ReceivedById!).Distinct().ToListAsync());
            ids.AddRange(await _dbContext.ContactReplies.Where(r => r.RepliedById != null).Select(r => r.RepliedById!).Distinct().ToListAsync());

            return ids.ToHashSet();
        }

        // =====================================================
        // ACTIVATE / DEACTIVATE
        // POST /Admin/AccountActive/{id}?active=true|false
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AccountActive(
            string id, bool active, string? back)
        {
            var user = await _userManager.FindByIdAsync(id);

            if (user == null)
                return BackWith("That account no longer exists.", false, back);

            if (user.Id == _userManager.GetUserId(User))
                return BackWith("You can’t deactivate your own account.", false, back);

            if (user.IsActive == active)
                return BackWith($"{FullName(user)} is already {(active ? "active" : "inactive")}.", false, back);

            var roles = await _userManager.GetRolesAsync(user);

            if (!active && roles.Contains(RoleAdmin) &&
                (await _userManager.GetUsersInRoleAsync(RoleAdmin)).Count(u => u.IsActive) <= 1)
            {
                return BackWith("The system needs at least one active System Administrator.", false, back);
            }

            // A deactivated head stops being head, so the department's requests go to HR.
            if (!active && roles.Contains(RoleHead))
            {
                await MakeRegularEmployee(user);

                var deptId = await _dbContext.Employees
                    .Where(e => e.ApplicationUserId == user.Id)
                    .Select(e => (int?)e.DepartmentId)
                    .FirstOrDefaultAsync();

                if (deptId is int d)
                {
                    var admin = await _userManager.GetUserAsync(User);
                    await new RequestCenter(_dbContext, _userManager)
                        .SendWaitingToHrAsync(d, admin == null ? "Administrator" : FullName(admin));
                }
            }

            user.IsActive = active;

            // An old "Pending" sign-up becomes a normal account once activated.
            if (active && user.AccountStatusId == AccountStatusIds.Pending)
                user.AccountStatusId = AccountStatusIds.Approved;
            await _userManager.UpdateAsync(user);

            await AddLog(active ? "Account Activated" : "Account Deactivated",
                $"{(active ? "Activated" : "Deactivated")} {FullName(user)}");
            await _dbContext.SaveChangesAsync();

            return BackWith($"{FullName(user)} is now {(active ? "active" : "inactive")}.", true, back);
        }

        // =====================================================
        // CHANGE ROLE (Employee, HR or System Administrator)
        // POST /Admin/AccountRole/{id}
        // Department Heads are assigned on the Departments page.
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AccountRole(
            string id, string role, string? deptId, string? back)
        {
            var user = await _userManager.FindByIdAsync(id);

            if (user == null)
                return BackWith("That account no longer exists.", false, back);

            if (user.Id == _userManager.GetUserId(User))
                return BackWith("You can’t change your own role.", false, back);

            var oldRoles = await _userManager.GetRolesAsync(user);

            if (oldRoles.Contains(RoleHead))
                return BackWith($"{FullName(user)} is a department head. Remove them as head on the Departments page first.", false, back);

            var department = await FindDepartment(deptId);
            var ruleError = AdminRules.CheckRoleAndDept(role, department != null);

            if (ruleError != null)
                return BackWith(ruleError, false, back);

            if (oldRoles.Contains(RoleAdmin) && role != RoleAdmin &&
                (await _userManager.GetUsersInRoleAsync(RoleAdmin)).Count <= 1)
            {
                return BackWith("The system needs at least one System Administrator.", false, back);
            }

            if (oldRoles.Count > 0)
                await _userManager.RemoveFromRolesAsync(user, oldRoles);

            var added = await _userManager.AddToRoleAsync(user, role);

            if (!added.Succeeded)
            {
                // Put the old roles back so the account isn't left without one.
                await _userManager.AddToRolesAsync(user, oldRoles);
                return BackWith(string.Join(" ", added.Errors.Select(e => e.Description)), false, back);
            }

            // Move them to the chosen department (an Admin keeps any old record for history).
            if (department != null && role != RoleAdmin)
            {
                var employee = await _dbContext.Employees
                    .FirstOrDefaultAsync(e => e.ApplicationUserId == user.Id);

                if (employee == null)
                {
                    _dbContext.Employees.Add(new Employee
                    {
                        ApplicationUserId = user.Id,
                        FirstName = user.FirstName,
                        LastName = user.LastName,
                        Email = user.Email ?? "",
                        Position = RoleText(role),
                        HireDate = DateTime.Today,
                        DepartmentId = department.Id
                    });
                }
                else
                {
                    employee.DepartmentId = department.Id;
                }
            }

            // The ID's prefix follows the role (EMP-, HR-, ADM-).
            var newId = await Renumber(user, role);

            await AddLog("Role Changed",
                $"Changed {FullName(user)}'s role to {RoleText(role)}" +
                (newId == null ? "" : $" (new Employee ID {newId})"));
            await _dbContext.SaveChangesAsync();

            return BackWith($"{FullName(user)} is now {RoleText(role)}." +
                (newId == null ? "" : $" Their new Employee ID (for logging in) is {newId}."), true, back);
        }

        // =====================================================
        // EDIT DETAILS
        // POST /Admin/EditAccount/{id}
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditAccount(
            string id, string? name, string? email, string? phone,
            string? position, DateTime? hired, string? sex, int? civilStatusId, bool isSoloParent, string? back)
        {
            var user = await _userManager.FindByIdAsync(id);

            if (user == null)
                return BackWith("That account no longer exists.", false, back);

            name = (name ?? "").Trim();
            email = (email ?? "").Trim();

            if (name.Length == 0)
                return BackWith("Enter the full name.", false, back);

            if (email.Length == 0 || !new System.ComponentModel.DataAnnotations
                    .EmailAddressAttribute().IsValid(email))
                return BackWith("Enter a valid email address.", false, back);

            if (hired > DateTime.Today)
                return BackWith("The hire date can’t be in the future.", false, back);

            var other = await _userManager.FindByEmailAsync(email);

            if (other != null && other.Id != user.Id)
                return BackWith("Another account already uses that email.", false, back);

            // "Juan Dela Cruz" -> first "Juan Dela", last "Cruz".
            var lastSpace = name.LastIndexOf(' ');
            user.FirstName = lastSpace > 0 ? name[..lastSpace].Trim() : name;
            user.LastName = lastSpace > 0 ? name[(lastSpace + 1)..].Trim() : "";
            user.PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

            if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                await _userManager.SetEmailAsync(user, email);
                await _userManager.SetUserNameAsync(user, email);
            }

            var result = await _userManager.UpdateAsync(user);

            if (!result.Succeeded)
                return BackWith(string.Join(" ", result.Errors.Select(e => e.Description)), false, back);

            var employee = await _dbContext.Employees
                .FirstOrDefaultAsync(e => e.ApplicationUserId == user.Id);

            if (employee != null)
            {
                employee.FirstName = user.FirstName;
                employee.LastName = user.LastName;
                employee.Email = email;
                employee.PhoneNumber = user.PhoneNumber;

                // A head keeps "Department Head" as the position (the dashboard reads it).
                if (employee.Position != HeadPosition && !string.IsNullOrWhiteSpace(position))
                    employee.Position = position.Trim();

                if (hired.HasValue)
                    employee.HireDate = hired.Value;

                // Leave eligibility details (Maternity, Paternity, Solo Parent).
                if (Sexes.Clean(sex) is string cleanSex)
                    employee.Sex = cleanSex;

                if (CivilStatusIds.All.Any(c => c.Id == civilStatusId))
                    employee.CivilStatusId = civilStatusId;

                employee.IsSoloParent = isSoloParent;
            }

            await AddLog("Account Updated", $"Edited {FullName(user)}'s details");
            await _dbContext.SaveChangesAsync();

            return BackWith($"Details saved for {FullName(user)}.", true, back);
        }

        // =====================================================
        // SHARED HELPERS FOR THE ADMIN PAGES
        // =====================================================

        // The dark sidebar + top bar (same as the dashboard).
        private async Task UseAdminShell(string activePage)
        {
            var admin = await _userManager.GetUserAsync(User);

            ViewData["Shell"] = new ShellModel
            {
                UserName = admin == null
                    ? User.Identity?.Name ?? "Administrator"
                    : FullName(admin),
                Role = "Admin",
                RoleLabel = "System Administrator",
                ActivePage = activePage,
                Preview = false
            };
        }

        // After a form: show the message and go back to the page it came from.
        private IActionResult BackWith(string message, bool ok, string? back)
        {
            TempData[ok ? "Toast" : "Error"] = message;

            return !string.IsNullOrEmpty(back) && Url.IsLocalUrl(back)
                ? LocalRedirect(back)
                : Redirect("/Admin/UserAccounts");
        }

        private async Task<Department?> FindDepartment(string? deptId)
        {
            if (!int.TryParse(deptId, out var id))
                return null;

            return await _dbContext.Departments.FirstOrDefaultAsync(d => d.Id == id);
        }

        // Adds an Activity Log entry (saved with the next SaveChangesAsync).
        private async Task AddLog(string action, string description)
        {
            var admin = await _userManager.GetUserAsync(User);

            _dbContext.ActivityLogs.Add(new ActivityLog
            {
                Action = action,
                Description = description,
                PerformedBy = admin == null ? "Administrator" : FullName(admin),
                CreatedAt = DateTime.Now
            });
        }

        // A head who is removed or deactivated goes back to a regular Employee.
        private async Task MakeRegularEmployee(ApplicationUser user)
        {
            if (await _userManager.IsInRoleAsync(user, RoleHead))
                await _userManager.RemoveFromRoleAsync(user, RoleHead);

            if (!await _userManager.IsInRoleAsync(user, RoleEmployee))
                await _userManager.AddToRoleAsync(user, RoleEmployee);

            var employee = await _dbContext.Employees
                .FirstOrDefaultAsync(e => e.ApplicationUserId == user.Id);

            if (employee != null && employee.Position == HeadPosition)
                employee.Position = RoleEmployee;

            await Renumber(user, RoleEmployee);
        }

        // Gives the account an ID that matches its role, keeping the digits
        // when possible. Returns the new ID, or null if it didn't change.
        private async Task<string?> Renumber(ApplicationUser user, string role)
        {
            if (EmployeeIds.Fits(user.EmployeeNumber, role))
                return null;

            user.EmployeeNumber = await EmployeeIds.NewAsync(_userManager, role, user.EmployeeNumber);
            await _userManager.UpdateAsync(user);

            return user.EmployeeNumber;
        }

        private static string FullName(ApplicationUser user) =>
            (user.FirstName + " " + user.LastName).Trim();

        // Database role names -> the keys the Shyft pages use.
        private static string ToShellRole(IList<string> roles)
        {
            if (roles.Contains(RoleAdmin)) return RoleAdmin;
            if (roles.Contains(RoleHr)) return RoleHr;
            if (roles.Contains(RoleHead)) return "DeptHead";
            if (roles.Contains(RoleEmployee)) return RoleEmployee;
            return "";
        }

        private static string RoleText(string role) =>
            ShyftUi.RoleLabel(role == RoleHead ? "DeptHead" : role);

        // Every account the Admin creates starts with this password.
        private const string DefaultPassword = "12345";

        // =====================================================
        // GENERATE EMPLOYEE ID
        // Employee EMP-<6 random digits>, Department Head DMH-<6 random digits>,
        // HR HR-<6 random digits>, Admin ADM-0001... Never repeats an existing ID.
        // =====================================================

        private async Task<string?> GenerateEmployeeNumber(string role)
        {
            string[] allowedRoles =
            {
                "Admin",
                "HR",
                "DepartmentHead",
                "Employee"
            };

            if (!allowedRoles.Contains(role))
                return null;

            // EMP-123456, DMH-123456, HR-123456, ADM-0001 (see Services/EmployeeIds.cs).
            return await EmployeeIds.NewAsync(_userManager, role);
        }
    }
}
