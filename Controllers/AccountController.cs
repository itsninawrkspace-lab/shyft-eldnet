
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

            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "Invalid Employee ID or password.");
                return View(model);
            }

            // Deactivated (or never approved): say so, but only to someone who
            // knows the password, so the page can't be used to find valid IDs.
            if (!user.IsActive || user.AccountStatusId != AccountStatusIds.Approved)
            {
                ModelState.AddModelError(string.Empty,
                    await _userManager.CheckPasswordAsync(user, model.Password)
                        ? "This account is deactivated. Please contact your System Administrator."
                        : "Invalid Employee ID or password.");

                return View(model);
            }

            var result = await _signInManager.PasswordSignInAsync(
                user,
                model.Password,
                isPersistent: false,   // no "Remember me": signed out when the browser closes
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                // First login (still on the default password from the System
                // Administrator): set a new password before anything else.
                if (await UsesDefaultPassword(user.Id))
                    return RedirectToAction(nameof(FirstPassword));

                if (await DashboardFor(user) is IActionResult dashboard)
                    return dashboard;

                await _signInManager.SignOutAsync();

                ModelState.AddModelError(
                    string.Empty,
                    "Your account does not have an assigned system role.");

                return View(model);
            }

            if (result.IsLockedOut)
            {
                // 5 wrong passwords lock the account for 15 minutes (Program.cs).
                var minutes = user.LockoutEnd is DateTimeOffset until
                    ? Math.Max(1, (int)Math.Ceiling((until - DateTimeOffset.UtcNow).TotalMinutes))
                    : 15;

                ModelState.AddModelError(
                    string.Empty,
                    $"Too many wrong passwords. Your account is locked for {minutes} more minute{(minutes == 1 ? "" : "s")}.");
            }
            else
            {
                var left = Math.Max(0, 5 - user.AccessFailedCount);

                ModelState.AddModelError(
                    string.Empty,
                    left is > 0 and < 5
                        ? $"Invalid Employee ID or password. {left} tr{(left == 1 ? "y" : "ies")} left before your account is locked for 15 minutes."
                        : "Invalid Employee ID or password.");
            }

            return View(model);
        }

        // =========================
        // REGISTRATION (turned off)
        // Only the System Administrator creates accounts (User Accounts page),
        // so the old sign-up page just goes back to the login page.
        // =========================

        [HttpGet]
        [HttpPost]
        public IActionResult Register()
        {
            TempData["ErrorMessage"] = "Accounts are created by the System Administrator. Ask them for your Employee ID.";
            return RedirectToAction(nameof(Login));
        }

        // =========================
        // FIRST LOGIN: SET YOUR OWN PASSWORD
        // GET/POST /Account/FirstPassword
        // A new account starts with the default password; the user must
        // replace it before reaching their dashboard (Program.cs also sends
        // every other page here until it's done).
        // =========================

        [HttpGet]
        public async Task<IActionResult> FirstPassword()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            if (!await UsesDefaultPassword(user.Id))
                return await DashboardFor(user) ?? RedirectToAction(nameof(Login));

            ViewData["Name"] = user.FirstName;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> FirstPassword(string? newPassword, string? confirmPassword)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction(nameof(Login));

            if (!await UsesDefaultPassword(user.Id))
                return await DashboardFor(user) ?? RedirectToAction(nameof(Login));

            ViewData["Name"] = user.FirstName;
            var errors = new List<string>();

            if (string.IsNullOrEmpty(newPassword) || string.IsNullOrEmpty(confirmPassword))
                errors.Add("Fill in both password fields.");
            else if (newPassword != confirmPassword)
                errors.Add("The two passwords don’t match.");
            else if (await _userManager.CheckPasswordAsync(user, newPassword))
                errors.Add("Choose a password that’s different from the default one.");
            else
            {
                // The password rules (8+ characters, upper, lower, number) are checked
                // first, so the old password is only removed when the new one is valid.
                foreach (var validator in _userManager.PasswordValidators)
                {
                    var check = await validator.ValidateAsync(_userManager, user, newPassword);
                    errors.AddRange(check.Errors.Select(e => e.Description));
                }
            }

            if (errors.Count > 0)
            {
                ViewData["Error"] = string.Join(" ", errors.Distinct());
                return View();
            }

            await _userManager.RemovePasswordAsync(user);
            var added = await _userManager.AddPasswordAsync(user, newPassword!);

            if (!added.Succeeded)
            {
                ViewData["Error"] = string.Join(" ", added.Errors.Select(e => e.Description));
                return View();
            }

            var flag = await _dbContext.UserPreferences.FirstOrDefaultAsync(p =>
                p.UserId == user.Id && p.Name == UserPreference.DefaultPassword);
            if (flag != null) _dbContext.UserPreferences.Remove(flag);

            _dbContext.ActivityLogs.Add(new ActivityLog
            {
                Action = "Account Password Changed",
                Description = $"{user.FirstName} {user.LastName} set their own password at first login",
                PerformedBy = $"{user.FirstName} {user.LastName}".Trim(),
                CreatedAt = DateTime.Now
            });
            await _dbContext.SaveChangesAsync();

            // A new password changes the security stamp; keep this session signed in.
            await _signInManager.RefreshSignInAsync(user);

            TempData["Toast"] = "Your password is set. Welcome to Shyft!";
            return await DashboardFor(user) ?? RedirectToAction(nameof(Login));
        }

        // The dashboard for the user's role, or null if they have no role.
        private async Task<IActionResult?> DashboardFor(ApplicationUser user)
        {
            if (await _userManager.IsInRoleAsync(user, "Admin")) return RedirectToAction("Index", "Admin");
            if (await _userManager.IsInRoleAsync(user, "HR")) return RedirectToAction("Index", "HR");
            if (await _userManager.IsInRoleAsync(user, "DepartmentHead")) return RedirectToAction("Index", "DepartmentHead");
            if (await _userManager.IsInRoleAsync(user, "Employee")) return RedirectToAction("Index", "Dashboard");
            return null;
        }

        private Task<bool> UsesDefaultPassword(string userId) =>
            _dbContext.UserPreferences.AnyAsync(p => p.UserId == userId && p.Name == UserPreference.DefaultPassword);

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
