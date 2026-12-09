using Employee_Leave_and_Overtime_Management_System.Controllers;
using Employee_Leave_and_Overtime_Management_System.Helpers;
using Employee_Leave_and_Overtime_Management_System.ViewModel;

namespace Employee_Leave_and_Overtime_Management_System.Services
{
    // ------------------------------------------------------------------
    // FRONT-END PREVIEW ONLY: the prototype's sample data, kept in memory.
    // Same people, departments, requests and rules as the shyft. prototype,
    // so every dashboard looks and behaves like it. Restarting the app
    // resets everything. Not used when FrontEndPreview is false.
    // ------------------------------------------------------------------
    public static partial class PreviewStore
    {
        public record PUser(string Id, string EmpId, string Name, string Role, string? DeptId, string Position, bool Active,
            string Email = "", string? Phone = null, DateTime? Hired = null);
        public record PDept(string Id, string Name, string? HeadId);
        public record PType(int Id, string Name, decimal Days);
        public record PHistory(string Text, string By, DateTime At);
        public record PLog(DateTime At, string Actor, string Role, string Kind, string Text, string? Status);
        public class PNotif { public int Id; public string To = ""; public string Text = ""; public DateTime At; public bool Read; }

        public class PRequest
        {
            public int Id;
            public string UserId = "";
            public string Kind = "Leave";           // Leave | Overtime | Undertime
            public int? LeaveTypeId;
            public DateTime From, To;
            public decimal Days, Hours;
            public TimeSpan? T1, T2;
            public string Reason = "";
            public string Status = LeaveStatus.PendingHead;
            public string Recommendation = "None";
            public DateTime CreatedAt;
            public string? HeadReviewerId;
            public DateTime? HeadReviewedAt;
            public List<PHistory> History = new();
        }

        private static readonly object Gate = new();
        private static List<PUser> Users = new();
        private static List<PDept> Depts = new();
        private static List<PType> Types = new();
        private static Dictionary<(string, int), (decimal Total, decimal Used)> Balances = new();
        private static List<PRequest> Requests = new();
        private static List<PLog> Logs = new();
        private static List<PNotif> Notifs = new();
        private static int _nextReq, _nextNotif;

        static PreviewStore() => Seed();

