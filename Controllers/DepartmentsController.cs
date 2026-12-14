using Employee_Leave_and_Overtime_Management_System.Helpers;
using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Services;
using Employee_Leave_and_Overtime_Management_System.Services.Rules;
using Employee_Leave_and_Overtime_Management_System.ViewModel;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Controllers
{
    [Authorize(Roles = "Admin")]
    public class DepartmentsController : Controller
    {
        private readonly EmploymentLeaveAndOvertimeManagementDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        private const string RoleAdmin = "Admin";
        private const string RoleHead = "DepartmentHead";
        private const string RoleEmployee = "Employee";
        private const string HeadPosition = "Department Head";

        public DepartmentsController(
            EmploymentLeaveAndOvertimeManagementDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // =====================================================
        // DEPARTMENTS (new dark design, real database)
        // URL: /Departments
        // Uses the same page as the preview: Views/Pages/Departments.cshtml
        // =====================================================

        public async Task<IActionResult> Index()
        {
            var model = await BuildPage();

            await UseAdminShell();
            return View("~/Views/Pages/Departments.cshtml", model);
        }

        private async Task<DepartmentsPageModel> BuildPage()
        {
            var departments = await _context.Departments
                .Include(d => d.Employees)
                .ThenInclude(e => e.ApplicationUser)
                .OrderBy(d => d.DepartmentName)
                .ToListAsync();

            // Requests still waiting for a department head ("Pending"), per department.
            var waiting = new Dictionary<int, int>();

            void Tally(IEnumerable<int> departmentIds)
            {
                foreach (var id in departmentIds)
                    waiting[id] = waiting.GetValueOrDefault(id) + 1;
            }

            Tally(await _context.LeaveRequests
                .Where(r => r.StatusId == StatusIds.PendingHead && r.Employee != null)
                .Select(r => r.Employee!.DepartmentId).ToListAsync());
            Tally(await _context.OvertimeRequests
                .Where(r => r.StatusId == StatusIds.PendingHead && r.Employee != null)
                .Select(r => r.Employee!.DepartmentId).ToListAsync());
            Tally(await _context.UnderTimeRequest
                .Where(r => r.StatusId == StatusIds.PendingHead && r.Employee != null)
                .Select(r => r.Employee!.DepartmentId).ToListAsync());

            // Each account's role, looked up once.
            var roleOf = new Dictionary<string, IList<string>>();

            foreach (var e in departments.SelectMany(d => d.Employees))
            {
                if (e.ApplicationUser != null && !roleOf.ContainsKey(e.ApplicationUser.Id))
                    roleOf[e.ApplicationUser.Id] = await _userManager.GetRolesAsync(e.ApplicationUser);
            }

            IList<string> RolesOf(Employee e) =>
                e.ApplicationUserId != null && roleOf.TryGetValue(e.ApplicationUserId, out var r)
                    ? r
                    : new List<string>();

            bool IsHead(Employee e) =>
                e.Position == HeadPosition || RolesOf(e).Contains(RoleHead);

            var model = new DepartmentsPageModel
            {
                BaseUrl = "/Departments",
                AccountsUrl = "/Admin/UserAccounts"
            };

            var center = new RequestCenter(_context, _userManager);

            foreach (var d in departments)
            {
                var head = d.Employees.FirstOrDefault(IsHead);
                DateTime? headAway = head == null ? null : await center.OnLeaveUntilAsync(head.Id);

                // System Administrators don't belong to a department, so they aren't counted.
                var staff = d.Employees
                    .Where(e => !RolesOf(e).Contains(RoleAdmin))
                    .ToList();

                model.Departments.Add(new DeptRowModel
                {
                    Id = d.Id.ToString(),
                    Name = d.DepartmentName,
                    HeadId = head?.ApplicationUserId ?? (head == null ? null : "e" + head.Id),
                    HeadName = head == null ? null
                        : (head.FirstName + " " + head.LastName).Trim() +
                          (headAway is DateTime back ? $" (on leave until {back:MMM d})" : ""),
                    Members = staff.Count(e => e.ApplicationUser?.IsActive == true),
                    AllMembers = d.Employees.Count,
                    WaitingForHead = waiting.GetValueOrDefault(d.Id),

                    // Only regular, active Employees can become a head.
                    Candidates = staff
                        .Where(e => e.ApplicationUser?.IsActive == true &&
                                    !IsHead(e) &&
                                    RolesOf(e).Contains(RoleEmployee))
                        .OrderBy(e => e.FirstName)
                        .Select(e => new OptionModel
                        {
                            Value = e.ApplicationUserId!,
                            Text = $"{e.FirstName} {e.LastName} · {e.Position}"
                        })
                        .ToList()
                });
            }

            return model;
        }

        // POST /Departments/AddDepartment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddDepartment(string? name)
        {
            var names = await _context.Departments
                .Select(d => d.DepartmentName)
                .ToListAsync();

            var error = AdminRules.CheckName(name, names, "department");

            if (error != null)
            {
                var model = await BuildPage();
                model.NewName = name;
                model.Error = error;

                await UseAdminShell();
                return View("~/Views/Pages/Departments.cshtml", model);
            }

            var clean = name!.Trim();

            _context.Departments.Add(new Department { DepartmentName = clean });
            await AddLog("Department Added", $"Added the {clean} department");
            await _context.SaveChangesAsync();

            TempData["Toast"] = $"{clean} added. Assign a head so its requests are reviewed before HR.";
            return RedirectToAction(nameof(Index));
        }

        // POST /Departments/RenameDepartment/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RenameDepartment(int id, string? name)
        {
            var department = await _context.Departments.FirstOrDefaultAsync(d => d.Id == id);

            if (department == null)
                return Done("That department no longer exists.", false);

            var others = await _context.Departments
                .Where(d => d.Id != id)
                .Select(d => d.DepartmentName)
                .ToListAsync();

            var error = AdminRules.CheckName(name, others, "department");

            if (error != null)
                return Done(error, false);

            var oldName = department.DepartmentName;
            department.DepartmentName = name!.Trim();

            await AddLog("Department Renamed", $"Renamed {oldName} to {department.DepartmentName}");
            await _context.SaveChangesAsync();

            return Done($"{oldName} renamed to {department.DepartmentName}.", true);
        }

        // POST /Departments/DeleteDepartment/{id} (only an empty department)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteDepartment(int id)
        {
            var department = await _context.Departments
                .Include(d => d.Employees)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (department == null)
                return Done("That department no longer exists.", false);

            var error = AdminRules.CheckDeleteDepartment(
                department.DepartmentName, department.Employees.Count);

            if (error != null)
                return Done(error, false);

            _context.Departments.Remove(department);
            await AddLog("Department Deleted", $"Deleted the {department.DepartmentName} department");
            await _context.SaveChangesAsync();

            return Done($"{department.DepartmentName} deleted.", true);
        }

        // POST /Departments/AssignHead/{id}   (userId = the new head's account)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignHead(int id, string userId)
        {
            var department = await _context.Departments
                .Include(d => d.Employees)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (department == null)
                return Done("That department no longer exists.", false);

            var user = await _userManager.FindByIdAsync(userId ?? "");
            var employee = department.Employees.FirstOrDefault(e => e.ApplicationUserId == userId);

            if (user == null || employee == null || !user.IsActive ||
                !await _userManager.IsInRoleAsync(user, RoleEmployee))
            {
                return Done($"Choose an active employee from {department.DepartmentName}.", false);
            }

            // Only one head per department: the old head goes back to Employee.
            foreach (var oldHead in department.Employees.Where(e => e.Position == HeadPosition && e.Id != employee.Id).ToList())
                await MakeRegularEmployee(oldHead);

            await _userManager.RemoveFromRoleAsync(user, RoleEmployee);
            await _userManager.AddToRoleAsync(user, RoleHead);
            employee.Position = HeadPosition;

            // Heads use DMH- IDs, keeping the same digits (EMP-396243 -> DMH-396243).
            var newId = await Renumber(user, RoleHead);

            var name = (user.FirstName + " " + user.LastName).Trim();

            await AddLog("Head Assigned", $"Assigned {name} as head of {department.DepartmentName}" +
                (newId == null ? "" : $" (new Employee ID {newId})"));
            await _context.SaveChangesAsync();

            return Done($"{name} is now head of {department.DepartmentName}." +
                (newId == null ? "" : $" They now log in with {newId}."), true);
        }

        // POST /Departments/RemoveHead/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveHead(int id)
        {
            var department = await _context.Departments
                .Include(d => d.Employees)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (department == null)
                return Done("That department no longer exists.", false);

            var heads = new List<Employee>();

            foreach (var e in department.Employees)
            {
                var u = e.ApplicationUserId == null ? null : await _userManager.FindByIdAsync(e.ApplicationUserId);

                if (e.Position == HeadPosition || (u != null && await _userManager.IsInRoleAsync(u, RoleHead)))
                    heads.Add(e);
            }

            if (heads.Count == 0)
                return Done($"{department.DepartmentName} has no head.", false);

            foreach (var head in heads)
                await MakeRegularEmployee(head);

            var names = string.Join(", ", heads.Select(h => (h.FirstName + " " + h.LastName).Trim()));

            await AddLog("Head Removed", $"Removed {names} as head of {department.DepartmentName}");

            // Requests that were waiting for the head go to HR, so none get stuck.
            var admin = await _userManager.GetUserAsync(User);
            var moved = await new RequestCenter(_context, _userManager)
                .SendWaitingToHrAsync(department.Id, admin == null ? "Administrator" : (admin.FirstName + " " + admin.LastName).Trim());

            await _context.SaveChangesAsync();

            if (moved > 0)
                return Done($"{names} is no longer head of {department.DepartmentName}. {moved} request(s) that were waiting for them went to HR.", true);

            return Done($"{names} is no longer head of {department.DepartmentName} and logs in with an EMP- ID again. Its requests now go straight to HR.", true);
        }

        // ---------- helpers ----------

        private IActionResult Done(string message, bool ok)
        {
            TempData[ok ? "Toast" : "Error"] = message;
            return RedirectToAction(nameof(Index));
        }

        // Head -> regular Employee (role and position).
        private async Task MakeRegularEmployee(Employee employee)
        {
            if (employee.ApplicationUserId != null)
            {
                var user = await _userManager.FindByIdAsync(employee.ApplicationUserId);

                if (user != null)
                {
                    if (await _userManager.IsInRoleAsync(user, RoleHead))
                        await _userManager.RemoveFromRoleAsync(user, RoleHead);

                    if (!await _userManager.IsInRoleAsync(user, RoleEmployee))
                        await _userManager.AddToRoleAsync(user, RoleEmployee);

                    // Back to an EMP- ID with the same digits.
                    await Renumber(user, RoleEmployee);
                }
            }

            if (employee.Position == HeadPosition)
                employee.Position = RoleEmployee;
        }

        // Gives the account an ID that matches its role. Returns the new ID, or null.
        private async Task<string?> Renumber(ApplicationUser user, string role)
        {
            if (EmployeeIds.Fits(user.EmployeeNumber, role))
                return null;

            user.EmployeeNumber = await EmployeeIds.NewAsync(_userManager, role, user.EmployeeNumber);
            await _userManager.UpdateAsync(user);

            return user.EmployeeNumber;
        }

        private async Task UseAdminShell()
        {
            var admin = await _userManager.GetUserAsync(User);

            ViewData["Shell"] = new ShellModel
            {
                UserName = admin == null
                    ? User.Identity?.Name ?? "Administrator"
                    : (admin.FirstName + " " + admin.LastName).Trim(),
                Role = "Admin",
                RoleLabel = "System Administrator",
                ActivePage = "departments",
                Preview = false
            };
        }

        private async Task AddLog(string action, string description)
        {
            var admin = await _userManager.GetUserAsync(User);

            _context.ActivityLogs.Add(new ActivityLog
            {
                Action = action,
                Description = description,
                PerformedBy = admin == null
                    ? "Administrator"
                    : (admin.FirstName + " " + admin.LastName).Trim(),
                CreatedAt = DateTime.Now
            });
        }

        // ---------- older pages (kept so existing links still work) ----------

        // GET: Departments/Create
        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        // POST: Departments/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Department department)
        {
            department.DepartmentName =
                department.DepartmentName?.Trim() ?? string.Empty;

            if (!ModelState.IsValid)
            {
                return View(department);
            }

            bool departmentExists = await _context.Departments
                .AnyAsync(d =>
                    d.DepartmentName.ToLower() ==
                    department.DepartmentName.ToLower());

            if (departmentExists)
            {
                ModelState.AddModelError(
                    "DepartmentName",
                    "This department already exists.");

                return View(department);
            }

            _context.Departments.Add(department);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Department added successfully.";

            return RedirectToAction(nameof(Index));
        }

        // GET: Departments/Edit/5
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var department = await _context.Departments
                .FirstOrDefaultAsync(d => d.Id == id);

            if (department == null)
            {
                return NotFound();
            }

            return View(department);
        }

        // POST: Departments/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id, Department department)
        {
            if (id != department.Id)
            {
                return NotFound();
            }

            department.DepartmentName =
                department.DepartmentName?.Trim() ?? string.Empty;

            if (!ModelState.IsValid)
            {
                return View(department);
            }

            bool departmentExists = await _context.Departments
                .AnyAsync(d =>
                    d.Id != id &&
                    d.DepartmentName.ToLower() ==
                    department.DepartmentName.ToLower());

            if (departmentExists)
            {
                ModelState.AddModelError(
                    "DepartmentName",
                    "Another department already uses this name.");

                return View(department);
            }

            var existingDepartment = await _context.Departments
                .FirstOrDefaultAsync(d => d.Id == id);

            if (existingDepartment == null)
            {
                return NotFound();
            }

            existingDepartment.DepartmentName =
                department.DepartmentName;

            existingDepartment.Description =
                department.Description;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Department updated successfully.";

            return RedirectToAction(nameof(Index));
        }

        // GET: Departments/Details/5
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var department = await _context.Departments
                .Include(d => d.Employees)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (department == null)
            {
                return NotFound();
            }

            return View(department);
        }

        // GET: Departments/Delete/5
        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            var department = await _context.Departments
                .Include(d => d.Employees)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (department == null)
            {
                return NotFound();
            }

            return View(department);
        }

        // POST: Departments/DeleteConfirmed/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var department = await _context.Departments
                .Include(d => d.Employees)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (department == null)
            {
                return NotFound();
            }

            if (department.Employees != null &&
                department.Employees.Any())
            {
                TempData["ErrorMessage"] =
                    "This department cannot be deleted because it still has assigned employees.";

                return RedirectToAction(nameof(Index));
            }

            _context.Departments.Remove(department);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] =
                "Department deleted successfully.";

            return RedirectToAction(nameof(Index));
        }
    }
}
