using Employee_Leave_and_Overtime_Management_System.Controllers;
using Employee_Leave_and_Overtime_Management_System.Helpers;
using Employee_Leave_and_Overtime_Management_System.ViewModel;
using System.Net.Mail;

namespace Employee_Leave_and_Overtime_Management_System.Services
{
    // FRONT-END PREVIEW ONLY: viewing, editing and deleting records.
    //   - Request details + history: the owner, their Department Head, and HR.
    //   - Edit a Returned request and resubmit it: the owner only.
    //   - Edit / delete leave types: HR.
    //   - Rename / delete departments, edit account details: the Admin.
    // Records that other data depends on are never deleted (a leave type that
    // was used, a department with people in it); the reason is shown instead.
    public static partial class PreviewStore
    {
        // ================= Request details =================

        // Who may open a request: the owner, the head who reviews their department, or HR.
        private static bool CanView(PRequest r, PUser viewer) =>
            r.UserId == viewer.Id
            || viewer.Role == "HR"
            || (viewer.Role == "DeptHead" && HeadOf(User(r.UserId))?.Id == viewer.Id);

        // Colour of the dot on the history timeline.
        private static string Tone(string text) =>
            text.StartsWith("Approved") || text.StartsWith("Recommended for approval") ? "approved"
            : text.StartsWith("Rejected") || text.StartsWith("Recommended for rejection") ? "rejected"
            : text.StartsWith("Returned") ? "returned"
            : text.StartsWith("Cancelled") ? "neutral"
            : "pending";

        // Returns null when the request doesn't exist or the viewer may not see it.
        public static RequestDetailsModel? Details(string uid, int id)
        {
            lock (Gate)
            {
                var viewer = User(uid);
                var r = Requests.FirstOrDefault(x => x.Id == id);
                if (r == null || !CanView(r, viewer)) return null;

                var owner = User(r.UserId);
                var head = HeadOf(owner);
                var mine = r.UserId == uid;
                // The latest note that explains a Return or Rejection ("Returned for revision: <why>").
                var remark = r.History.LastOrDefault(h => h.Text.Contains(": ") && Tone(h.Text) is "returned" or "rejected");

                return new RequestDetailsModel
                {
                    Id = r.Id,
                    Kind = r.Kind,
                    Title = Title(r),
                    Icon = Icon(r),
                    When = When(r),
                    Length = Length(r),
                    Reason = r.Reason,
                    Status = r.Status,
                    Recommendation = r.Recommendation,
                    FiledAt = r.CreatedAt,
                    OwnerName = owner.Name,
                    OwnerEmployeeId = owner.EmpId,
                    OwnerDept = DeptName(owner),
                    OwnerPosition = owner.Position,
                    ReviewPath = head == null || head.Id == owner.Id || !head.Active ? "HR only" : $"{head.Name} (Dept Head), then HR",
                    IsMine = mine,
                    CanEdit = mine && r.Status == LeaveStatus.Returned,
                    CanCancel = mine && IsOpen(r.Status),
                    LatestRemark = remark?.Text[(remark.Text.IndexOf(": ") + 2)..],
                    LatestRemarkBy = remark?.By,
                    BackUrl = mine ? "/Preview/Index" : viewer.Role == "HR" ? "/Preview/HrRequests?tab=All" : "/Preview/Reviews?tab=Reviewed",
                    BackLabel = mine ? "My Requests" : viewer.Role == "HR" ? "Requests" : "Review Requests",
                    History = r.History.OrderBy(h => h.At).Select(h => new HistoryItemModel
                    {
                        Text = h.Text,
                        By = h.By,
                        At = h.At,
                        Tone = h.Text == "Submitted" || h.Text.StartsWith("Revised") ? "pending" : Tone(h.Text)
                    }).ToList()
                };
            }
        }

        // ================= Edit a Returned request =================

        private static PRequest? ReturnedRequest(string uid, int id) =>
            Requests.FirstOrDefault(r => r.Id == id && r.UserId == uid && r.Status == LeaveStatus.Returned);

        private static string? ReturnNoteFor(PRequest r)
        {
            var h = r.History.LastOrDefault(x => x.Text.StartsWith("Returned for revision: "));
            return h == null ? null : $"{h.By}: {h.Text["Returned for revision: ".Length..]}";
        }