        private static void Seed()
        {
            var now = DateTime.Now;
            var t = DateTime.Today;
            DateTime H(int hoursAgo) => now.AddHours(-hoursAgo);

            Users = new()
            {
                new("u1", "EMP-0001", "Juan Dela Cruz", "Employee", "d1", "Senior Developer", true),
                new("u2", "DH-0001", "Ramon Aquino", "DeptHead", "d1", "IT Manager", true),
                new("u3", "HR-0001", "Maria Santos", "HR", "d2", "HR Officer", true),
                new("u4", "ADM-0001", "Paolo Garcia", "Admin", null, "System Administrator", true),
                new("u5", "EMP-0002", "Ana Reyes", "Employee", "d1", "QA Tester", true),
                new("u6", "EMP-0003", "Carlo Mendoza", "Employee", "d1", "Network Engineer", true),
                new("u7", "EMP-0004", "Liza Gomez", "Employee", "d3", "Accountant", true),
                new("u8", "DH-0002", "Grace Lim", "DeptHead", "d4", "Sales Manager", true),
                new("u9", "EMP-0005", "Mark Villanueva", "Employee", "d4", "Sales Associate", false),
                new("u10", "EMP-0006", "Rosa Tan", "Employee", "d1", "UI Designer", true),
                new("u11", "HR-0002", "Joy Ramos", "HR", "d2", "HR Assistant", true),
            };
            // Sample contact details for the profile page.
            Users = Users.Select((u, i) => u with
            {
                Email = string.Join(".", u.Name.ToLower().Split(' ', 2).Select(p => p.Replace(" ", ""))) + "@shyft.ph",
                Phone = $"0917 {(120 + i * 37) % 1000:000} {(4521 + i * 613) % 10000:0000}",
                Hired = new DateTime(2019 + i % 6, 1 + (i * 5) % 12, 1 + (i * 7) % 27)
            }).ToList();

            Depts = new()
            {
                new("d1", "IT", "u2"),
                new("d2", "Human Resources", null),
                new("d3", "Finance", null),
                new("d4", "Sales", "u8"),
            };
            Types = new()
            {
                new(1, "Vacation Leave", 15),
                new(2, "Sick Leave", 15),
                new(3, "Emergency Leave", 3),
            };
            var used = new Dictionary<string, Dictionary<int, decimal>>
            {
                ["u1"] = new() { [1] = 3, [2] = 4 },
                ["u5"] = new() { [1] = 2 },
                ["u6"] = new() { [1] = 1, [2] = 1 },
                ["u10"] = new() { [2] = 2 },
                ["u7"] = new() { [1] = 5 },
                ["u3"] = new() { [1] = 2 },
            };
            Balances = new();
            foreach (var u in Users)
                foreach (var ty in Types)
                    Balances[(u.Id, ty.Id)] = (ty.Days, used.GetValueOrDefault(u.Id)?.GetValueOrDefault(ty.Id) ?? 0);

            List<PHistory> Hist(params (string Text, string By, int HoursAgo)[] rows) =>
                rows.Select(r => new PHistory(r.Text, r.By, H(r.HoursAgo))).ToList();
            PRequest Leave(int id, string user, int type, int from, int to, string reason, string status, int created, List<PHistory> hist, string rec = "None") =>
                new() { Id = id, UserId = user, Kind = "Leave", LeaveTypeId = type, From = t.AddDays(from), To = t.AddDays(to), Days = to - from + 1, Reason = reason, Status = status, CreatedAt = H(created), History = hist, Recommendation = rec };
            PRequest Time(int id, string user, string kind, int day, int h1, int h2, string reason, string status, int created, List<PHistory> hist, string rec = "None") =>
                new() { Id = id, UserId = user, Kind = kind, From = t.AddDays(day), To = t.AddDays(day), T1 = TimeSpan.FromHours(h1), T2 = TimeSpan.FromHours(h2), Hours = h2 - h1, Reason = reason, Status = status, CreatedAt = H(created), History = hist, Recommendation = rec };

            Requests = new()
            {
                Leave(1041, "u1", 1, 5, 7, "Family visit in Bohol", LeaveStatus.PendingHead, 20, Hist(("Submitted", "Juan Dela Cruz", 20))),
                Time(1036, "u1", "Overtime", -12, 18, 21, "Release deployment", LeaveStatus.Approved, 300, Hist(("Submitted", "Juan Dela Cruz", 300), ("Recommended for approval", "Ramon Aquino", 290), ("Approved", "Maria Santos", 280)), "Recommend Approval"),
                Leave(1029, "u1", 2, -29, -28, "Flu", LeaveStatus.Approved, 720, Hist(("Submitted", "Juan Dela Cruz", 720), ("Recommended for approval", "Ramon Aquino", 715), ("Approved", "Maria Santos", 700)), "Recommend Approval"),
                Time(1022, "u1", "Undertime", -40, 15, 17, "Personal errand", LeaveStatus.Rejected, 980, Hist(("Submitted", "Juan Dela Cruz", 980), ("Recommended for rejection", "Ramon Aquino", 975), ("Rejected", "Maria Santos", 970)), "Recommend Rejection"),
                Leave(1042, "u5", 1, 12, 14, "Family trip", LeaveStatus.PendingHead, 6, Hist(("Submitted", "Ana Reyes", 6))),
                Time(1043, "u6", "Overtime", 1, 18, 21, "Server migration", LeaveStatus.PendingHead, 3, Hist(("Submitted", "Carlo Mendoza", 3))),
                Leave(1039, "u10", 2, -1, 0, "Dental surgery", LeaveStatus.Approved, 70, Hist(("Submitted", "Rosa Tan", 70), ("Recommended for approval", "Ramon Aquino", 68), ("Approved", "Maria Santos", 60)), "Recommend Approval"),
                Leave(1040, "u6", 1, 3, 4, "Brother’s wedding", LeaveStatus.PendingHR, 30, Hist(("Submitted", "Carlo Mendoza", 30), ("Recommended for approval", "Ramon Aquino", 26)), "Recommend Approval"),
                Time(1044, "u7", "Undertime", 2, 15, 17, "Bank appointment", LeaveStatus.PendingHR, 5, Hist(("Submitted", "Liza Gomez", 5), ("Sent to HR: Finance has no department head", "System", 5))),
                Leave(1045, "u8", 1, 9, 10, "Long weekend", LeaveStatus.PendingHR, 4, Hist(("Submitted", "Grace Lim", 4), ("Sent to HR: requester is the department head", "System", 4))),
                Leave(1046, "u3", 1, 19, 20, "Year-end trip", LeaveStatus.PendingHR, 2, Hist(("Submitted", "Maria Santos", 2), ("Sent to HR: Human Resources has no department head", "System", 2))),
            };

            Logs = new()
            {
                new(H(60), "Maria Santos", "HR", "request", "Approved Rosa Tan's sick leave", "Approved"),
                new(H(26), "Ramon Aquino", "DeptHead", "request", "Recommended approval for Carlo Mendoza's vacation leave", "Recommended"),
                new(H(50), "Paolo Garcia", "Admin", "account", "Deactivated Mark Villanueva (resigned)", "Inactive"),
                new(H(48), "Paolo Garcia", "Admin", "account", "Assigned Grace Lim as head of Sales", "Active"),
                new(H(6), "Ana Reyes", "Employee", "request", "Submitted a vacation leave request", "Pending"),
                new(H(3), "Carlo Mendoza", "Employee", "request", "Submitted an overtime request", "Pending"),
            };

            Notifs = new()
            {
                new() { Id = 1, To = "u2", Text = "Ana Reyes submitted a vacation leave request for your review.", At = H(6) },
                new() { Id = 2, To = "u2", Text = "Carlo Mendoza submitted an overtime request for your review.", At = H(3) },
                new() { Id = 3, To = "u3", Text = "Ramon Aquino recommended approval for Carlo Mendoza’s vacation leave.", At = H(26) },
                new() { Id = 4, To = "u3", Text = "Liza Gomez submitted an undertime request (Finance has no department head).", At = H(5) },
                new() { Id = 5, To = "u1", Text = "Your overtime request was approved by HR.", At = H(280), Read = true },
            };

            _nextReq = 1047;
            _nextNotif = 6;
        }

        // ---------------- Lookups and rules (same as the prototype) ----------------

        public static bool UserExists(string id) { lock (Gate) return Users.Any(u => u.Id == id && u.Active); }

        // ---------------- Log in / Create account (sample data) ----------------

        // Every sample account uses the prototype's password.
        public const string DemoPassword = "Shyft123!";

        // Registrations waiting for the System Administrator.
        // (Kept in PreviewStore.Admin.cs with the other Admin data.)

        // Returns the user id, or null with an error message.
        public static string? LogIn(string empId, string password, out string error)
        {
            lock (Gate)
            {
                error = "";
                var u = Users.FirstOrDefault(x => x.EmpId.Equals(empId.Trim(), StringComparison.OrdinalIgnoreCase));
                if (u == null || password != DemoPassword)
                {
                    error = "Incorrect Employee ID or password.";
                    return null;
                }
                if (!u.Active)
                {
                    error = "This account is deactivated. Please contact your System Administrator.";
                    return null;
                }
                return u.Id;
            }
        }

        public static string Register(string firstName, string lastName, string email)
        {
            lock (Gate)
            {
                email = email.Trim();
                if (Users.Any(u => u.Email.Equals(email, StringComparison.OrdinalIgnoreCase)) ||
                    Registrations.Any(p => p.Email.Equals(email, StringComparison.OrdinalIgnoreCase)))
                    return "An account with this email already exists.";
                Registrations.Add(new PReg(_nextReg++, firstName.Trim(), lastName.Trim(), email, DateTime.Now));
                return "";
            }
        }
        private static PUser User(string id) => Users.First(u => u.Id == id);
        private static PDept? Dept(string? id) => id == null ? null : Depts.FirstOrDefault(d => d.Id == id);
        private static string DeptName(PUser u) => Dept(u.DeptId)?.Name ?? "—";
        private static PType? Type(int? id) => Types.FirstOrDefault(t => t.Id == id);
        private static decimal Remaining(string uid, int tid) => Balances.TryGetValue((uid, tid), out var b) ? b.Total - b.Used : 0;
        private static bool IsOpen(string s) => s == LeaveStatus.PendingHead || s == LeaveStatus.PendingHR || s == LeaveStatus.Returned;
        // Days held by open requests. exceptId leaves out the request being edited.
        private static decimal PendingDays(string uid, int tid, int? exceptId = null) =>
            Requests.Where(r => r.UserId == uid && r.Kind == "Leave" && r.LeaveTypeId == tid && IsOpen(r.Status) && r.Id != exceptId).Sum(r => r.Days);

