using Employee_Leave_and_Overtime_Management_System.Helpers;
using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Models.Request;
using Employee_Leave_and_Overtime_Management_System.ViewModel;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Services
{
    // Notifications for the real (database) pages.
    //
    // There is no Notifications table: each notification is built from data
    // that already exists (Activity Log entries and request statuses), so no
    // new migration is needed. The time a user last opened the Notifications
    // page is kept in UserPreferences (Name "NotificationsReadAt"), which is how
    // "new" / unread is worked out.
    //
    // Created with `new NotificationCenter(db, userManager)`, so nothing has
    // to be registered in Program.cs.
    public class NotificationCenter
    {
        // Activity Log action used for messages sent from the About & Contact page.
        public const string ContactAction = "Contact Message";

        private readonly EmploymentLeaveAndOvertimeManagementDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public NotificationCenter(
            EmploymentLeaveAndOvertimeManagementDbContext db,
            UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        // Badge: Approved / Rejected / Returned / Recommended / Waiting / Message ...
        // By: who did it ("HR", "Dept Head"). Details: shown when the row is expanded.
        // Link: the request (or page) the notification is about.
        public record Item(DateTime When, string Text, string? Badge = null, string? By = null,
                           string? Details = null, string? Link = null);

        // Role names in the database -> the keys the Shyft pages use.
        public static string ShellRole(IList<string> roles)
        {
            if (roles.Contains("Admin")) return "Admin";
            if (roles.Contains("HR")) return "HR";
            if (roles.Contains("DepartmentHead")) return "DeptHead";
            return "Employee";
        }

        // The sidebar + top bar for any signed-in user.
        public async Task<ShellModel> ShellFor(ApplicationUser user, string activePage)
        {
            var role = ShellRole(await _userManager.GetRolesAsync(user));

            var department = role == "Admin"
                ? null
                : await _db.Employees
                    .Where(e => e.ApplicationUserId == user.Id && e.Department != null)
                    .Select(e => e.Department!.DepartmentName)
                    .FirstOrDefaultAsync();

            return new ShellModel
            {
                UserName = (user.FirstName + " " + user.LastName).Trim(),
                Role = role,
                RoleLabel = ShyftUi.RoleLabel(role),
                DeptName = department,
                ActivePage = activePage,
                Preview = false,
                UnreadNotifications = await UnreadCount(user)
            };
        }

        public async Task<int> UnreadCount(ApplicationUser user)
        {
            var lastRead = await LastRead(user.Id);
            return (await ItemsFor(user)).Count(i => lastRead == null || i.When > lastRead);
        }

        // Newest first, at most 50.
        public async Task<List<Item>> ItemsFor(ApplicationUser user)
        {
            var role = ShellRole(await _userManager.GetRolesAsync(user));
            var since = DateTime.Now.AddDays(-60);
            var items = new List<Item>();

            // Messages from About & Contact, sent to this role.
            var to = role == "HR" ? "HR" : role == "Admin" ? "System Administrator" : null;

            if (to != null)
            {
                var prefix = "To " + to + ":";

                items.AddRange((await _db.ActivityLogs
                        .Where(l => l.Action == ContactAction &&
                                    l.Description.StartsWith(prefix) &&
                                    l.CreatedAt >= since)
                        .ToListAsync())
                    .Select(l => new Item(l.CreatedAt,
                        $"New message from {l.PerformedBy}.",
                        Badge: "Message",
                        Details: l.Description.Substring(prefix.Length).Trim())));
            }

            if (role == "Admin")
            {
                // Sign-ups that still need a decision.
                var pending = await _userManager.Users
                    .Where(u => u.AccountStatus == "Pending")
                    .ToListAsync();

                var signUps = await _db.ActivityLogs
                    .Where(l => l.Action == "New Account Registration" && l.CreatedAt >= since)
                    .ToListAsync();

                foreach (var u in pending)
                {
                    var log = signUps.FirstOrDefault(l => l.PerformedBy == u.Email);

                    items.Add(new Item(log?.CreatedAt ?? since,
                        $"{u.FirstName} {u.LastName} signed up and is waiting for your approval.",
                        Badge: "Sign-up",
                        Details: $"Email: {u.Email}. Open User Accounts → Registrations to approve or reject it.",
                        Link: "/Admin/PendingRegistrations"));
                }

                // Departments that still need a head.
                var added = await _db.ActivityLogs
                    .Where(l => l.Action == "Department Added" || l.Action == "Head Removed")
                    .ToListAsync();

                var noHead = await _db.Departments
                    .Where(d => !d.Employees.Any(e => e.Position == "Department Head"))
                    .Select(d => d.DepartmentName)
                    .ToListAsync();

                foreach (var name in noHead)
                {
                    var log = added
                        .Where(l => l.Description.Contains(name))
                        .OrderByDescending(l => l.CreatedAt)
                        .FirstOrDefault();

                    items.Add(new Item(log?.CreatedAt ?? since,
                        $"{name} has no department head yet.",
                        Badge: "Needs head",
                        Details: "Until a head is assigned, this department's requests go straight to HR.",
                        Link: "/Departments/Index"));
                }
            }
            else
            {
                var center = new RequestCenter(_db, _userManager);
                var employee = await center.EmployeeOfAsync(user);

                if (employee != null)
                {
                    var myName = $"{user.FirstName} {user.LastName}".Trim();

                    // What reviewers did with my requests (from the Activity Log).
                    var mine = await center.LoadAsync(new[] { employee.Id });
                    var tags = mine.ToDictionary(r => r.Tag, r => r);

                    // Names of HR staff, to tell who made each decision.
                    var hrNames = (await _userManager.GetUsersInRoleAsync("HR"))
                        .Select(u => $"{u.FirstName} {u.LastName}".Trim())
                        .ToHashSet();

                    var decisions = await _db.ActivityLogs
                        .Where(l => l.CreatedAt >= since && l.PerformedBy != myName &&
                                    (l.Action.EndsWith(" Approved") || l.Action.EndsWith(" Rejected") ||
                                     l.Action.EndsWith(" Returned") || l.Action.EndsWith(" Recommended") ||
                                     l.Action.EndsWith(" Not Recommended")))
                        .ToListAsync();

                    foreach (var log in decisions)
                    {
                        var hit = tags.Keys.FirstOrDefault(t => log.Description.Contains(t));
                        if (hit == null) continue;

                        var r = tags[hit];
                        var notRec = log.Action.EndsWith(" Not Recommended");
                        var rec = !notRec && log.Action.EndsWith(" Recommended");
                        var what = notRec ? "recommended rejecting"
                                 : rec ? "reviewed and sent to HR"
                                 : log.Action.EndsWith(" Approved") ? "approved"
                                 : log.Action.EndsWith(" Rejected") ? "rejected"
                                 : "returned for revision";
                        var badge = notRec ? "Not Recommended"
                                  : rec ? "Recommended"
                                  : log.Action.EndsWith(" Approved") ? "Approved"
                                  : log.Action.EndsWith(" Rejected") ? "Rejected"
                                  : "Returned";

                        items.Add(new Item(log.CreatedAt,
                            $"{log.PerformedBy} {what} your {r.Title.ToLowerInvariant()} request ({r.When}).",
                            Badge: badge,
                            By: hrNames.Contains(log.PerformedBy) ? "HR" : "Dept Head",
                            Details: RequestCenter.Untag(log.Description) +
                                     (string.IsNullOrWhiteSpace(r.Reason) ? "" : $"\nYour reason: {r.Reason}"),
                            Link: $"/Requests/Details/{r.Id}?kind={r.Kind}"));
                    }

                    // Requests waiting for me to review.
                    if (role == "DeptHead" || role == "HR")
                    {
                        var team = role == "DeptHead"
                            ? await _db.Employees.Where(e => e.DepartmentId == employee.DepartmentId).Select(e => e.Id).ToListAsync()
                            : null;

                        var waitingStatus = role == "DeptHead" ? "Pending" : "Pending HR Review";

                        foreach (var r in (await center.LoadAsync(team))
                                     .Where(r => r.Status == waitingStatus && r.Employee.Id != employee.Id && r.Filed >= since))
                        {
                            items.Add(new Item(r.Filed,
                                $"{r.OwnerName}'s {r.Title.ToLowerInvariant()} request ({r.When}) is waiting for your {(role == "HR" ? "decision" : "review")}.",
                                Badge: "Waiting",
                                Details: $"{r.Title} · {r.When} · {r.Length}" +
                                         (string.IsNullOrWhiteSpace(r.Reason) ? "" : $"\nReason: {r.Reason}"),
                                Link: $"/Requests/Details/{r.Id}?kind={r.Kind}"));
                        }
                    }
                }
            }

            return items
                .OrderByDescending(i => i.When)
                .Take(50)
                .ToList();
        }

        public async Task<DateTime?> LastRead(string userId)
        {
            var value = await _db.UserPreferences
                .Where(p => p.UserId == userId && p.Name == UserPreference.NotificationsReadAt)
                .Select(p => p.Value)
                .FirstOrDefaultAsync();

            return DateTime.TryParse(value, null,
                System.Globalization.DateTimeStyles.RoundtripKind, out var when)
                ? when
                : null;
        }

        public async Task MarkAllRead(string userId)
        {
            var pref = await _db.UserPreferences.FirstOrDefaultAsync(p =>
                p.UserId == userId && p.Name == UserPreference.NotificationsReadAt);

            if (pref == null)
            {
                pref = new UserPreference { UserId = userId, Name = UserPreference.NotificationsReadAt };
                _db.UserPreferences.Add(pref);
            }

            pref.Value = DateTime.Now.ToString("o");
            await _db.SaveChangesAsync();
        }
    }
}