        // "Leave", "Overtime" or "Undertime" when the user can edit this request, otherwise null.
        public static string? EditableKind(string uid, int id)
        {
            lock (Gate) return ReturnedRequest(uid, id)?.Kind;
        }

        public static LeaveRequestFormViewModel LeaveFormForEdit(string uid, int id)
        {
            lock (Gate)
            {
                var r = ReturnedRequest(uid, id)!;
                return new LeaveRequestFormViewModel
                {
                    EditId = r.Id, LeaveTypeId = r.LeaveTypeId, StartDate = r.From, EndDate = r.To, Reason = r.Reason
                };
            }
        }

        public static TimeRequestFormViewModel TimeFormForEdit(string uid, int id)
        {
            lock (Gate)
            {
                var r = ReturnedRequest(uid, id)!;
                return new TimeRequestFormViewModel
                {
                    EditId = r.Id, Kind = r.Kind, Date = r.From, StartTime = r.T1, EndTime = r.T2, Reason = r.Reason
                };
            }
        }

        // Saves the revision and sends the request through review again, as if new.
        private static string Resubmit(PUser u, PRequest r, Action<PRequest> apply)
        {
            apply(r);
            var route = RouteFor(u);
            r.Status = route.Status;
            r.Recommendation = "None";
            r.HeadReviewerId = null;
            r.HeadReviewedAt = null;
            r.History.Add(new("Revised and resubmitted", u.Name, DateTime.Now));
            if (route.Note != null) r.History.Add(new(route.Note, "System", DateTime.Now));

            var head = HeadOf(u);
            var reviewers = route.Status == LeaveStatus.PendingHead
                ? new List<string> { head!.Id }
                : Users.Where(x => x.Role == "HR" && x.Active && x.Id != u.Id).Select(x => x.Id).ToList();
            Notify(reviewers, $"{u.Name} revised and resubmitted their {Title(r).ToLower()} request (#{r.Id}).");
            Log(u, "request", $"Resubmitted a {Title(r).ToLower()} request", "Pending");

            return route.Status == LeaveStatus.PendingHead
                ? $"Request #{r.Id} resubmitted. It's waiting for {head!.Name} to review."
                : $"Request #{r.Id} resubmitted. It went straight to HR for the final decision.";
        }

        // ================= Leave types (HR) =================