        private static PUser? HeadOf(PUser u)
        {
            var d = Dept(u.DeptId);
            return d?.HeadId == null ? null : Users.FirstOrDefault(x => x.Id == d.HeadId);
        }

        private static bool IsMyReview(PRequest r, PUser viewer) =>
            r.Status == LeaveStatus.PendingHead && HeadOf(User(r.UserId))?.Id == viewer.Id;

        // Who reviews a new request first?
        private static (string Status, string? Note) RouteFor(PUser u)
        {
            var d = Dept(u.DeptId);
            if (d == null || d.HeadId == null) return (LeaveStatus.PendingHR, $"Sent to HR: {(d?.Name ?? "no department")} has no department head");
            if (d.HeadId == u.Id) return (LeaveStatus.PendingHR, "Sent to HR: requester is the department head");
            var head = Users.FirstOrDefault(x => x.Id == d.HeadId);
            if (head == null || !head.Active) return (LeaveStatus.PendingHR, $"Sent to HR: {d.Name} has no active department head");
            return (LeaveStatus.PendingHead, null);
        }

        private static string Title(PRequest r) => r.Kind == "Leave" ? Type(r.LeaveTypeId)?.Name ?? "Leave" : r.Kind;
        private static string Time12(TimeSpan? t) => t.HasValue ? DateTime.Today.Add(t.Value).ToString("h:mm tt") : "";
        private static string When(PRequest r)
        {
            if (r.Kind == "Leave")
                return r.From == r.To ? r.From.ToString("MMM d, yyyy") : $"{r.From:MMM d} – {r.To:MMM d, yyyy}";
            if (r.Kind == "Overtime") return $"{r.From:MMM d, yyyy} · {Time12(r.T1)} – {Time12(r.T2)}";
            return $"{r.From:MMM d, yyyy} · leave at {Time12(r.T1)}";
        }
        private static string Length(PRequest r) => r.Kind == "Leave" ? ShyftUi.Plural(r.Days, "day") : ShyftUi.Plural(r.Hours, "hr");
        private static string Icon(PRequest r) => r.Kind == "Leave" ? (r.LeaveTypeId == 2 ? "umbrella" : "calendar") : "clock";

        private static RequestRowModel Row(PRequest r, PUser viewer)
        {
            var owner = User(r.UserId);
            return new RequestRowModel
            {
                Id = r.Id,
                OwnerName = owner.Name,
                OwnerDept = DeptName(owner),
                Title = Title(r),
                When = When(r),
                Length = Length(r),
                Icon = Icon(r),
                Status = r.Status,
                Reason = r.Reason,
                Recommendation = r.Recommendation,
                IsMine = r.UserId == viewer.Id,
                DeductNote = r.Kind == "Leave" ? $"{r.Days:0.#} {Title(r)} day(s) will be deducted from {owner.Name}." : null
            };
        }

        private static List<PRequest> ApprovedLeaveIn(IEnumerable<string> userIds, DateTime from, DateTime to)
        {
            var ids = userIds.ToHashSet();
            return Requests.Where(r => r.Kind == "Leave" && r.Status == LeaveStatus.Approved && ids.Contains(r.UserId) && r.From <= to && r.To >= from).ToList();
        }

        private static WeekLeaveModel Week(List<string> userIds, string label)
        {
            var today = DateTime.Today;
            var sun = today.AddDays(-(int)today.DayOfWeek);
            var sat = sun.AddDays(6);
            var model = new WeekLeaveModel { Label = label };
            for (var i = 0; i < 7; i++)
            {
                var day = sun.AddDays(i);
                model.Days.Add(new WeekDayModel { Date = day, IsToday = day == today, Out = ApprovedLeaveIn(userIds, day, day).Count });
            }
            foreach (var r in ApprovedLeaveIn(userIds, sun, sat))
            {
                var u = User(r.UserId);
                var when = today >= r.From && today <= r.To ? $"Day {(today - r.From).Days + 1} of {Math.Ceiling(r.Days)}"
                    : r.From > today ? $"From {r.From:MMM d}" : $"Until {r.To:MMM d}";
                model.People.Add(new PersonOnLeaveModel { Name = u.Name, Position = u.Position, Title = Title(r), When = when });
            }
            return model;
        }

        private static ActivityModel Activity(PLog l, PUser? viewer) => new()
        {
            Actor = viewer != null && l.Actor == viewer.Name ? "You" : l.Actor,
            RoleLabel = ShyftUi.RoleLabel(l.Role),
            Text = l.Text,
            Ago = ShyftUi.Ago(l.At),
            Status = l.Status
        };

        // ---------------- Shell (sidebar + top bar) ----------------

        public static ShellModel Shell(string uid, string activePage)
        {
            lock (Gate)
            {
                var u = User(uid);
                var counts = new Dictionary<string, int>
                {
                    ["reviews"] = Requests.Count(r => IsMyReview(r, u)),
                    ["hr-requests"] = Requests.Count(r => r.Status == LeaveStatus.PendingHR),
                    ["my-requests"] = Requests.Count(r => r.UserId == u.Id && r.Status == LeaveStatus.Returned),
                    ["departments"] = Depts.Count(d => d.HeadId == null),
                    ["accounts"] = Registrations.Count,
                };
                return new ShellModel
                {
                    UserName = u.Name,
                    Role = u.Role,
                    RoleLabel = ShyftUi.RoleLabel(u.Role),
                    DeptName = u.DeptId == null ? null : DeptName(u),
                    ActivePage = activePage,
                    UnreadNotifications = Notifs.Count(n => n.To == u.Id && !n.Read),
                    MenuCounts = counts,
                    Preview = true,
                    CurrentUserId = u.Id,
                    SwitchUsers = Users.Where(x => x.Active).Select(x => (x.Id, $"{x.Name} · {ShyftUi.RoleLabel(x.Role)}")).ToList()
                };
            }
        }

