
using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.ViewModels;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly EmploymentLeaveAndOvertimeManagementDbContext _dbContext;

        public AccountController(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            EmploymentLeaveAndOvertimeManagementDbContext dbContext)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _dbContext = dbContext;
        }

        // =========================
        // LOGIN
        // =========================

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var employeeId = model.LoginIdentifier.Trim().ToUpperInvariant();

            var matches = await _userManager.Users
                .Where(u => u.EmployeeNumber == employeeId)
                .Take(2)
                .ToListAsync();

            // Typed only the digits (e.g. 396243): find EMP-396243 or DMH-396243,
            // and accounts that still have the old digits-only ID.
            if (matches.Count == 0 && employeeId.Length == 6 && employeeId.All(char.IsDigit))
            {
                matches = await _userManager.Users
                    .Where(u => u.EmployeeNumber == "EMP-" + employeeId ||
                                u.EmployeeNumber == "DMH-" + employeeId)
                    .Take(2)
                    .ToListAsync();
            }

            var user = matches.Count == 1 ? matches[0] : null;

            if (user == null ||
                !user.IsActive ||
                user.AccountStatus != "Approved")
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Invalid Employee ID or password, or your account is not yet approved.");

                return View(model);
            }

            var result = await _signInManager.PasswordSignInAsync(
                user,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                if (await _userManager.IsInRoleAsync(user, "Admin"))
                    return RedirectToAction("Index", "Admin");

                if (await _userManager.IsInRoleAsync(user, "HR"))
                    return RedirectToAction("Index", "HR");

                if (await _userManager.IsInRoleAsync(user, "DepartmentHead"))
                    return RedirectToAction("Index", "DepartmentHead");

                if (await _userManager.IsInRoleAsync(user, "Employee"))
                    return RedirectToAction("Index", "Dashboard");

                await _signInManager.SignOutAsync();

                ModelState.AddModelError(
                    string.Empty,
                    "Your account does not have an assigned system role.");

                return View(model);
            }

            if (result.IsLockedOut)
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Your account is temporarily locked.");
            }
            else
            {
                ModelState.AddModelError(
                    string.Empty,
                    "Invalid Employee ID or password.");
            }

            return View(model);
        }

        // =========================
        // REGISTRATION
        // =========================

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            // Check whether the administrator has disabled registration.
            var registrationSetting = await _dbContext.SystemSettings
                .FirstOrDefaultAsync(s =>
                    s.SettingKey == "AllowNewRegistrations");

            if (registrationSetting != null &&
                bool.TryParse(registrationSetting.SettingValue, out bool allowed) &&
                !allowed)
            {
                TempData["ErrorMessage"] =
                    "New registrations are currently disabled by the administrator.";

                return RedirectToAction(nameof(Login));
            }

            if (!ModelState.IsValid)
                return View(model);

            var user = new ApplicationUser
            {
                UserName = model.Email.Trim(),
                Email = model.Email.Trim(),
                FirstName = model.FirstName.Trim(),
                LastName = model.LastName.Trim(),

                // Admin assigns the employee number during approval.
                EmployeeNumber = null,

                // New registrations must wait for approval.
                IsActive = false,
                AccountStatus = "Pending"
            };

            var result = await _userManager.CreateAsync(
                user,
                model.Password);

            if (result.Succeeded)
            {
                _dbContext.ActivityLogs.Add(new ActivityLog
                {
                    Action = "New Account Registration",
                    Description = $"Registration submitted by {user.FirstName} {user.LastName}. Awaiting administrator approval.",
                    PerformedBy = user.Email ?? "New User",
                    CreatedAt = DateTime.Now
                });

                await _dbContext.SaveChangesAsync();

                TempData["SuccessMessage"] =
                    "Registration submitted successfully. Please wait for Administrator approval.";

                return RedirectToAction(nameof(Login));
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(
                    string.Empty,
                    error.Description);
            }

            return View(model);
        }

        // =========================
        // LOGOUT
        // =========================

        // No anti-forgery check here on purpose: the token in an older open page
        // (e.g. after logging in as someone else in another tab) no longer
        // matches, which made Sign Out fail with "HTTP ERROR 400". Signing
        // someone out is harmless, so it's allowed from any page (GET or POST).
        [HttpGet]
        [HttpPost]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();

            return RedirectToAction(
                nameof(Login),
                "Account");
        }
    }
}
