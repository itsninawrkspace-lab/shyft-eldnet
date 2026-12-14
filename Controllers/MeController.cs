using Employee_Leave_and_Overtime_Management_System.Helpers;
using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Services;
using Employee_Leave_and_Overtime_Management_System.ViewModel;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Controllers
{
    // Pages every signed-in user has (any role), connected to the database:
    //   /Me/Profile        My Profile (view details, change email and phone)
    //   /Me/Notifications  Notifications ("Mark all as read" marks them read)
    //   /Me/About          About & Contact (also open when signed out)
    // They use the same pages as the preview (Views/Pages/...).
    [Authorize]
    public class MeController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly EmploymentLeaveAndOvertimeManagementDbContext _db;
        private readonly IConfiguration _config;

        public MeController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            EmploymentLeaveAndOvertimeManagementDbContext db,
            IConfiguration config)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _db = db;
            _config = config;
        }

        private NotificationCenter Center => new(_db, _userManager);

        // =====================================================
        // MY PROFILE
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            ViewData["Shell"] = await Center.ShellFor(user, "profile");
            ViewData["UsesDefaultPassword"] = await UsesDefaultPassword(user.Id);
            return View("~/Views/Pages/Profile.cshtml", await BuildProfile(user));
        }

        // POST /Me/ChangePassword   (any signed-in user)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(string? currentPassword, string? newPassword, string? confirmPassword)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            string? error = null;

            if (string.IsNullOrEmpty(currentPassword) || string.IsNullOrEmpty(newPassword) || string.IsNullOrEmpty(confirmPassword))
                error = "Fill in all three password fields.";
            else if (newPassword != confirmPassword)
                error = "The new password and its confirmation don’t match.";
            else if (newPassword == currentPassword)
                error = "Choose a new password that’s different from the current one.";

            if (error == null)
            {
                // Checks the current password and the password rules (8+ characters, upper, lower, number).
                var result = await _userManager.ChangePasswordAsync(user, currentPassword!, newPassword!);

                if (result.Succeeded)
                {
                    var flag = await _db.UserPreferences.FirstOrDefaultAsync(p =>
                        p.UserId == user.Id && p.Name == UserPreference.DefaultPassword);
                    if (flag != null) _db.UserPreferences.Remove(flag);

                    _db.ActivityLogs.Add(new ActivityLog
                    {
                        Action = "Account Password Changed",
                        Description = $"{user.FirstName} {user.LastName} changed their password",
                        PerformedBy = $"{user.FirstName} {user.LastName}".Trim(),
                        CreatedAt = DateTime.Now
                    });
                    await _db.SaveChangesAsync();

                    // Changing the password signs other sessions out; keep this one signed in.
                    await _signInManager.RefreshSignInAsync(user);

                    TempData["Success"] = "Your password was changed. Use the new one next time you log in.";
                    return Redirect("/Me/Profile");
                }

                error = result.Errors.Any(e => e.Code == "PasswordMismatch")
                    ? "Your current password is incorrect."
                    : string.Join(" ", result.Errors.Select(e => e.Description));
            }

            TempData["PasswordError"] = error;
            return Redirect("/Me/Profile#password");
        }

        private async Task<bool> UsesDefaultPassword(string userId) =>
            await _db.UserPreferences.AnyAsync(p => p.UserId == userId && p.Name == UserPreference.DefaultPassword);

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("Profile")]
        public async Task<IActionResult> SaveProfile(ProfileModel form)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var email = (form.Email ?? "").Trim();
            var phone = string.IsNullOrWhiteSpace(form.Phone) ? null : form.Phone.Trim();

            if (ModelState.IsValid)
            {
                var other = await _userManager.FindByEmailAsync(email);

                if (other != null && other.Id != user.Id)
                {
                    ModelState.AddModelError(nameof(form.Email), "Another account already uses that email.");
                }
                else
                {
                    var emailChanged = !string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase);

                    if (emailChanged)
                    {
                        // The email is also the log-in name.
                        await _userManager.SetEmailAsync(user, email);
                        await _userManager.SetUserNameAsync(user, email);
                    }

                    user.PhoneNumber = phone;
                    var result = await _userManager.UpdateAsync(user);

                    if (result.Succeeded)
                    {
                        var employee = await _db.Employees
                            .FirstOrDefaultAsync(e => e.ApplicationUserId == user.Id);

                        if (employee != null)
                        {
                            employee.Email = email;
                            employee.PhoneNumber = phone;
                        }

                        _db.ActivityLogs.Add(new ActivityLog
                        {
                            Action = "Account Updated",
                            Description = $"{user.FirstName} {user.LastName} updated their contact details",
                            PerformedBy = $"{user.FirstName} {user.LastName}".Trim(),
                            CreatedAt = DateTime.Now
                        });

                        await _db.SaveChangesAsync();

                        // Keeps them signed in after the log-in name changed.
                        if (emailChanged)
                            await _signInManager.RefreshSignInAsync(user);

                        TempData["Success"] = emailChanged
                            ? $"Your contact details were saved. Log in with {email} from now on."
                            : "Your contact details were saved.";

                        return RedirectToAction(nameof(Profile));
                    }

                    foreach (var error in result.Errors)
                        ModelState.AddModelError(string.Empty, error.Description);
                }
            }

            // Show the form again with the read-only details filled back in.
            var model = await BuildProfile(user);
            model.Email = form.Email ?? "";
            model.Phone = form.Phone;

            ViewData["Shell"] = await Center.ShellFor(user, "profile");
            return View("~/Views/Pages/Profile.cshtml", model);
        }

        private async Task<ProfileModel> BuildProfile(ApplicationUser user)
        {
            var role = NotificationCenter.ShellRole(await _userManager.GetRolesAsync(user));

            var employee = await _db.Employees
                .Include(e => e.Department)
                .FirstOrDefaultAsync(e => e.ApplicationUserId == user.Id);

            string? head = null;

            if (employee != null && role != "DeptHead")
            {
                head = await _db.Employees
                    .Where(e => e.DepartmentId == employee.DepartmentId &&
                                e.Position == "Department Head" &&
                                e.Id != employee.Id)
                    .Select(e => e.FirstName + " " + e.LastName)
                    .FirstOrDefaultAsync();
            }

            return new ProfileModel
            {
                Name = (user.FirstName + " " + user.LastName).Trim(),
                EmployeeId = user.EmployeeNumber ?? "—",
                RoleLabel = ShyftUi.RoleLabel(role),
                Department = role == "Admin" ? "—" : employee?.Department?.DepartmentName ?? "—",
                Position = role == "Admin" ? "System Administrator" : employee?.Position ?? "—",
                HireDate = employee?.HireDate,
                DepartmentHead = role == "Admin" || employee == null
                    ? null
                    : head ?? "None yet (your requests go straight to HR)",
                Email = user.Email ?? "",
                Phone = employee?.PhoneNumber ?? user.PhoneNumber
            };
        }

        // =====================================================
        // NOTIFICATIONS
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Notifications()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var center = Center;
            var lastRead = await center.LastRead(user.Id);
            var opened = await center.OpenedKeys(user.Id);
            var items = await center.ItemsFor(user);

            var model = new NotificationsPageModel
            {
                Items = items.Select(i => new NotificationRowModel
                {
                    Text = i.Text,
                    Ago = ShyftUi.When(i.When),
                    Unread = NotificationCenter.IsUnread(i, lastRead, opened),
                    Badge = i.Badge,
                    By = i.By,
                    Details = i.Details,
                    Link = i.Link,
                    LinkText = i.LinkText,
                    Key = i.Key,
                    Steps = i.Steps,
                    NoteFrom = i.NoteFrom,
                    Note = i.Note,
                    Facts = i.Facts,
                    Thread = i.Thread,
                    ReplyUrl = i.ReplyUrl,
                    Headline = i.Headline,
                    IntroLead = i.IntroLead,
                    IntroDates = i.IntroDates,
                    IntroTail = i.IntroTail,
                    Reason = i.Reason,
                    Closing = i.Closing
                }).ToList(),
                MarkReadUrl = "/Me/MarkAllRead",
                ReadOneUrl = "/Me/ReadNotification"
            };

            // They stay unread until "Mark all as read" is clicked.
            ViewData["Shell"] = await center.ShellFor(user, "notifications");

            return View("~/Views/Pages/Notifications.cshtml", model);
        }

        // POST /Me/MarkAllRead
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllRead()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            await Center.MarkAllRead(user.Id);
            return Redirect("/Me/Notifications");
        }

        // POST /Me/ReadNotification   key = the opened row (sent by the page's script)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReadNotification(string? key)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            await Center.MarkOneRead(user.Id, key ?? "");
            return Ok();
        }

        // =====================================================
        // LEAVE BALANCE (anyone who files leave; not the Admin)
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Balance()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            if (await _userManager.IsInRoleAsync(user, "Admin"))
                return Redirect("/Admin/Index");

            var year = DateTime.Today.Year;
            var yearStart = new DateTime(year, 1, 1);
            var nextYear = yearStart.AddYears(1);

            var employee = await _db.Employees
                .FirstOrDefaultAsync(e => e.ApplicationUserId == user.Id)
                ?? await _db.Employees.FirstOrDefaultAsync(e => e.Email == user.Email);

            var model = new BalancePageModel { Year = year };

            var types = await _db.LeaveTypes.OrderBy(t => t.LeaveName).ToListAsync();

            if (employee == null)
            {
                TempData["Toast"] = "Your account isn’t linked to a department yet. Ask the System Administrator.";
            }
            else
            {
                var credits = await new LeaveLedger(_db).CreditsAsync(new[] { employee.Id }, year);

                var leave = await _db.LeaveRequests
                    .Include(r => r.LeaveType)
                    .Where(r => r.EmployeeId == employee.Id &&
                                r.StartDate < nextYear && r.EndDate >= yearStart)
                    .ToListAsync();

                // Working days: weekends and holidays don't count.
                var holidays = (await _db.Holidays.Select(h => h.Date).ToListAsync()).Select(d => d.Date).ToHashSet();
                decimal Days(DateTime from, DateTime to) =>
                    Services.Rules.LeaveRules.WorkingDays(from, to, holidays);

                // Only the leave types this employee may file (e.g. no Paternity for women).
                foreach (var type in types.Where(t => Services.Rules.LeaveRules.IsEligible(t, employee)))
                {
                    var (credited, remaining) = LeaveLedger.Of(credits, employee.Id, type);
                    var approved = leave
                        .Where(r => r.LeaveTypeId == type.Id && r.Status == "Approved")
                        .Sum(r => Days(r.StartDate, r.EndDate));

                    model.Rows.Add(new BalanceRowModel
                    {
                        Name = type.LeaveName,
                        // No credits yet for the year: the leave type's default days.
                        Credits = credited,
                        Used = credits.Any(c => c.EmployeeId == employee.Id && c.LeaveTypeId == type.Id)
                            ? credited - remaining
                            : approved,
                        Pending = leave
                            .Where(r => r.LeaveTypeId == type.Id && r.Status.StartsWith("Pending"))
                            .Sum(r => Days(r.StartDate, r.EndDate))
                    });
                }

                var taken = leave
                    .Where(r => r.Status == "Approved")
                    .OrderByDescending(r => r.StartDate)
                    .ToList();

                model.TakenDays = taken.Sum(r => Days(r.StartDate, r.EndDate));
                model.Taken = taken.Select(r => new BalanceTakenModel
                {
                    Id = r.Id,
                    Type = r.LeaveType?.LeaveName ?? "Leave",
                    When = r.StartDate.Date == r.EndDate.Date
                        ? r.StartDate.ToString("MMM d, yyyy")
                        : $"{r.StartDate:MMM d} – {r.EndDate:MMM d, yyyy}",
                    Length = ShyftUi.Plural(Days(r.StartDate, r.EndDate), "day"),
                    ApprovedBy = "HR"
                }).ToList();
            }

            model.TotalCredits = model.Rows.Sum(r => r.Credits);
            model.TotalUsed = model.Rows.Sum(r => r.Used);
            model.TotalPending = model.Rows.Sum(r => r.Pending);

            ViewData["Shell"] = await Center.ShellFor(user, "balance");
            return View("~/Views/Pages/Balance.cshtml", model);
        }

        // =====================================================
        // ABOUT & CONTACT (signed in or not)
        // =====================================================

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> About()
        {
            ViewData["LoginUrl"] = "/Account/Login";
            return View("~/Views/Pages/About.cshtml", await BuildAbout(null));
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [ActionName("About")]
        public async Task<IActionResult> SendContact([Bind(Prefix = "Form")] ContactForm form)
        {
            var topic = ContactForm.Topics.FirstOrDefault(t => t.Value == form.Topic);

            if (topic.Value == null)
                ModelState.AddModelError("Form.Topic", "Choose what your message is about.");

            if (!ModelState.IsValid)
            {
                ViewData["LoginUrl"] = "/Account/Login";
                return View("~/Views/Pages/About.cshtml", await BuildAbout(form));
            }

            // Saved as a ContactMessage: HR or the System Administrator sees it in
            // their Notifications and replies there; the reply shows in the
            // sender's Notifications (if they have an account).
            var email = form.Email.Trim();
            var sender = User.Identity?.IsAuthenticated == true
                ? await _userManager.GetUserAsync(User)
                : await _userManager.FindByEmailAsync(email);

            var body = form.Message.Trim();
            _db.ContactMessages.Add(new ContactMessage
            {
                SenderUserId = sender?.Id,
                SenderName = form.Name.Trim().Length > 100 ? form.Name.Trim()[..100] : form.Name.Trim(),
                SenderEmail = email.Length > 256 ? email[..256] : email,
                Topic = topic.Value!,
                SentToRole = topic.SentTo == "HR" ? "HR" : "Admin",
                Body = body.Length > 1000 ? body[..1000] : body,
                SentAt = DateTime.Now
            });

            _db.ActivityLogs.Add(new ActivityLog
            {
                Action = "Contact Message Sent",
                Description = $"{form.Name.Trim()} sent a message to {topic.SentTo} about \"{topic.Label}\"",
                PerformedBy = form.Name.Trim().Length > 150 ? form.Name.Trim()[..150] : form.Name.Trim(),
                CreatedAt = DateTime.Now
            });

            await _db.SaveChangesAsync();

            TempData["ContactSent"] = sender != null
                ? $"Message sent to {(topic.SentTo == "HR" ? "HR" : "the System Administrator")}. Their reply will show in your Notifications."
                : $"Message sent to {(topic.SentTo == "HR" ? "HR" : "the System Administrator")}. They’ll reply to {email}.";

            return Redirect("/Me/About#contact");
        }

        // POST /Me/ReplyContact/5   body = the reply (System Administrator or HR)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReplyContact(int id, string? body)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var message = await _db.ContactMessages.FindAsync(id);
            var roles = await _userManager.GetRolesAsync(user);

            // Only the role the message was sent to can reply.
            if (message == null || !roles.Contains(message.SentToRole))
            {
                TempData["Toast"] = "That message isn’t available.";
                return Redirect("/Me/Notifications");
            }

            body = (body ?? "").Trim();
            if (body.Length == 0)
            {
                TempData["Toast"] = "Write a reply first.";
                return Redirect("/Me/Notifications");
            }

            _db.ContactReplies.Add(new ContactReply
            {
                ContactMessageId = message.Id,
                RepliedById = user.Id,
                Body = body.Length > 1000 ? body[..1000] : body,
                RepliedAt = DateTime.Now
            });
            _db.ActivityLogs.Add(new ActivityLog
            {
                Action = "Contact Message Replied",
                Description = $"Replied to {message.SenderName}'s message",
                PerformedBy = $"{user.FirstName} {user.LastName}".Trim(),
                CreatedAt = DateTime.Now
            });
            await _db.SaveChangesAsync();

            TempData["Toast"] = message.SenderUserId != null
                ? $"Reply sent. {message.SenderName} will see it in their Notifications."
                : $"Reply saved. {message.SenderName} has no Shyft account, so also email them at {message.SenderEmail}.";
            return Redirect("/Me/Notifications");
        }

        private async Task<AboutPageModel> BuildAbout(ContactForm? form)
        {
            var user = User.Identity?.IsAuthenticated == true
                ? await _userManager.GetUserAsync(User)
                : null;

            var model = new AboutPageModel
            {
                About = _config.GetSection("About").Get<AboutSettings>() ?? new AboutSettings(),
                SignedIn = user != null,
                Form = form ?? new ContactForm(),
                PostUrl = "/Me/About"
            };

            if (user != null)
            {
                // Fill in who is writing.
                if (form == null)
                {
                    model.Form.Name = (user.FirstName + " " + user.LastName).Trim();
                    model.Form.Email = user.Email ?? "";
                }

                ViewData["Shell"] = await Center.ShellFor(user, "about");
            }

            return model;
        }
    }
}