        public static string RoleOf(string uid) { lock (Gate) return User(uid).Role; }

        // ---------------- Dashboards ----------------

        public static EmployeeDashModel EmployeeDash(string uid)
        {
            lock (Gate)
            {
                var u = User(uid);
                var mine = Requests.Where(r => r.UserId == uid).OrderByDescending(r => r.CreatedAt).ToList();
                var teammates = Users.Where(x => x.DeptId == u.DeptId && x.Id != u.Id && x.Active).Select(x => x.Id).ToList();
                return new EmployeeDashModel
                {
                    Pending = mine.Count(r => r.Status == LeaveStatus.PendingHead || r.Status == LeaveStatus.PendingHR),
                    Returned = mine.Count(r => r.Status == LeaveStatus.Returned),
                    DaysLeft = Types.Sum(t => Remaining(uid, t.Id)),
                    DaysTotal = Types.Sum(t => Balances[(uid, t.Id)].Total),
                    Recent = mine.Take(5).Select(r => Row(r, u)).ToList(),
                    Week = Week(teammates, "Teammates on leave this week"),
                    Balances = Types.Select(t => new BalanceLineModel { Name = t.Name, Left = Remaining(uid, t.Id), Total = Balances[(uid, t.Id)].Total }).ToList()
                };
            }
        }

        public static DeptHeadDashModel DeptHeadDash(string uid)
        {
            lock (Gate)
            {
                var u = User(uid);
                var members = Users.Where(x => x.DeptId == u.DeptId && x.Active && x.Role != "Admin").ToList();
                var ids = members.Select(x => x.Id).ToList();
                var queue = Requests.Where(r => IsMyReview(r, u)).OrderBy(r => r.CreatedAt).ToList();
                var reviewed = Requests
                    .Where(r => r.HeadReviewerId == u.Id || r.History.Any(h => h.By == u.Name && h.Text.StartsWith("Recommended")))
                    .OrderByDescending(r => r.HeadReviewedAt ?? r.History.Where(h => h.By == u.Name).Select(h => h.At).DefaultIfEmpty().Max())
                    .ToList();
                return new DeptHeadDashModel
                {
                    DeptName = DeptName(u),
                    Employees = members.Count,
                    OnLeaveToday = ApprovedLeaveIn(ids, DateTime.Today, DateTime.Today).Count,
                    ReviewedCount = reviewed.Count,
                    Queue = queue.Select(r => Row(r, u)).ToList(),
                    RecentReviewed = reviewed.Take(3).Select(r => Row(r, u)).ToList(),
                    Week = Week(ids, "On leave this week")
                };
            }
        }

        public static HrDashModel HrDash(string uid)
        {
            lock (Gate)
            {
                var u = User(uid);
                var staff = Users.Where(x => x.Active && x.Role != "Admin").Select(x => x.Id).ToList();
                var queue = Requests.Where(r => r.Status == LeaveStatus.PendingHR).OrderBy(r => r.CreatedAt).ToList();
                var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                return new HrDashModel
                {
                    TotalEmployees = staff.Count,
                    OnLeaveToday = ApprovedLeaveIn(staff, DateTime.Today, DateTime.Today).Count,
                    PendingHr = queue.Count,
                    ApprovedThisMonth = Requests.Count(r => r.Status == LeaveStatus.Approved && r.History.Any(h => h.Text.StartsWith("Approved") && h.At >= monthStart)),
                    Queue = queue.Take(4).Select(r => Row(r, u)).ToList(),
                    Activity = Logs.Where(l => l.Kind == "request").OrderByDescending(l => l.At).Take(6).Select(l => Activity(l, u)).ToList(),
                    Week = Week(staff, "On leave this week")
                };
            }
        }

        public static AdminDashModel AdminDash(string uid)
        {
            lock (Gate)
            {
                return new AdminDashModel
                {
                    TotalAccounts = Users.Count,
                    ActiveAccounts = Users.Count(x => x.Active),
                    Departments = Depts.Count,
                    DepartmentsWithoutHead = Depts.Where(d => d.HeadId == null).Select(d => d.Name).ToList(),
                    PendingRegistrations = Registrations.Count,
                    Registrations = Registrations.OrderByDescending(r => r.At).Take(3)
                        .Select(r => new RegistrationRowModel { Id = r.Id, Name = r.Name, Email = r.Email, Ago = ShyftUi.Ago(r.At) }).ToList(),
                    DepartmentList = Depts.OrderBy(d => d.Name).Select(d => new DeptOverviewModel
                    {
                        Name = d.Name,
                        HeadName = d.HeadId == null ? null : User(d.HeadId).Name,
                        Members = Users.Count(x => x.DeptId == d.Id && x.Active)
                    }).ToList(),
                    AccountChanges = Logs.Where(l => l.Kind == "account").OrderByDescending(l => l.At).Take(5).Select(l => Activity(l, null)).ToList(),
                    Logs = Logs.OrderByDescending(l => l.At).Take(6).Select(l => Activity(l, null)).ToList()
                };
            }
        }

        // ---------------- My leave requests + the form ----------------

        public static List<LeaveRequestListItem> MyLeave(string uid)
        {
            lock (Gate)
            {
                return Requests.Where(r => r.UserId == uid)
                    .OrderByDescending(r => r.CreatedAt)
                    .Select(r => new LeaveRequestListItem
                    {
                        Id = r.Id,
                        Kind = r.Kind,
                        WhenText = r.Kind == "Leave" ? null : When(r),
                        LengthText = Length(r),
                        LeaveType = Title(r),
                        StartDate = r.From,
                        EndDate = r.To,
                        Days = (int)Math.Ceiling(r.Days),
                        Reason = r.Reason,
                        Status = r.Status,
                        DateFiled = r.CreatedAt
                    }).ToList();
            }
        }

