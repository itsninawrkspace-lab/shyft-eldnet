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
            // Used to mark one item read. Times are saved to the minute, so two items
            // from the same minute would share a time; the text tells them apart.
            public string Key => $"{When.Ticks}-{TextHash(Text):x8}";

            // A fixed hash (FNV-1a): string.GetHashCode() changes every time the app starts.
            private static uint TextHash(string s)
            {
                uint h = 2166136261;
                foreach (var c in s) { h ^= c; h *= 16777619; }
                return h;
            }
            public string? Badge { get; init; }                   // Approved, Rejected, Waiting ...
            public string? By { get; init; }                      // HR, Dept Head
            public string? Details { get; init; }                 // plain text (messages, sign-ups)
            public List<NotifStep> Steps { get; init; } = new();  // Submitted → Dept Head → HR
            public string? NoteFrom { get; init; }                // "HR", "Dept Head"
            public string? Note { get; init; }                    // the reviewer's remarks
            public List<NotifFact> Facts { get; init; } = new();  // Leave type, Dates ...
            public string? Link { get; init; }
            public string? LinkText { get; init; }
            public List<NotifReply> Thread { get; init; } = new();   // contact message + replies
            public string? ReplyUrl { get; init; }                   // where the reply box posts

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

            // Messages from About & Contact sent to this role (System Administrator or HR),
            // with a reply box.
            var toRole = role == "HR" ? "HR" : role == "Admin" ? "Admin" : null;

            if (toRole != null)
            {
                var inbox = await _db.ContactMessages
                    .Include(m => m.Replies).ThenInclude(r => r.RepliedBy)
                    .Where(m => m.SentToRole == toRole && m.SentAt >= since)
                    .ToListAsync();

                foreach (var m in inbox)
                {
                    var topic = ContactTopic(m.Topic);
                    items.Add(new Item(m.SentAt, $"New message from {m.SenderName} about “{topic}”.")
                    {
                        Badge = m.Replies.Any() ? "Replied" : "Message",
                        Facts = new()
                        {
                            new("From", m.SenderName),
                            new("Email", m.SenderEmail),
                            new("Account", m.SenderUserId == null ? "No Shyft account (reply by email too)" : "Has a Shyft account (sees replies in Notifications)")
                        },
                        Thread = ThreadOf(m, user.Id),
                        ReplyUrl = $"/Me/ReplyContact/{m.Id}"
                    });
                }
            }

            // Replies to messages this user sent (any role).
            var replies = await _db.ContactReplies
                .Include(r => r.RepliedBy)
                .Include(r => r.ContactMessage).ThenInclude(m => m!.Replies).ThenInclude(x => x.RepliedBy)
                .Where(r => r.RepliedAt >= since && r.ContactMessage != null &&
                            (r.ContactMessage.SenderUserId == user.Id || r.ContactMessage.SenderEmail == user.Email) &&
                            r.RepliedById != user.Id)
                .ToListAsync();

            foreach (var r in replies)
            {
                var m = r.ContactMessage!;
                var by = r.RepliedBy == null ? "Shyft" : $"{r.RepliedBy.FirstName} {r.RepliedBy.LastName}".Trim();
                var fromWho = m.SentToRole == "HR" ? "HR" : "System Administrator";

                items.Add(new Item(r.RepliedAt, $"{by} ({fromWho}) replied to your message about “{ContactTopic(m.Topic)}”.")
                {
                    Badge = "Reply",
                    Thread = ThreadOf(m, user.Id),
                    Link = "/Me/About#contact",
                    LinkText = "Send another message"
                });
            }

            if (role == "Admin")
            {
                // (No sign-ups to approve: the System Administrator creates every account.)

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
                        .OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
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
                    // HR staff, to tell who made each decision.
                    var hrIds = (await _userManager.GetUsersInRoleAsync("HR"))
                        .Select(u => u.Id)
                        .ToHashSet();

                    // Every request's steps (the RequestHistory table), for the progress bars.
                    var allSteps = detailed
                        ? await _db.RequestHistories
                            .Include(h => h.ActedBy)
                            .OrderBy(h => h.ActedAt).ThenBy(h => h.Id)
                            .ToListAsync()
                        : new List<RequestHistory>();

                    // What reviewers did with my requests.
                    var mine = await center.LoadAsync(new[] { employee.Id });
                    var tags = mine.ToDictionary(r => r.Tag, r => r);

                    var types = detailed ? await _db.LeaveTypes.ToListAsync() : new List<LeaveType>();
                    var credits = detailed
                        ? await new LeaveLedger(_db).CreditsAsync(new[] { employee.Id })
                        : new List<LeaveCredit>();

                    // Decisions on my requests made by someone else (RequestHistory).
                    var decisionActions = new[] { "Approved", "Rejected", "Returned", "Recommended", "Not Recommended" };
                    var decisions = await _db.RequestHistories
                        .Include(h => h.ActedBy)
                        .Include(h => h.Reason)
                        .Where(h => h.ActedAt >= since && h.ActedById != null && h.ActedById != user.Id &&
                                    decisionActions.Contains(h.Action))
                        .ToListAsync();

                    foreach (var step in decisions)
                    {
                        if (!tags.TryGetValue(RequestCenter.Tag(step.RequestType, step.RequestId), out var r))
                            continue;

                        var actorName = RequestHistoryWriter.NameOf(step);
                        var notRec = step.Action == "Not Recommended";
                        var rec = step.Action == "Recommended";
                        var what = notRec ? "recommended rejecting"
                                 : rec ? "reviewed and sent to HR"
                                 : step.Action == "Approved" ? "approved"
                                 : step.Action == "Rejected" ? "rejected"
                                 : "returned for revision";
                        var badge = notRec ? "Not Recommended"
                                  : rec ? "Recommended"
                                  : step.Action;   // Approved / Rejected / Returned
                        var by = hrIds.Contains(step.ActedById!) ? "HR" : "Dept Head";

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

                        var item = new Item(step.ActedAt,
                            $"{actorName} {what} your {r.Title.ToLowerInvariant()} request ({r.When}).")
                        {
                            Headline = headline,
                            IntroLead = $"Hi {user.FirstName}, your {r.Title.ToLowerInvariant()} request for ",
                            IntroDates = r.When,
                            IntroTail = tail,
                            Reason = step.Reason?.Name,
                            Closing = closing,
                            Badge = badge,
                            By = by,
                            Link = $"/Requests/Details/{r.Id}?kind={r.Kind}",
                            LinkText = "View request details",
                            NoteFrom = by,
                            Note = step.Remarks,
                            Steps = detailed ? StepsOf(r, allSteps, hrIds, step.Id) : new(),
                            Facts = detailed ? FactsOf(r, step.ActedAt, types, credits, employee.Id) : new()
                        };

                        items.Add(item);
                    }

                    // HR: medical / birth certificates employees sent through email.
                    if (role == "HR")
                    {
                        var emailed = await _db.LeaveDocuments
                            .Include(d => d.LeaveRequest).ThenInclude(l => l!.Employee)
                            .Include(d => d.LeaveRequest).ThenInclude(l => l!.LeaveType)
                            .Where(d => d.SubmittedVia == DocumentSubmission.Email && d.SubmittedAt >= since)
                            .ToListAsync();

                        foreach (var d in emailed.Where(d => d.LeaveRequest?.Employee != null && d.LeaveRequest.EmployeeId != employee.Id))
                        {
                            var l = d.LeaveRequest!;
                            var who = $"{l.Employee!.FirstName} {l.Employee.LastName}".Trim();
                            var type = (l.LeaveType?.LeaveName ?? "leave").ToLowerInvariant();
                            var dates = l.StartDate.Date == l.EndDate.Date
                                ? l.StartDate.ToString("MMM d, yyyy")
                                : $"{l.StartDate:MMM d} – {l.EndDate:MMM d, yyyy}";

                            items.Add(new Item(d.SubmittedAt,
                                $"{who} sent a {d.DocumentType.ToLowerInvariant()} through email for their {type} ({dates}).")
                            {
                                Badge = d.ReceivedAt == null ? "Check email" : "Received",
                                Details = d.ReceivedAt == null
                                    ? $"Check the HR email for the {d.DocumentType.ToLowerInvariant()}, then mark it as received on the request. The leave can't be approved until then."
                                    : $"Marked as received on {d.ReceivedAt:MMM d, yyyy}.",
                                Link = $"/Requests/Details/{l.Id}?kind=Leave",
                                LinkText = d.ReceivedAt == null ? "Open the request" : "View request details"
                            });
                        }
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
                                Steps = detailed ? StepsOf(r, allSteps, hrIds, int.MaxValue) : new(),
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

        private static string ContactTopic(string value) =>
            ContactForm.Topics.FirstOrDefault(t => t.Value == value).Label ?? "Something else";

        // The original message and every reply, oldest first.
        private static List<NotifReply> ThreadOf(ContactMessage m, string myId)
        {
            var thread = new List<NotifReply>
            {
                new(m.SenderName, m.SentAt.ToString("MMM d, h:mm tt"), m.Body, m.SenderUserId == myId)
            };

            thread.AddRange(m.Replies
                .OrderBy(r => r.RepliedAt).ThenBy(r => r.Id)
                .Select(r => new NotifReply(
                    r.RepliedBy == null ? "Shyft" : $"{r.RepliedBy.FirstName} {r.RepliedBy.LastName}".Trim(),
                    r.RepliedAt.ToString("MMM d, h:mm tt"),
                    r.Body,
                    r.RepliedById == myId)));

            return thread;
        }

        // Submitted → Department Head → HR, as things stood at "asOf".
        // Tone: done (yellow), ok (green), bad (red), warn (orange), wait / skip (grey).
        private static List<NotifStep> StepsOf(RequestCenter.Req r, List<RequestHistory> allSteps,
                                               HashSet<string> hrIds, int upToId)
        {
            var head = new NotifStep("Department Head", "Waiting for review", "wait");
            var hr = new NotifStep("HR", "Waiting for decision", "wait");

            foreach (var s in allSteps.Where(s => s.Id <= upToId &&   // by id: steps in the same minute share a time
                                                s.RequestType == r.Kind && s.RequestId == r.Id))
            {
                var isHr = s.ActedById != null && hrIds.Contains(s.ActedById);
                var name = RequestHistoryWriter.NameOf(s);

                switch (s.Action)
                {
                    case "Resubmitted":
                        head = new NotifStep("Department Head", "Waiting for review", "wait");
                        hr = new NotifStep("HR", "Waiting for decision", "wait");
                        break;
                    case "Not Recommended":
                        head = new NotifStep("Department Head", "Recommended rejection", "bad");
                        break;
                    case "Recommended":
                        head = new NotifStep("Department Head", "Recommended approval", "ok");
                        break;
                    case "Sent to HR":
                        head = new NotifStep("Department Head", "Skipped · sent to HR", "skip");
                        break;
                    case "Approved":
                        hr = new NotifStep("HR", $"Approved by {name}", "ok");
                        break;
                    case "Rejected":
                        hr = new NotifStep("HR", $"Rejected by {name}", "bad");
                        break;
                    case "Returned":
                        if (isHr) hr = new NotifStep("HR", $"Returned by {name}", "warn");
                        else head = new NotifStep("Department Head", "Returned for revision", "warn");
                        break;
                    case "Cancelled":
                        hr = new NotifStep("HR", "Cancelled by employee", "skip");
                        break;
                }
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