        // Employees still on the old default move to the new one (never below what they used).
        // Employees whose credits HR adjusted by hand keep their own number.
        public static string EditLeaveType(string hrId, int id, string? name, decimal? days)
        {
            lock (Gate)
            {
                var t = Type(id);
                if (t == null) return "That leave type no longer exists.";
                name = (name ?? "").Trim();
                if (name.Length == 0) return "Enter a name for the leave type.";
                if (name.Length > 100) return "Leave type names can be up to 100 characters.";
                if (days is null or < 1 or > 365) return "Default yearly credits must be between 1 and 365 days.";
                if (Types.Any(x => x.Id != id && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return "Another leave type already has that name.";

                var moved = 0;
                if (days.Value != t.Days)
                    foreach (var u in Users)
                        if (Balances.TryGetValue((u.Id, id), out var b) && b.Total == t.Days)
                        {
                            Balances[(u.Id, id)] = (Math.Max(days.Value, b.Used), b.Used);
                            if (u.Role != "Admin") moved++;   // the Admin files no leave; don't count them
                        }

                Types[Types.FindIndex(x => x.Id == id)] = t with { Name = name, Days = days.Value };
                var what = t.Name == name ? name : $"{t.Name} to {name}";
                Log(User(hrId), "request", $"Edited leave type {what} ({days:0.#} days)", null);
                return $"{name} saved." + (moved > 0 ? $" {moved} employee(s) on the default now have {days:0.#} days." : "");
            }
        }

        public static string DeleteLeaveType(string hrId, int id)
        {
            lock (Gate)
            {
                var t = Type(id);
                if (t == null) return "That leave type no longer exists.";
                var filed = Requests.Count(r => r.LeaveTypeId == id);
                if (filed > 0) return $"{t.Name} can’t be deleted: {filed} request(s) use it. It stays for the records.";
                if (Users.Any(u => Balances.TryGetValue((u.Id, id), out var b) && b.Used > 0))
                    return $"{t.Name} can’t be deleted: some employees have already used it.";

                Types.Remove(t);
                foreach (var u in Users) Balances.Remove((u.Id, id));
                Log(User(hrId), "request", $"Deleted leave type {t.Name}", null);
                return $"{t.Name} deleted.";
            }
        }

        // ================= Departments (Admin) =================

        public static string RenameDepartment(string adminId, string id, string? name)
        {
            lock (Gate)
            {
                var d = Dept(id);
                if (d == null) return "That department no longer exists.";
                name = (name ?? "").Trim();
                if (name.Length == 0) return "Enter a department name.";
                if (name.Length > 100) return "Department names can be up to 100 characters.";
                if (Depts.Any(x => x.Id != id && x.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return "Another department already has that name.";
                if (d.Name == name) return $"{name} saved.";
                Depts[Depts.FindIndex(x => x.Id == id)] = d with { Name = name };
                Log(User(adminId), "account", $"Renamed the {d.Name} department to {name}", null);
                return $"{d.Name} renamed to {name}.";
            }
        }

        public static string DeleteDepartment(string adminId, string id)
        {
            lock (Gate)
            {
                var d = Dept(id);
                if (d == null) return "That department no longer exists.";
                var people = Users.Count(u => u.DeptId == id);
                if (people > 0)
                    return $"{d.Name} can’t be deleted: {people} account(s) are still in it. Move them to another department with Change Role on User Accounts first.";
                Depts.Remove(d);
                Log(User(adminId), "account", $"Deleted the {d.Name} department", null);
                return $"{d.Name} deleted.";
            }
        }

        // ================= Contact form (About page) =================

        // Delivers the message as a notification to whoever handles the topic.
        // fromUid is null when someone sends it from the login screen.
        public static string SendContact(string? fromUid, ContactForm f)
        {
            lock (Gate)
            {
                var topic = ContactForm.Topics.FirstOrDefault(t => t.Value == f.Topic);
                if (topic.Value == null) return "";
                var role = topic.SentTo == "HR" ? "HR" : "Admin";
                var to = Users.Where(u => u.Role == role && u.Active && u.Id != fromUid).Select(u => u.Id).ToList();

                var text = f.Message.Trim();
                if (text.Length > 140) text = text[..140] + "…";
                Notify(to, $"Message from {f.Name.Trim()} ({f.Email.Trim()}) · {topic.Label}: “{text}”");
                if (fromUid != null) Log(User(fromUid), "account", $"Sent a message to {topic.SentTo}: {topic.Label}", null);
                return topic.SentTo;
            }
        }

        // Name and email for the contact form when someone is signed in.
        public static (string Name, string Email) Contact(string uid)
        {
            lock (Gate) { var u = User(uid); return (u.Name, u.Email); }
        }

        // ================= Account details (Admin) =================

        // Role and department are changed with Change Role; this edits the rest.
        public static string EditAccount(string adminId, string userId, string? name, string? email, string? phone, string? position, DateTime? hired)
        {
            lock (Gate)
            {
                var u = Users.FirstOrDefault(x => x.Id == userId);
                if (u == null) return "That account no longer exists.";
                name = (name ?? "").Trim();
                email = (email ?? "").Trim();
                position = (position ?? "").Trim();
                if (name.Length == 0) return "Enter the full name.";
                if (name.Length > 100) return "Names can be up to 100 characters.";
                if (!MailAddress.TryCreate(email, out _)) return "Enter a valid email address.";
                if (Users.Any(x => x.Id != userId && x.Email.Equals(email, StringComparison.OrdinalIgnoreCase)))
                    return "Another account already uses that email address.";
                if (position.Length == 0) return "Enter the position.";
                if (hired is { } h && h.Date > DateTime.Today) return "The hire date can’t be in the future.";

                Replace(u with
                {
                    Name = name, Email = email, Position = position, Hired = hired?.Date,
                    Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim()
                });
                Log(User(adminId), "account", $"Updated account details for {name} ({u.EmpId})", null);
                return $"Details saved for {name}.";
            }
        }
    }
}