        public static LeaveRequestFormViewModel FillForm(string uid, LeaveRequestFormViewModel model)
        {
            lock (Gate)
            {
                var u = User(uid);
                model.LeaveTypes = Types.OrderBy(t => t.Name)
                    .Select(t => new LeaveTypeOption { Id = t.Id, Name = t.Name, DaysLeft = Remaining(uid, t.Id) - PendingDays(uid, t.Id, model.EditId) })
                    .ToList();
                model.RouteNote = RouteNote(u);
                if (model.EditId is int id && ReturnedRequest(uid, id) is { } r) model.ReturnNote = ReturnNoteFor(r);
                return model;
            }
        }

        // Returns field errors; empty = saved. message = what to show afterwards.
        public static Dictionary<string, string> SubmitLeave(string uid, LeaveRequestFormViewModel f, out string message)
        {
            lock (Gate)
            {
                message = "";
                var u = User(uid);
                var errs = new Dictionary<string, string>();
                var type = Type(f.LeaveTypeId);
                var reason = (f.Reason ?? "").Trim();
                var today = DateTime.Today;

                // Revising a Returned request: it must still be the user's and still Returned.
                var editing = f.EditId is int eid ? ReturnedRequest(uid, eid) : null;
                if (f.EditId != null && editing == null)
                {
                    errs[""] = "This request can no longer be edited.";
                    return errs;
                }

                if (type == null) errs[nameof(f.LeaveTypeId)] = "Choose a leave type.";
                if (f.StartDate == null || f.EndDate == null) errs[nameof(f.StartDate)] = "Choose the start and end dates.";
                else if (f.StartDate.Value.Date < today) errs[nameof(f.StartDate)] = "The start date can't be in the past.";
                else if (f.EndDate.Value.Date < f.StartDate.Value.Date) errs[nameof(f.EndDate)] = "The end date must be on or after the start date.";

                decimal days = 0;
                if (!errs.ContainsKey(nameof(f.StartDate)) && !errs.ContainsKey(nameof(f.EndDate)))
                {
                    var from = f.StartDate!.Value.Date;
                    var to = f.EndDate!.Value.Date;
                    days = (to - from).Days + 1;
                    var clash = Requests.FirstOrDefault(r => r.UserId == uid && r.Kind == "Leave" && r.Id != f.EditId
                        && (IsOpen(r.Status) || r.Status == LeaveStatus.Approved) && r.From <= to && r.To >= from);
                    if (clash != null)
                        errs[nameof(f.StartDate)] = $"These dates overlap your request #{clash.Id} ({When(clash)}).";
                    else if (type != null)
                    {
                        var left = Remaining(uid, type.Id) - PendingDays(uid, type.Id, f.EditId);
                        if (days > left)
                            errs[nameof(f.LeaveTypeId)] = $"Not enough credits: {left:0.#} {type.Name} day(s) available after your pending requests.";
                    }
                }
                if (reason.Length == 0) errs[nameof(f.Reason)] = "Add a short reason.";
                if (errs.Any()) return errs;

                if (editing != null)
                {
                    message = Resubmit(u, editing, x =>
                    {
                        x.LeaveTypeId = type!.Id;
                        x.From = f.StartDate!.Value.Date;
                        x.To = f.EndDate!.Value.Date;
                        x.Days = days;
                        x.Reason = reason;
                    });
                    return errs;
                }

                var route = RouteFor(u);
                var r = new PRequest
                {
                    Id = _nextReq++,
                    UserId = uid,
                    Kind = "Leave",
                    LeaveTypeId = type!.Id,
                    From = f.StartDate!.Value.Date,
                    To = f.EndDate!.Value.Date,
                    Days = days,
                    Reason = reason,
                    Status = route.Status,
                    CreatedAt = DateTime.Now
                };
                r.History.Add(new("Submitted", u.Name, DateTime.Now));
                if (route.Note != null) r.History.Add(new(route.Note, "System", DateTime.Now));
                Requests.Add(r);

                var head = HeadOf(u);
                var reviewers = route.Status == LeaveStatus.PendingHead
                    ? new List<string> { head!.Id }
                    : Users.Where(x => x.Role == "HR" && x.Active && x.Id != uid).Select(x => x.Id).ToList();
                Notify(reviewers, $"{u.Name} submitted a {type.Name.ToLower()} request{(route.Status == LeaveStatus.PendingHead ? " for your review" : "")}.");
                Log(u, "request", $"Submitted a {type.Name.ToLower()} request", "Pending");

                message = route.Status == LeaveStatus.PendingHead
                    ? $"Request #{r.Id} submitted. It's waiting for {head!.Name} to review."
                    : $"Request #{r.Id} submitted. It went straight to HR for the final decision.";
                return errs;
            }
        }

        // ---------------- Leave Balance ----------------

        public static BalancePageModel Balance(string uid)
        {
            lock (Gate)
            {
                var rows = Types.OrderBy(t => t.Name).Select(t =>
                {
                    var b = Balances.TryGetValue((uid, t.Id), out var x) ? x : (Total: 0m, Used: 0m);
                    return new BalanceRowModel { Name = t.Name, Credits = b.Total, Used = b.Used, Pending = PendingDays(uid, t.Id) };
                }).ToList();

                return new BalancePageModel
                {
                    Year = DateTime.Today.Year,
                    Rows = rows,
                    TotalCredits = rows.Sum(r => r.Credits),
                    TotalUsed = rows.Sum(r => r.Used),
                    TotalPending = rows.Sum(r => r.Pending),
                    TakenDays = Requests.Where(r => r.UserId == uid && r.Kind == "Leave" && r.Status == LeaveStatus.Approved).Sum(r => r.Days),
                    Taken = Requests.Where(r => r.UserId == uid && r.Kind == "Leave" && r.Status == LeaveStatus.Approved)
                        .OrderByDescending(r => r.From)
                        .Select(r => new BalanceTakenModel
                        {
                            Id = r.Id,
                            Type = Title(r),
                            When = When(r),
                            Length = Length(r),
                            ApprovedBy = r.History.LastOrDefault(h => h.Text.StartsWith("Approved"))?.By ?? "HR"
                        }).ToList()
                };
            }
        }

        // ---------------- Overtime + Undertime (same review flow as leave) ----------------

