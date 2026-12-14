using Employee_Leave_and_Overtime_Management_System.Helpers;
using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Models.Request;
using Employee_Leave_and_Overtime_Management_System.Services.Rules;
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
    // new migration is needed. "Mark all as read" saves the time in
    // UserPreferences (Name "NotificationsReadAt"); opening one row saves
    // "Read:<key>" for that row. That is how unread is worked out.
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
        // One notification. When the row is expanded the page shows the
        // request's progress (Steps), the reviewer's note and a few facts.
        public class Item
        {
            public Item(DateTime when, string text)
            {
                When = when;
                Text = text;
            }

            public DateTime When { get; }
            public string Text { get; }
            public string Key => When.Ticks.ToString();          // used to mark one item read
            public string? Badge { get; init; }                   // Approved, Rejected, Waiting ...
            public string? By { get; init; }                      // HR, Dept Head
            public string? Details { get; init; }                 // plain text (messages, sign-ups)
            public List<NotifStep> Steps { get; init; } = new();  // Submitted → Dept Head → HR
            public string? NoteFrom { get; init; }                // "HR", "Dept Head"
            public string? Note { get; init; }                    // the reviewer's remarks
            public List<NotifFact> Facts { get; init; } = new();  // Leave type, Dates ...
            public string? Link { get; init; }
            public string? LinkText { get; init; }

            // The letter-style top of an expanded decision:
            // "Your leave request was not approved" / "Hi Jade, your vacation leave
            // request for **Dec 13 – Dec 15, 2026** was rejected by HR."
            public string? Headline { get; init; }
            public string? IntroLead { get; init; }
            public string? IntroDates { get; init; }   // shown in bold
            public string? IntroTail { get; init; }
            public string? Reason { get; init; }       // picked from the list (Coverage conflict ...)
            public string? Closing { get; init; }      // what happened to the balance / what to do next
        }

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
            var opened = await OpenedKeys(user.Id);
            return (await ItemsFor(user, detailed: false))
                .Count(i => IsUnread(i, lastRead, opened));
        }

        public static bool IsUnread(Item i, DateTime? lastRead, HashSet<string> opened) =>
            (lastRead == null || i.When > lastRead) && !opened.Contains(i.Key);

        // Newest first, at most 50. "detailed" also builds what the expanded
        // row shows (progress, note, facts); the sidebar count doesn't need it.
        public async Task<List<Item>> ItemsFor(ApplicationUser user, bool detailed = true)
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
                    .Select(l => new Item(l.CreatedAt, $"New message from {l.PerformedBy}.")
                    {
                        Badge = "Message",
                        Details = l.Description.Substring(prefix.Length).Trim()
                    }));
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
                        $"{u.FirstName} {u.LastName} signed up and is waiting for your approval.")
                    {
                        Badge = "Sign-up",
                        Facts = new()
                        {
                            new("Name", $"{u.FirstName} {u.LastName}".Trim()),
                            new("Email", u.Email ?? "—"),
                            new("Signed up", (log?.CreatedAt ?? since).ToString("MMMM d, yyyy"))
                        },
                        Link = "/Admin/PendingRegistrations",
                        LinkText = "Review sign-ups"
                    });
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

                    items.Add(new Item(log?.CreatedAt ?? since, $"{name} has no department head yet.")
                    {
                        Badge = "Needs head",
                        Details = "Until a head is assigned, this department's requests go straight to HR.",
                        Link = "/Departments/Index",
                        LinkText = "Open Departments"
                    });
                }
            }
            else
            {
                var center = new RequestCenter(_db, _userManager);
                var employee = await center.EmployeeOfAsync(user);

                if (employee != null)
                {
                    var myName = $"{user.FirstName} {user.LastName}".Trim();

                    // Names of HR staff, to tell who made each decision.
                    var hrNames = (await _userManager.GetUsersInRoleAsync("HR"))
                        .Select(u => $"{u.FirstName} {u.LastName}".Trim())
                        .ToHashSet();

                    // Every request's history (the Activity Log rows tagged "[leave#5]" etc.).
                    var requestLogs = detailed
                        ? await _db.ActivityLogs
                            .Where(l => l.Description.Contains("#") && l.Description.Contains("["))
                            .OrderBy(l => l.CreatedAt)
                            .ToListAsync()
                        : new List<ActivityLog>();

                    // What reviewers did with my requests.
                    var mine = await center.LoadAsync(new[] { employee.Id });
                    var tags = mine.ToDictionary(r => r.Tag, r => r);

                    var types = detailed ? await _db.LeaveTypes.ToListAsync() : new List<LeaveType>();
                    var credits = detailed
                        ? await new LeaveLedger(_db).CreditsAsync(new[] { employee.Id })
                        : new List<LeaveCredit>();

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
                        var by = hrNames.Contains(log.PerformedBy) ? "HR" : "Dept Head";

                        var kindWord = r.Kind.ToLowerInvariant();   // leave | overtime | undertime
                        var byText = by == "HR" ? "HR" : "your department head";

                        var headline = badge switch
                        {
                            "Approved" => $"Your {kindWord} request was approved",
                            "Rejected" => $"Your {kindWord} request was not approved",
                            "Returned" => $"Your {kindWord} request needs changes",
                            "Recommended" => $"Your {kindWord} request moved to HR",
                            _ => $"Rejection recommended for your {kindWord} request"
                        };

                        var tail = badge switch
                        {
                            "Approved" => $" was approved by {byText}.",
                            "Rejected" => $" was rejected by {byText}.",
                            "Returned" => $" was returned for revision by {byText}.",
                            "Recommended" => " was reviewed by your department head and sent to HR for the final decision.",
                            _ => " was reviewed by your department head, who recommended rejecting it. HR makes the final decision."
                        };

                        var closing = badge switch
                        {
                            "Approved" when r.Kind == RequestRules.Leave =>
                                $"{r.Days:0.#} day{(r.Days == 1 ? "" : "s")} {(r.Days == 1 ? "was" : "were")} taken from your {r.Title.ToLowerInvariant()} balance.",
                            "Approved" => "No leave credits are used for this request.",
                            "Rejected" when r.Kind == RequestRules.Leave =>
                                "Your leave balance has not been changed. You can file a new request at any time.",
                            "Rejected" => "You can file a new request at any time.",
                            "Returned" => "Nothing has been deducted. Edit the request and submit it again.",
                            _ => "Nothing is deducted until HR approves the request."
                        };

                        var item = new Item(log.CreatedAt,
                            $"{log.PerformedBy} {what} your {r.Title.ToLowerInvariant()} request ({r.When}).")
                        {
                            Headline = headline,
                            IntroLead = $"Hi {user.FirstName}, your {r.Title.ToLowerInvariant()} request for ",
                            IntroDates = r.When,
                            IntroTail = tail,
                            Reason = RequestRules.ReasonIn(RequestCenter.Untag(log.Description)),
                            Closing = closing,
                            Badge = badge,
                            By = by,
                            Link = $"/Requests/Details/{r.Id}?kind={r.Kind}",
                            LinkText = "View request details",
                            NoteFrom = by,
                            Note = RemarksOf(log.Description),
                            Steps = detailed ? StepsOf(r, requestLogs, hrNames, log.CreatedAt) : new(),
                            Facts = detailed ? FactsOf(r, log.CreatedAt, types, credits, employee.Id) : new()
                        };

                        items.Add(item);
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
                            var facts = new List<NotifFact>
                            {
                                new("Employee", r.OwnerName),
                                new(r.Kind == "Leave" ? "Leave type" : "Request", r.Title),
                                new(r.Kind == "Leave" ? "Dates" : "Date and time", $"{r.When} ({r.Length})"),
                                new("Filed on", r.Filed.ToString("MMMM d, yyyy"))
                            };
                            if (!string.IsNullOrWhiteSpace(r.Reason)) facts.Add(new("Reason", r.Reason));

                            items.Add(new Item(r.Filed,
                                $"{r.OwnerName}'s {r.Title.ToLowerInvariant()} request ({r.When}) is waiting for your {(role == "HR" ? "decision" : "review")}.")
                            {
                                Badge = "Waiting",
                                Link = $"/Requests/Details/{r.Id}?kind={r.Kind}",
                                LinkText = role == "HR" ? "Review and decide" : "Review request",
                                Steps = detailed ? StepsOf(r, requestLogs, hrNames, DateTime.Now) : new(),
                                Facts = detailed ? facts : new()
                            });
                        }
                    }
                }
            }

            return items
                .OrderByDescending(i => i.When)
                .Take(50)
                .ToList();
        }

        // The text after "Remarks: " in a decision log, without the request tag.
        private static string? RemarksOf(string description)
        {
            var text = RequestCenter.Untag(description);
            var label = "Remarks: ";
            var at = text.IndexOf(label, StringComparison.Ordinal);
            if (at < 0) { label = "Reason: "; at = text.IndexOf(label, StringComparison.Ordinal); }   // HR rejections
            if (at < 0) return null;
            var note = text[(at + label.Length)..].Trim();
            return note.Length == 0 ? null : note;
        }

        // Submitted → Department Head → HR, as things stood at "asOf".
        // Tone: done (yellow), ok (green), bad (red), warn (orange), wait / skip (grey).
        private static List<NotifStep> StepsOf(RequestCenter.Req r, List<ActivityLog> allLogs,
                                               HashSet<string> hrNames, DateTime asOf)
        {
            var tag = r.Tag;
            var head = new NotifStep("Department Head", "Waiting for review", "wait");
            var hr = new NotifStep("HR", "Waiting for decision", "wait");

            foreach (var l in allLogs.Where(l => l.CreatedAt <= asOf && l.Description.Contains(tag)))
            {
                var isHr = hrNames.Contains(l.PerformedBy);

                if (l.Action.EndsWith(" Resubmitted"))
                {
                    head = new NotifStep("Department Head", "Waiting for review", "wait");
                    hr = new NotifStep("HR", "Waiting for decision", "wait");
                }
                else if (l.Action.EndsWith(" Not Recommended"))
                    head = new NotifStep("Department Head", "Recommended rejection", "bad");
                else if (l.Action.EndsWith(" Recommended"))
                    head = new NotifStep("Department Head", "Recommended approval", "ok");
                else if (l.Action.EndsWith(" Sent to HR"))
                    head = new NotifStep("Department Head", "Skipped · sent to HR", "skip");
                else if (l.Action.EndsWith(" Approved"))
                    hr = new NotifStep("HR", $"Approved by {l.PerformedBy}", "ok");
                else if (l.Action.EndsWith(" Rejected"))
                    hr = new NotifStep("HR", $"Rejected by {l.PerformedBy}", "bad");
                else if (l.Action.EndsWith(" Returned"))
                {
                    if (isHr) hr = new NotifStep("HR", $"Returned by {l.PerformedBy}", "warn");
                    else head = new NotifStep("Department Head", "Returned for revision", "warn");
                }
                else if (l.Action.EndsWith(" Cancelled"))
                    hr = new NotifStep("HR", "Cancelled by employee", "skip");
            }

            // HR decided without a head review (no head, head on leave, or filed by a head).
            if (head.Tone == "wait" && hr.Tone != "wait")
                head = new NotifStep("Department Head", "Not needed · went to HR", "skip");

            return new List<NotifStep>
            {
                new("Submitted", r.Filed.ToString("MMM d, yyyy"), "done"),
                head,
                hr
            };
        }

        private static List<NotifFact> FactsOf(RequestCenter.Req r, DateTime decidedOn,
                                               List<LeaveType> types, List<LeaveCredit> credits, int employeeId)
        {
            var facts = new List<NotifFact>();

            if (r.Kind == "Leave")
            {
                facts.Add(new("Leave type", r.Title));
                facts.Add(new("Dates", $"{r.When} ({r.Length})"));
                facts.Add(new("Decided on", decidedOn.ToString("MMMM d, yyyy")));

                var type = types.FirstOrDefault(t => t.Id == r.LeaveTypeId);
                if (type != null)
                {
                    var left = LeaveLedger.Of(credits, employeeId, type).Remaining;
                    facts.Add(new("Remaining balance", $"{left} day{(left == 1 ? "" : "s")} of {type.LeaveName.ToLowerInvariant()}"));
                }
            }
            else
            {
                facts.Add(new("Request", r.Title));
                facts.Add(new("Date and time", r.When));
                facts.Add(new("Length", r.Length));
                facts.Add(new("Decided on", decidedOn.ToString("MMMM d, yyyy")));
            }

            if (!string.IsNullOrWhiteSpace(r.Reason))
                facts.Add(new("Your reason", r.Reason));

            return facts;
        }

        // Items opened one by one ("Read:<key>" rows in UserPreferences).
        public async Task<HashSet<string>> OpenedKeys(string userId) =>
            (await _db.UserPreferences
                .Where(p => p.UserId == userId && p.Name.StartsWith(UserPreference.ReadPrefix))
                .Select(p => p.Name)
                .ToListAsync())
            .Select(n => n.Substring(UserPreference.ReadPrefix.Length))
            .ToHashSet();

        public async Task MarkOneRead(string userId, string key)
        {
            if (key.Length == 0 || key.Length > 30 || !key.All(char.IsDigit)) return;

            var name = UserPreference.ReadPrefix + key;
            if (await _db.UserPreferences.AnyAsync(p => p.UserId == userId && p.Name == name)) return;

            _db.UserPreferences.Add(new UserPreference { UserId = userId, Name = name, Value = "1" });
            await _db.SaveChangesAsync();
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

            // Single "opened" marks aren't needed once everything is read.
            _db.UserPreferences.RemoveRange(await _db.UserPreferences
                .Where(p => p.UserId == userId && p.Name.StartsWith(UserPreference.ReadPrefix))
                .ToListAsync());

            await _db.SaveChangesAsync();
        }
    }
}
