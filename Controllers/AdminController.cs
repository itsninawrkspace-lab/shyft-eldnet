
using Employee_Leave_and_Overtime_Management_System.Models;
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
            var users = await _userManager.Users
                .OrderByDescending(u => u.Id)
                .ToListAsync();

            var employees = await _dbContext.Employees
                .Include(e => e.Department)
                .ToListAsync();

            var totalDepartments = await _dbContext.Departments.CountAsync();

            var departmentsWithoutHead = await _dbContext.Departments
                .CountAsync(d => !_dbContext.Employees.Any(e =>
                    e.DepartmentId == d.Id &&
                    e.Position == "Department Head"));

            var model = new AdminDashboardViewModel
            {
                TotalAccounts = users.Count,
                ActiveAccounts = users.Count(u =>
                    u.IsActive && u.AccountStatus == "Approved"),
                TotalDepartments = totalDepartments,
                DepartmentsWithoutHead = departmentsWithoutHead,
                PendingRegistrations = users.Count(u =>
                    u.AccountStatus == "Pending"),

                RecentAccounts = new List<AdminRecentAccountViewModel>()
            };

            foreach (var employee in employees
                .OrderByDescending(e => e.Id)
                .Take(5))
            {
                var user = employee.ApplicationUser;

                string role = "Unassigned";

                if (user != null)
                {
                    var roles = await _userManager.GetRolesAsync(user);
                    role = roles.FirstOrDefault() ?? "Unassigned";
                }

                model.RecentAccounts.Add(new AdminRecentAccountViewModel
                {
                    FullName = employee.FirstName + " " + employee.LastName,
                    Email = employee.Email,
                    Role = role,
                    Department = employee.Department?.DepartmentName ?? "Not assigned",
                    Change = "Account created",
                    Status = user?.AccountStatus ?? "Unknown"
                });
            }

            return View("Admin", model);
        }

        // =====================================================
        // USER ACCOUNTS
        // URL: /Admin/UserAccounts
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> UserAccounts()
        {
            var users = await _userManager.Users
                .OrderBy(u => u.LastName)
                .ThenBy(u => u.FirstName)
                .ToListAsync();

            var employeeRecords = await _dbContext.Employees
                .Include(e => e.Department)
                .ToListAsync();

            var model = new List<UserAccountViewModel>();

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);

                var employee = employeeRecords.FirstOrDefault(e =>
                    e.ApplicationUserId == user.Id);

                model.Add(new UserAccountViewModel
                {
                    Id = user.Id,
                    EmployeeNumber = user.EmployeeNumber ?? "Not assigned",
                    FullName = (user.FirstName + " " + user.LastName).Trim(),
                    Email = user.Email ?? "",
                    Role = roles.FirstOrDefault() ?? "Unassigned",
                    Department = employee?.Department?.DepartmentName ?? "Not assigned",
                    AccountStatus = user.AccountStatus,
                    IsActive = user.IsActive
                });
            }

            return View("UserAccounts", model);
        }

        // =====================================================
        // CREATE ACCOUNT - GET
        // URL: /Admin/CreateAccount
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> CreateAccount()
        {
            var model = new CreateAccountViewModel();

            await LoadCreateAccountDepartments(model);

            return View("CreateAccount", model);
        }

        // =====================================================
        // CREATE ACCOUNT - POST
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAccount(CreateAccountViewModel model)
        {
            var allowedRoles = new[]
            {
                "Employee",
                "DepartmentHead",
                "HR"
            };

            if (!allowedRoles.Contains(model.SelectedRole))
            {
                ModelState.AddModelError(
                    nameof(model.SelectedRole),
                    "Please select a valid role.");
            }

            var departmentExists = model.DepartmentId.HasValue &&
                await _dbContext.Departments.AnyAsync(d =>
                    d.Id == model.DepartmentId.Value);

            if (!departmentExists)
            {
                ModelState.AddModelError(
                    nameof(model.DepartmentId),
                    "Please select a valid department.");
            }

            if (model.SelectedRole == "DepartmentHead" &&
                departmentExists)
            {
                var departmentAlreadyHasHead =
                    await _dbContext.Employees.AnyAsync(e =>
                        e.DepartmentId == model.DepartmentId!.Value &&
                        e.Position == "Department Head");

                if (departmentAlreadyHasHead)
                {
                    ModelState.AddModelError(
                        nameof(model.DepartmentId),
                        "This department already has a Department Head.");
                }
            }

            if (!await _roleManager.RoleExistsAsync(model.SelectedRole))
            {
                ModelState.AddModelError(
                    nameof(model.SelectedRole),
                    "The selected role does not exist.");
            }

            if (!ModelState.IsValid)
            {
                await LoadCreateAccountDepartments(model);
                return View("CreateAccount", model);
            }

            var email = model.Email.Trim();

            var existingUser = await _userManager.FindByEmailAsync(email);

            if (existingUser != null)
            {
                ModelState.AddModelError(
                    nameof(model.Email),
                    "An account with this email already exists.");

                await LoadCreateAccountDepartments(model);
                return View("CreateAccount", model);
            }

            var employeeNumber =
                await GenerateEmployeeNumber(model.SelectedRole);

            if (employeeNumber == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Unable to generate an Employee ID. Please try again.");

                await LoadCreateAccountDepartments(model);
                return View("CreateAccount", model);
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FirstName = model.FirstName.Trim(),
                LastName = model.LastName.Trim(),
                EmployeeNumber = employeeNumber,
                IsActive = true,
                AccountStatus = "Approved",
                EmailConfirmed = false
            };

            var createResult = await _userManager.CreateAsync(
                user, model.Password);

            if (!createResult.Succeeded)
            {
                foreach (var error in createResult.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty, error.Description);
                }

                await LoadCreateAccountDepartments(model);
                return View("CreateAccount", model);
            }

            var roleResult = await _userManager.AddToRoleAsync(
                user, model.SelectedRole);

            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);

                foreach (var error in roleResult.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty, error.Description);
                }

                await LoadCreateAccountDepartments(model);
                return View("CreateAccount", model);
            }

            var employee = new Employee
            {
                ApplicationUserId = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = email,
                Position = model.SelectedRole == "DepartmentHead"
                    ? "Department Head"
                    : model.SelectedRole,
                HireDate = DateTime.Today,
                DepartmentId = model.DepartmentId!.Value
            };

            _dbContext.Employees.Add(employee);

            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch
            {
                await _userManager.RemoveFromRoleAsync(
                    user, model.SelectedRole);

                await _userManager.DeleteAsync(user);

                ModelState.AddModelError(
                    string.Empty,
                    "The employee record could not be saved. The account creation was cancelled.");

                await LoadCreateAccountDepartments(model);
                return View("CreateAccount", model);
            }

            TempData["SuccessMessage"] =
                $"Account created successfully. Employee ID: {employeeNumber}";

            return RedirectToAction(nameof(UserAccounts));
        }

        // =====================================================
        // PENDING REGISTRATIONS
        // URL: /Admin/PendingRegistrations
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> PendingRegistrations()
        {
            var users = await _userManager.Users
                .Where(u => u.AccountStatus == "Pending")
                .OrderBy(u => u.FirstName)
                .ToListAsync();

            var model = users.Select(user => new PendingUserViewModel
            {
                Id = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email ?? "",
                AccountStatus = user.AccountStatus
            }).ToList();

            return View("PendingRegistrations", model);
        }

        // =====================================================
        // APPROVE REGISTRATION - GET
        // URL: /Admin/Approve/{id}
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Approve(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var user = await _userManager.FindByIdAsync(id);

            if (user == null || user.AccountStatus != "Pending")
                return NotFound();

            var model = new AdminApprovalViewModel
            {
                UserId = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email ?? "",
                SelectedRole = "Employee"
            };

            await LoadApprovalDepartments(model);

            return View("Approve", model);
        }

        // =====================================================
        // APPROVE REGISTRATION - POST
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(AdminApprovalViewModel model)
        {
            var user = await _userManager.FindByIdAsync(model.UserId);

            if (user == null || user.AccountStatus != "Pending")
                return NotFound();

            var allowedRoles = new[]
            {
                "Employee",
                "DepartmentHead",
                "HR"
            };

            if (!allowedRoles.Contains(model.SelectedRole))
            {
                ModelState.AddModelError(
                    nameof(model.SelectedRole),
                    "Please select a valid role.");
            }

            var departmentExists = model.DepartmentId.HasValue &&
                await _dbContext.Departments.AnyAsync(d =>
                    d.Id == model.DepartmentId.Value);

            if (!departmentExists)
            {
                ModelState.AddModelError(
                    nameof(model.DepartmentId),
                    "Please select a valid department.");
            }

            if (model.SelectedRole == "DepartmentHead" &&
                departmentExists)
            {
                var departmentAlreadyHasHead =
                    await _dbContext.Employees.AnyAsync(e =>
                        e.DepartmentId == model.DepartmentId!.Value &&
                        e.Position == "Department Head");

                if (departmentAlreadyHasHead)
                {
                    ModelState.AddModelError(
                        nameof(model.DepartmentId),
                        "This department already has a Department Head.");
                }
            }

            if (!await _roleManager.RoleExistsAsync(model.SelectedRole))
            {
                ModelState.AddModelError(
                    nameof(model.SelectedRole),
                    "The selected role does not exist.");
            }

            if (!ModelState.IsValid)
            {
                await LoadApprovalDepartments(model);
                return View("Approve", model);
            }

            var employeeNumber =
                await GenerateEmployeeNumber(model.SelectedRole);

            if (employeeNumber == null)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Unable to generate an Employee ID.");

                await LoadApprovalDepartments(model);
                return View("Approve", model);
            }

            user.EmployeeNumber = employeeNumber;
            user.IsActive = true;
            user.AccountStatus = "Approved";

            var updateResult = await _userManager.UpdateAsync(user);

            if (!updateResult.Succeeded)
            {
                foreach (var error in updateResult.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty, error.Description);
                }

                await LoadApprovalDepartments(model);
                return View("Approve", model);
            }

            var roleResult = await _userManager.AddToRoleAsync(
                user, model.SelectedRole);

            if (!roleResult.Succeeded)
            {
                user.IsActive = false;
                user.AccountStatus = "Pending";
                user.EmployeeNumber = null;

                await _userManager.UpdateAsync(user);

                foreach (var error in roleResult.Errors)
                {
                    ModelState.AddModelError(
                        string.Empty, error.Description);
                }

                await LoadApprovalDepartments(model);
                return View("Approve", model);
            }

            var employee = new Employee
            {
                ApplicationUserId = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email ?? "",
                Position = model.SelectedRole == "DepartmentHead"
                    ? "Department Head"
                    : model.SelectedRole,
                HireDate = DateTime.Today,
                DepartmentId = model.DepartmentId!.Value
            };

            _dbContext.Employees.Add(employee);

            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch
            {
                await _userManager.RemoveFromRoleAsync(
                    user, model.SelectedRole);

                user.IsActive = false;
                user.AccountStatus = "Pending";
                user.EmployeeNumber = null;

                await _userManager.UpdateAsync(user);

                ModelState.AddModelError(
                    string.Empty,
                    "The employee record could not be saved. The account approval was rolled back.");

                await LoadApprovalDepartments(model);
                return View("Approve", model);
            }

            TempData["SuccessMessage"] =
                $"{user.FirstName} {user.LastName} was approved. Employee ID: {employeeNumber}";

            return RedirectToAction(nameof(UserAccounts));
        }

        // =====================================================
        // LOAD DEPARTMENTS FOR APPROVAL
        // =====================================================

        private async Task LoadApprovalDepartments(
            AdminApprovalViewModel model)
        {
            model.Departments = await _dbContext.Departments
                .OrderBy(d => d.DepartmentName)
                .Select(d => new SelectListItem
                {
                    Value = d.Id.ToString(),
                    Text = d.DepartmentName
                })
                .ToListAsync();
        }

        // =====================================================
        // LOAD DEPARTMENTS FOR CREATE ACCOUNT
        // =====================================================

        private async Task LoadCreateAccountDepartments(
            CreateAccountViewModel model)
        {
            model.Departments = await _dbContext.Departments
                .OrderBy(d => d.DepartmentName)
                .Select(d => new SelectListItem
                {
                    Value = d.Id.ToString(),
                    Text = d.DepartmentName
                })
                .ToListAsync();
        }

        // =====================================================
        // GENERATE RANDOM SIX-DIGIT EMPLOYEE ID
        // No year, no role prefix, no sequential numbering.
        // Checks all existing accounts for duplicate IDs.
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

            var existingNumbers = await _userManager.Users
                .Where(u => u.EmployeeNumber != null)
                .Select(u => u.EmployeeNumber!)
                .ToListAsync();

            var usedNumbers = existingNumbers.ToHashSet(
                StringComparer.OrdinalIgnoreCase);

            string employeeNumber;

            do
            {
                int randomNumber = RandomNumberGenerator.GetInt32(
                    100000,
                    1000000);

                employeeNumber = randomNumber.ToString();

            } while (usedNumbers.Contains(employeeNumber));

            return employeeNumber;
        }
    }
}