        private static string RouteNote(PUser u)
        {
            var route = RouteFor(u);
            return route.Status == LeaveStatus.PendingHead
                ? $"It goes to {HeadOf(u)!.Name} (Dept Head) first, then HR."
                : route.Note!.Replace("Sent to HR: ", "It goes straight to HR because ") + ".";
        }

        public static TimeRequestFormViewModel FillTimeForm(string uid, TimeRequestFormViewModel model)
        {
            lock (Gate)
            {
                model.RouteNote = RouteNote(User(uid));
                if (model.EditId is int id && ReturnedRequest(uid, id) is { } r) model.ReturnNote = ReturnNoteFor(r);
                return model;
            }
        }

        // Same checks as the prototype. Returns field errors; empty = saved.
        public static Dictionary<string, string> SubmitTime(string uid, TimeRequestFormViewModel f, out string message)
        {
            lock (Gate)
            {
                message = "";
                var u = User(uid);
                var kind = f.Kind == "Undertime" ? "Undertime" : "Overtime";
                var errs = new Dictionary<string, string>();
                var reason = (f.Reason ?? "").Trim();
                var today = DateTime.Today;

                // Revising a Returned request: same kind, still the user's, still Returned.
                var editing = f.EditId is int eid ? ReturnedRequest(uid, eid) : null;
                if (f.EditId != null && (editing == null || editing.Kind != kind))
                {
                    errs[""] = "This request can no longer be edited.";
                    return errs;
                }

                if (f.Date == null) errs[nameof(f.Date)] = "Choose the date.";
                else if (f.Date.Value.Date < today) errs[nameof(f.Date)] = "The date can't be in the past.";

                if (f.StartTime == null || f.EndTime == null)
                    errs[nameof(f.StartTime)] = kind == "Overtime" ? "Enter the start and end time." : "Enter when you leave and when your shift usually ends.";
                else if (f.EndTime <= f.StartTime)
                    errs[nameof(f.StartTime)] = kind == "Overtime" ? "The end time must be after the start time." : "You must leave before the end of your shift.";

                if (!errs.Any())
                {
                    var day = f.Date!.Value.Date;
                    var onLeave = ApprovedLeaveIn(new[] { uid }, day, day).FirstOrDefault();
                    if (onLeave != null)
                        errs[nameof(f.Date)] = $"You are on approved leave that day (#{onLeave.Id}).";
                    else
                    {
                        // One undertime per day; overtime can't overlap another overtime.
                        var clash = Requests.FirstOrDefault(r => r.UserId == uid && r.Kind == kind && r.From == day && r.Id != f.EditId
                            && (IsOpen(r.Status) || r.Status == LeaveStatus.Approved)
                            && (kind == "Undertime" || (r.T1 < f.EndTime && r.T2 > f.StartTime)));
                        if (clash != null)
                            errs[nameof(f.StartTime)] = kind == "Undertime"
                                ? $"You already filed undertime for this day (#{clash.Id})."
                                : $"This overlaps your overtime request #{clash.Id} ({When(clash)}).";
                    }
                }
                if (reason.Length == 0) errs[nameof(f.Reason)] = "Add a short reason.";
                if (errs.Any()) return errs;

                if (editing != null)
                {
                    message = Resubmit(u, editing, x =>
                    {
                        x.From = x.To = f.Date!.Value.Date;
                        x.T1 = f.StartTime;
                        x.T2 = f.EndTime;
                        x.Hours = (decimal)(f.EndTime!.Value - f.StartTime!.Value).TotalHours;
                        x.Reason = reason;
                    });
                    return errs;
                }

                var route = RouteFor(u);
                var r = new PRequest
                {
                    Id = _nextReq++,
                    UserId = uid,
                    Kind = kind,
                    From = f.Date!.Value.Date,
                    To = f.Date!.Value.Date,
                    T1 = f.StartTime,
                    T2 = f.EndTime,
                    Hours = (decimal)(f.EndTime!.Value - f.StartTime!.Value).TotalHours,
                    Reason = reason,
                    Status = route.Status,
                    CreatedAt = DateTime.Now
                };
                r.History.Add(new("Submitted", u.Name, DateTime.Now));
                if (route.Note != null) r.History.Add(new(route.Note, "System", DateTime.Now));
                Requests.Add(r);

                var head = HeadOf(u);
                var reviewers = route.Status == LeaveStatus.PendingHead
                    ? new List<string> { head!.Id }
                    : Users.Where(x => x.Role == "HR" && x.Active && x.Id != uid).Select(x => x.Id).ToList();
                var article = kind == "Overtime" ? "an overtime" : "an undertime";
                Notify(reviewers, $"{u.Name} submitted {article} request{(route.Status == LeaveStatus.PendingHead ? " for your review" : "")}.");
                Log(u, "request", $"Submitted {article} request", "Pending");

                message = route.Status == LeaveStatus.PendingHead
                    ? $"{kind} request #{r.Id} submitted ({Length(r)}). It's waiting for {head!.Name} to review."
                    : $"{kind} request #{r.Id} submitted ({Length(r)}). It went straight to HR for the final decision.";
                return errs;
            }
        }

        public static string Cancel(string uid, int id)
        {
            lock (Gate)
            {
                var r = Requests.FirstOrDefault(x => x.Id == id && x.UserId == uid);
                if (r == null || !IsOpen(r.Status)) return "This request can no longer be cancelled.";
                r.Status = LeaveStatus.Cancelled;
                r.History.Add(new("Cancelled by employee", User(uid).Name, DateTime.Now));
                Log(User(uid), "request", $"Cancelled a {Title(r).ToLower()} request", "Cancelled");
                return "Request cancelled.";
            }
        }

        // ---------------- Review decisions (Dept Head and HR) ----------------

        public static string Decide(string uid, int id, string mode, string? why)
        {
            lock (Gate)
            {
                var u = User(uid);
                var r = Requests.FirstOrDefault(x => x.Id == id);
                if (r == null) return "That request no longer exists.";
                var owner = User(r.UserId);
                var title = Title(r).ToLower();
                why = (why ?? "").Trim();
                var needsReason = mode is "head-return" or "head-reject" or "hr-return" or "hr-reject";
                if (needsReason && why.Length == 0) return "Add a short reason.";

                if (mode.StartsWith("head-"))
                {
                    if (!IsMyReview(r, u)) return "This request is no longer waiting for your review.";
                    r.HeadReviewerId = u.Id;
                    r.HeadReviewedAt = DateTime.Now;
                    if (mode == "head-return")
                    {
                        r.Status = LeaveStatus.Returned;
                        r.Recommendation = "None";
                        r.History.Add(new($"Returned for revision: {why}", u.Name, DateTime.Now));
                        Notify(new() { owner.Id }, $"{u.Name} returned your {title} request for revision.");
                        Log(u, "request", $"Returned {owner.Name}'s {title} for revision", "Returned");
                        return $"Returned to {owner.Name.Split(' ')[0]} with your note.";
                    }
                    var approve = mode == "head-approve";
                    r.Recommendation = approve ? "Recommend Approval" : "Recommend Rejection";
                    r.Status = LeaveStatus.PendingHR;
                    r.History.Add(new(approve ? "Recommended for approval" : $"Recommended for rejection: {why}", u.Name, DateTime.Now));
                    var word = approve ? "approval for" : "rejection of";
                    Notify(Users.Where(x => x.Role == "HR" && x.Active && x.Id != r.UserId).Select(x => x.Id).ToList(),
                        $"{u.Name} recommended {word} {owner.Name}’s {title}.");
                    Notify(new() { owner.Id }, $"Your {title} request was reviewed by {u.Name} and sent to HR.");
                    Log(u, "request", $"Recommended {word} {owner.Name}'s {title}", approve ? "Recommended" : "Rejected");
                    return approve ? $"Recommended. {owner.Name.Split(' ')[0]}’s request moved to HR." : "Rejection recommended. HR makes the final decision.";
                }

                // Only HR makes the final decision (not Dept Heads, not the Admin).
                if (u.Role != "HR" || !mode.StartsWith("hr-")) return "Only HR can make the final decision.";
                if (r.Status != LeaveStatus.PendingHR) return "This request is no longer waiting for HR.";
                if (r.UserId == u.Id) return "You can’t decide your own request. Another HR user must.";
                string done;
                if (mode == "hr-approve")
                {
                    if (r.Kind == "Leave" && r.LeaveTypeId is int tid)
                    {
                        var left = Remaining(owner.Id, tid);
                        if (left < r.Days) return $"Not enough credits: {owner.Name} has {left:0.#} {Title(r)} days left.";
                        var b = Balances[(owner.Id, tid)];
                        Balances[(owner.Id, tid)] = (b.Total, b.Used + r.Days);
                    }
                    r.Status = LeaveStatus.Approved;
                    r.History.Add(new("Approved" + (why.Length > 0 ? $": {why}" : ""), u.Name, DateTime.Now));
                    done = "approved";
                }
                else if (mode == "hr-reject")
                {
                    r.Status = LeaveStatus.Rejected;
                    r.History.Add(new($"Rejected: {why}", u.Name, DateTime.Now));
                    done = "rejected";
                }
                else
                {
                    r.Status = LeaveStatus.Returned;
                    r.History.Add(new($"Returned for revision: {why}", u.Name, DateTime.Now));
                    done = "returned for revision";
                }
                Notify(new() { owner.Id }, $"HR {done} your {title} request.");
                var head = HeadOf(owner);
                if (head != null && head.Id != owner.Id) Notify(new() { head.Id }, $"HR {done} {owner.Name}’s {title}.");
                var status = mode == "hr-approve" ? "Approved" : mode == "hr-reject" ? "Rejected" : "Returned";
                Log(u, "request", $"{char.ToUpper(done[0]) + done[1..]} {owner.Name}'s {title}", status);
                return $"Request {done}.{(mode == "hr-approve" && r.Kind == "Leave" ? $" {r.Days:0.#} day(s) deducted." : "")}";
            }
        }

        // ---------------- My Profile (every role) ----------------

        public static ProfileModel Profile(string uid)
        {
            lock (Gate)
            {
                var u = User(uid);
                var head = HeadOf(u);
                return new ProfileModel
                {
                    Name = u.Name,
                    EmployeeId = u.EmpId,
                    RoleLabel = ShyftUi.RoleLabel(u.Role),
                    Department = u.DeptId == null ? "—" : DeptName(u),
                    Position = u.Position,
                    HireDate = u.Hired,
                    DepartmentHead = head == null ? null : head.Id == u.Id ? "You" : head.Name,
                    Email = u.Email,
                    Phone = u.Phone
                };
            }
        }

        // Only email and phone can be changed by the user themself.
        public static string UpdateProfile(string uid, string email, string? phone)
        {
            lock (Gate)
            {
                var i = Users.FindIndex(u => u.Id == uid);
                email = email.Trim();
                if (Users.Any(u => u.Id != uid && u.Email.Equals(email, StringComparison.OrdinalIgnoreCase)))
                    return "Another account already uses that email address.";
                Users[i] = Users[i] with { Email = email, Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim() };
                return "";
            }
        }

        // ---------------- Department Head pages ----------------

        public static ReviewsPageModel Reviews(string uid, string? tab)
        {
            lock (Gate)
            {
                var u = User(uid);
                var waiting = Requests.Where(r => IsMyReview(r, u)).OrderBy(r => r.CreatedAt).ToList();
                var reviewed = Requests
                    .Where(r => r.HeadReviewerId == u.Id || r.History.Any(h => h.By == u.Name && h.Text.StartsWith("Recommended")))
                    .OrderByDescending(r => r.CreatedAt).ToList();
                tab = tab == "Reviewed" ? "Reviewed" : "Waiting";
                return new ReviewsPageModel
                {
                    Tab = tab,
                    Tabs = new()
                    {
                        new() { Label = "Waiting", Count = waiting.Count, Selected = tab == "Waiting", Url = "/Preview/Reviews?tab=Waiting" },
                        new() { Label = "Reviewed", Selected = tab == "Reviewed", Url = "/Preview/Reviews?tab=Reviewed" },
                    },
                    Waiting = waiting.Select(r => Row(r, u)).ToList(),
                    Reviewed = reviewed.Select(r => Row(r, u)).ToList()
                };
            }
        }

        public static TeamPageModel Team(string uid)
        {
            lock (Gate)
            {
                var u = User(uid);
                var today = DateTime.Today;
                var types = Types.OrderBy(t => t.Id).ToList();
                return new TeamPageModel
                {
                    DeptName = DeptName(u),
                    LeaveTypes = types.Select(t => t.Name).ToList(),
                    // Only this department: a Dept Head never sees other departments.
                    Members = Users.Where(x => x.DeptId == u.DeptId && x.Active && x.Role != "Admin")
                        .Select(m => new TeamMemberModel
                        {
                            Name = m.Name,
                            EmployeeId = m.EmpId,
                            Position = m.Position,
                            IsYou = m.Id == u.Id,
                            OnLeaveToday = ApprovedLeaveIn(new[] { m.Id }, today, today).Any(),
                            DaysLeft = types.Select(t => Remaining(m.Id, t.Id)).ToList()
                        }).ToList()
                };
            }
        }

        // ---------------- HR pages ----------------

        public static HrRequestsPageModel HrRequests(string uid, string? tab)
        {
            lock (Gate)
            {
                var u = User(uid);
                var all = Requests.OrderByDescending(r => r.CreatedAt).ToList();
                var groups = new List<(string Label, List<PRequest> Rows)>
                {
                    ("Pending HR Review", all.Where(r => r.Status == LeaveStatus.PendingHR).Reverse().ToList()),
                    ("With Dept Heads", all.Where(r => r.Status == LeaveStatus.PendingHead).ToList()),
                    ("Approved", all.Where(r => r.Status == LeaveStatus.Approved).ToList()),
                    ("Rejected", all.Where(r => r.Status == LeaveStatus.Rejected).ToList()),
                    ("Returned", all.Where(r => r.Status == LeaveStatus.Returned).ToList()),
                    ("All", all),
                };
                var chosen = groups.Any(g => g.Label == tab) ? tab! : groups[0].Label;
                return new HrRequestsPageModel
                {
                    Tab = chosen,
                    Tabs = groups.Select(g => new TabModel
                    {
                        Label = g.Label,
                        Count = g.Label == "Pending HR Review" ? g.Rows.Count : 0,
                        Selected = g.Label == chosen,
                        Url = "/Preview/HrRequests?tab=" + Uri.EscapeDataString(g.Label)
                    }).ToList(),
                    Rows = groups.First(g => g.Label == chosen).Rows.Select(r => Row(r, u)).ToList()
                };
            }
        }

        public static EmployeesPageModel Employees()
        {
            lock (Gate)
            {
                var types = Types.OrderBy(t => t.Id).ToList();
                return new EmployeesPageModel
                {
                    LeaveTypes = types.Select(t => t.Name).ToList(),
                    Employees = Users.Where(u => u.Role != "Admin").OrderBy(u => u.Name)
                        .Select(u => new EmployeeCreditsModel
                        {
                            Id = u.Id,
                            Name = u.Name,
                            EmployeeId = u.EmpId,
                            Position = u.Position,
                            Department = DeptName(u),
                            RoleLabel = ShyftUi.RoleLabel(u.Role),
                            Active = u.Active,
                            Credits = types.Select(t => new CreditModel
                            {
                                TypeId = t.Id,
                                TypeName = t.Name,
                                Total = Balances[(u.Id, t.Id)].Total,
                                Used = Balances[(u.Id, t.Id)].Used
                            }).ToList()
                        }).ToList()
                };
            }
        }

        // HR sets yearly credits; never below what is already used.
        public static string SetCredits(string hrId, string userId, Dictionary<int, decimal> totals)
        {
            lock (Gate)
            {
                var hr = User(hrId);
                var target = Users.FirstOrDefault(u => u.Id == userId && u.Role != "Admin");
                if (target == null) return "That employee no longer exists.";
                foreach (var (tid, total) in totals)
                {
                    if (!Balances.TryGetValue((userId, tid), out var b)) continue;
                    if (total < b.Used || total > 365)
                        return $"{Type(tid)?.Name} must be between {b.Used:0.#} (already used) and 365.";
                }
                foreach (var (tid, total) in totals)
                    if (Balances.TryGetValue((userId, tid), out var b)) Balances[(userId, tid)] = (total, b.Used);
                Log(hr, "request", $"Adjusted leave credits for {target.Name}", null);
                return $"Credits saved for {target.Name}.";
            }
        }

        public static LeaveTypesPageModel LeaveTypes()
        {
            lock (Gate)
            {
                return new LeaveTypesPageModel
                {
                    Types = Types.OrderBy(t => t.Id).Select(t => new LeaveTypeRowModel
                    {
                        Id = t.Id,
                        RequestCount = Requests.Count(r => r.LeaveTypeId == t.Id),
                        Name = t.Name,
                        DefaultDays = t.Days,
                        UsedByAll = Users.Sum(u => Balances.TryGetValue((u.Id, t.Id), out var b) ? b.Used : 0)
                    }).ToList()
                };
            }
        }

        // New leave types are added to every employee's balance.
        public static string AddLeaveType(string hrId, string? name, decimal? days)
        {
            lock (Gate)
            {
                name = (name ?? "").Trim();
                if (name.Length == 0) return "Enter a name for the leave type.";
                if (days is null or < 1 or > 365) return "Default yearly credits must be between 1 and 365 days.";
                if (Types.Any(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return "That leave type already exists.";
                var type = new PType(Types.Max(t => t.Id) + 1, name, days.Value);
                Types.Add(type);
                foreach (var u in Users) Balances[(u.Id, type.Id)] = (type.Days, 0);
                Log(User(hrId), "request", $"Added leave type {name} ({days:0.#} days)", null);
                return "";
            }
        }

        private static void Notify(List<string> to, string text)
        {
            foreach (var id in to.Distinct())
                Notifs.Insert(0, new PNotif { Id = _nextNotif++, To = id, Text = text, At = DateTime.Now });
        }

        private static void Log(PUser actor, string kind, string text, string? status) =>
            Logs.Insert(0, new PLog(DateTime.Now, actor.Name, actor.Role, kind, text, status));
    }
}
