using Employee_Leave_and_Overtime_Management_System.Controllers;
using Employee_Leave_and_Overtime_Management_System.Helpers;
using Employee_Leave_and_Overtime_Management_System.ViewModel;

namespace Employee_Leave_and_Overtime_Management_System.Services
{
    // FRONT-END PREVIEW ONLY: System Administrator pages, HR Reports and
    // Notifications, on the same in-memory sample data as PreviewStore.cs.
    // Rules follow docs/shyft-roles.md:
    //   - the Admin manages accounts, departments and heads, never requests or credits;
    //   - roles the Admin assigns are Employee, HR and Admin; a Department Head
    //     is made by assigning them as head on the Departments page;
    //   - a department with no head sends its requests straight to HR.
    public static partial class PreviewStore
    {
        public record PReg(int Id, string FirstName, string LastName, string Email, DateTime At)
        {
            public string Name => $"{FirstName} {LastName}";
        }

        // Account requests from the "Create account" page, waiting for the Admin.
        private static readonly List<PReg> Registrations = new()
        {
            new(1, "Bea", "Navarro", "bea.navarro@shyft.ph", DateTime.Now.AddHours(-5)),
            new(2, "Leo", "Castillo", "leo.castillo@shyft.ph", DateTime.Now.AddDays(-3)),
        };
        private static int _nextReg = 3;

        public static readonly string[] AssignableRoles = { "Employee", "HR", "Admin" };

        // Employee IDs: EMP-0001 (Employee), HR-0001 (HR), DH-0001 (Dept Head), ADM-0001 (Admin).
        // An ID never changes after it is given out, even if the role changes later.
        private static string NextEmpId(string role)
        {
            var prefix = role switch { "HR" => "HR", "Admin" => "ADM", "DeptHead" => "DH", _ => "EMP" };
            var max = Users.Where(u => u.EmpId.StartsWith(prefix + "-"))
                .Select(u => int.TryParse(u.EmpId[(prefix.Length + 1)..], out var n) ? n : 0)
                .DefaultIfEmpty(0).Max();
            return $"{prefix}-{max + 1:0000}";
        }

        private static void Replace(PUser updated) => Users[Users.FindIndex(u => u.Id == updated.Id)] = updated;

        private static List<OptionModel> DeptOptions() =>
            Depts.OrderBy(d => d.Name).Select(d => new OptionModel { Value = d.Id, Text = d.Name }).ToList();

        // Requests waiting for a head who is gone go straight to HR, so nothing gets stuck.
        private static void SendWaitingRequestsToHr(PDept d, string why)
        {
            foreach (var r in Requests.Where(r => r.Status == LeaveStatus.PendingHead && User(r.UserId).DeptId == d.Id))
            {
                r.Status = LeaveStatus.PendingHR;
                r.History.Add(new PHistory($"Sent to HR: {why}", "System", DateTime.Now));
            }
        }

        private static void RemoveHeadInternal(PUser admin, PDept d, string why)
        {
            if (d.HeadId == null) return;
            var head = User(d.HeadId);
            Depts[Depts.FindIndex(x => x.Id == d.Id)] = d with { HeadId = null };
            if (head.Role == "DeptHead") Replace(head with { Role = "Employee" });
            SendWaitingRequestsToHr(d, $"{d.Name} has no department head");
            Log(admin, "account", $"Removed {head.Name} as head of {d.Name}{why}", "Needs head");
            Notify(new() { head.Id }, $"You are no longer the department head of {d.Name}.");
        }

        private static PUser NewUser(string first, string last, string email, string role, string? deptId, string position)
        {
            var u = new PUser("u" + (Users.Select(x => int.Parse(x.Id[1..])).Max() + 1), NextEmpId(role),
                $"{first.Trim()} {last.Trim()}", role, role == "Admin" ? null : deptId, position.Trim(), true,
                email.Trim(), null, DateTime.Today);
            Users.Add(u);
            foreach (var t in Types) Balances[(u.Id, t.Id)] = (t.Days, 0);
            return u;
        }

        // Returns an error for the form, or "" when the role/department pair is fine.
        private static string CheckRoleAndDept(string role, string? deptId)
        {
            if (!AssignableRoles.Contains(role)) return "Choose Employee, HR Personnel or System Administrator.";
            if (role != "Admin" && Dept(deptId) == null) return "Choose a department.";
            return "";
        }

        // ================= User Accounts =================

        public static AccountsPageModel Accounts(string adminId, string? tab, string? q)
        {
            lock (Gate)
            {
                var all = Users.OrderBy(u => u.Name).ToList();
                var query = (q ?? "").Trim();
                bool Match(PUser u) => query.Length == 0 ||
                    u.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    u.EmpId.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    u.Email.Contains(query, StringComparison.OrdinalIgnoreCase);

                var groups = new (string Label, Func<PUser, bool> Filter)[]
                {
                    ("All", _ => true), ("Active", u => u.Active), ("Inactive", u => !u.Active),
                };
                tab = tab == "Registrations" || groups.Any(g => g.Label == tab) ? tab! : "All";
                string Url(string t) => "/Preview/Accounts?tab=" + t + (query.Length > 0 ? "&q=" + Uri.EscapeDataString(query) : "");

                var model = new AccountsPageModel
                {
                    Tab = tab,
                    Query = query,
                    Departments = DeptOptions(),
                    Tabs = groups.Select(g => new TabModel { Label = g.Label, Selected = g.Label == tab, Url = Url(g.Label) }).ToList(),
                    Registrations = Registrations.OrderByDescending(r => r.At)
                        .Select(r => new RegistrationRowModel { Id = r.Id, Name = r.Name, Email = r.Email, Ago = ShyftUi.Ago(r.At) }).ToList()
                };
                model.Tabs.Add(new TabModel { Label = "Registrations", Count = Registrations.Count, Selected = tab == "Registrations", Url = Url("Registrations") });

                var filter = groups.FirstOrDefault(g => g.Label == tab).Filter ?? (_ => false);
                model.Accounts = all.Where(u => filter(u) && Match(u)).Select(u => new AccountRowModel
                {
                    Id = u.Id,
                    EmployeeId = u.EmpId,
                    Name = u.Name,
                    Email = u.Email,
                    Role = u.Role,
                    RoleLabel = ShyftUi.RoleLabel(u.Role),
                    DeptId = u.DeptId,
                    Department = u.DeptId == null ? "—" : DeptName(u),
                    Position = u.Position,
                    Active = u.Active,
                    IsMe = u.Id == adminId,
                    IsHead = Depts.Any(d => d.HeadId == u.Id),
                    Phone = u.Phone,
                    Hired = u.Hired
                }).ToList();
                return model;
            }
        }

        // Returns (error, message). New accounts use the sample password in the preview.
        public static (string Error, string Message) CreateAccount(string adminId, CreateAccountForm f)
        {
            lock (Gate)
            {
                var err = CheckRoleAndDept(f.Role, f.DeptId);
                if (err.Length > 0) return (err, "");
                if (Users.Any(u => u.Email.Equals(f.Email.Trim(), StringComparison.OrdinalIgnoreCase)))
                    return ("An account with this email already exists.", "");
                var u = NewUser(f.FirstName, f.LastName, f.Email, f.Role, f.DeptId, f.Position);
                Log(User(adminId), "account", $"Created {ShyftUi.RoleLabel(u.Role)} account for {u.Name} ({u.EmpId})", "Active");
                return ("", $"Account created for {u.Name}. Employee ID: {u.EmpId}.");
            }
        }

        public static string ApproveRegistration(string adminId, int regId, string role, string? deptId, string? position)
        {
            lock (Gate)
            {
                var reg = Registrations.FirstOrDefault(r => r.Id == regId);
                if (reg == null) return "That account request no longer exists.";
                var err = CheckRoleAndDept(role, deptId);
                if (err.Length > 0) return err;
                if (string.IsNullOrWhiteSpace(position)) return "Enter the position.";
                Registrations.Remove(reg);
                var u = NewUser(reg.FirstName, reg.LastName, reg.Email, role, deptId, position);
                Log(User(adminId), "account", $"Approved {u.Name}'s account request as {ShyftUi.RoleLabel(role)} ({u.EmpId})", "Active");
                return $"{u.Name} approved. Employee ID: {u.EmpId}.";
            }
        }

        public static string DeclineRegistration(string adminId, int regId)
        {
            lock (Gate)
            {
                var reg = Registrations.FirstOrDefault(r => r.Id == regId);
                if (reg == null) return "That account request no longer exists.";
                Registrations.Remove(reg);
                Log(User(adminId), "account", $"Declined {reg.Name}'s account request", "Rejected");
                return $"{reg.Name}'s account request was declined.";
            }
        }

        public static string SetActive(string adminId, string userId, bool active)
        {
            lock (Gate)
            {
                var admin = User(adminId);
                var u = Users.FirstOrDefault(x => x.Id == userId);
                if (u == null) return "That account no longer exists.";
                if (u.Id == adminId) return "You can’t deactivate your own account.";
                if (u.Active == active) return $"{u.Name} is already {(active ? "active" : "inactive")}.";
                if (!active && u.Role == "Admin" && Users.Count(x => x.Role == "Admin" && x.Active) == 1)
                    return "The system needs at least one active System Administrator.";

                if (!active)
                    foreach (var d in Depts.Where(d => d.HeadId == u.Id).ToList())
                        RemoveHeadInternal(admin, d, " (account deactivated)");

                Replace(User(userId) with { Active = active });
                Log(admin, "account", $"{(active ? "Activated" : "Deactivated")} {u.Name}", active ? "Active" : "Inactive");
                return $"{u.Name} is now {(active ? "active" : "inactive")}.";
            }
        }

        public static string ChangeRole(string adminId, string userId, string role, string? deptId)
        {
            lock (Gate)
            {
                var u = Users.FirstOrDefault(x => x.Id == userId);
                if (u == null) return "That account no longer exists.";
                if (u.Id == adminId) return "You can’t change your own role.";
                var head = Depts.FirstOrDefault(d => d.HeadId == u.Id);
                if (head != null) return $"{u.Name} is head of {head.Name}. Remove them as head on the Departments page first.";
                var err = CheckRoleAndDept(role, deptId);
                if (err.Length > 0) return err;
                if (u.Role == "Admin" && role != "Admin" && Users.Count(x => x.Role == "Admin" && x.Active) == 1)
                    return "The system needs at least one System Administrator.";
                Replace(u with { Role = role, DeptId = role == "Admin" ? null : deptId });

                // Moved to a department with no head: their waiting requests go to HR instead of getting stuck.
                var moved = User(userId);
                if (RouteFor(moved).Status == LeaveStatus.PendingHR)
                    foreach (var r in Requests.Where(r => r.UserId == userId && r.Status == LeaveStatus.PendingHead))
                    {
                        r.Status = LeaveStatus.PendingHR;
                        r.History.Add(new PHistory($"Sent to HR: {(Dept(moved.DeptId)?.Name ?? "no department")} has no department head", "System", DateTime.Now));
                    }
                Log(User(adminId), "account", $"Changed {u.Name}'s role to {ShyftUi.RoleLabel(role)}", "Active");
                Notify(new() { u.Id }, $"Your role is now {ShyftUi.RoleLabel(role)}.");
                return $"{u.Name} is now {ShyftUi.RoleLabel(role)}.";
            }
        }

        // ================= Departments =================

        public static DepartmentsPageModel Departments()
        {
            lock (Gate)
            {
                return new DepartmentsPageModel
                {
                    Departments = Depts.OrderBy(d => d.Name).Select(d => new DeptRowModel
                    {
                        Id = d.Id,
                        Name = d.Name,
                        HeadId = d.HeadId,
                        HeadName = d.HeadId == null ? null : User(d.HeadId).Name,
                        Members = Users.Count(u => u.DeptId == d.Id && u.Active),
                        AllMembers = Users.Count(u => u.DeptId == d.Id),
                        WaitingForHead = Requests.Count(r => r.Status == LeaveStatus.PendingHead && User(r.UserId).DeptId == d.Id),
                        // Only regular Employees can become a head; HR and Admin keep their own roles.
                        Candidates = Users.Where(u => u.DeptId == d.Id && u.Active && u.Role == "Employee")
                            .OrderBy(u => u.Name).Select(u => new OptionModel { Value = u.Id, Text = $"{u.Name} · {u.Position}" }).ToList()
                    }).ToList()
                };
            }
        }

        public static string AddDepartment(string adminId, string? name)
        {
            lock (Gate)
            {
                name = (name ?? "").Trim();
                if (name.Length == 0) return "Enter a department name.";
                if (name.Length > 100) return "Department names can be up to 100 characters.";
                if (Depts.Any(d => d.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return "That department already exists.";
                Depts.Add(new PDept("d" + (Depts.Select(d => int.Parse(d.Id[1..])).Max() + 1), name, null));
                Log(User(adminId), "account", $"Added the {name} department", "Needs head");
                return "";
            }
        }

        public static string AssignHead(string adminId, string deptId, string userId)
        {
            lock (Gate)
            {
                var admin = User(adminId);
                var d = Dept(deptId);
                if (d == null) return "That department no longer exists.";
                var u = Users.FirstOrDefault(x => x.Id == userId);
                if (u == null || !u.Active || u.DeptId != d.Id || u.Role != "Employee")
                    return $"Choose an active employee from {d.Name}.";

                if (d.HeadId != null) RemoveHeadInternal(admin, d, $" (replaced by {u.Name})");
                d = Dept(deptId)!;
                Depts[Depts.FindIndex(x => x.Id == d.Id)] = d with { HeadId = u.Id };
                Replace(u with { Role = "DeptHead" });

                // The new head's own waiting requests skip their review (they go to HR).
                foreach (var r in Requests.Where(r => r.UserId == u.Id && r.Status == LeaveStatus.PendingHead))
                {
                    r.Status = LeaveStatus.PendingHR;
                    r.History.Add(new PHistory("Sent to HR: requester is now the department head", "System", DateTime.Now));
                }
                Log(admin, "account", $"Assigned {u.Name} as head of {d.Name}", "Active");
                Notify(new() { u.Id }, $"You are now the department head of {d.Name}. Requests from your team will come to you first.");
                return $"{u.Name} is now head of {d.Name}.";
            }
        }

        public static string RemoveHead(string adminId, string deptId)
        {
            lock (Gate)
            {
                var d = Dept(deptId);
                if (d == null) return "That department no longer exists.";
                if (d.HeadId == null) return $"{d.Name} has no head.";
                var name = User(d.HeadId).Name;
                RemoveHeadInternal(User(adminId), d, "");
                return $"{name} is no longer head of {d.Name}. Its requests now go straight to HR.";
            }
        }

        // ================= Activity Log =================

        public static LogsPageModel ActivityLog(string? tab)
        {
            lock (Gate)
            {
                var groups = new (string Label, string? Kind)[] { ("All", null), ("Requests", "request"), ("Accounts", "account") };
                tab = groups.Any(g => g.Label == tab) ? tab! : "All";
                var kind = groups.First(g => g.Label == tab).Kind;
                return new LogsPageModel
                {
                    Tabs = groups.Select(g => new TabModel { Label = g.Label, Selected = g.Label == tab, Url = "/Preview/Logs?tab=" + g.Label }).ToList(),
                    Rows = Logs.Where(l => kind == null || l.Kind == kind).OrderByDescending(l => l.At).Select(l => new LogRowModel
                    {
                        When = l.At.ToString("MMM d, yyyy · h:mm tt"),
                        Ago = ShyftUi.Ago(l.At),
                        Actor = l.Actor,
                        RoleLabel = ShyftUi.RoleLabel(l.Role),
                        Text = l.Text,
                        Status = l.Status,
                        Kind = l.Kind == "account" ? "Account" : "Request"
                    }).ToList()
                };
            }
        }

        // ================= HR Reports =================

        public static HrReportsModel HrReports()
        {
            lock (Gate)
            {
                var staff = Users.Where(u => u.Active && u.Role != "Admin").ToList();
                var ids = staff.Select(u => u.Id).ToHashSet();
                var approved = Requests.Count(r => r.Status == LeaveStatus.Approved);
                var rejected = Requests.Count(r => r.Status == LeaveStatus.Rejected);
                var today = DateTime.Today;

                return new HrReportsModel
                {
                    Year = today.Year,
                    GeneratedAt = DateTime.Now,
                    Employees = staff.Count,
                    TotalRequests = Requests.Count,
                    Approved = approved,
                    Rejected = rejected,
                    Open = Requests.Count(r => IsOpen(r.Status)),
                    ApprovalRate = approved + rejected == 0 ? 0 : (int)Math.Round(100.0 * approved / (approved + rejected)),
                    OvertimeHours = Requests.Where(r => r.Kind == "Overtime" && r.Status == LeaveStatus.Approved).Sum(r => r.Hours),
                    UndertimeHours = Requests.Where(r => r.Kind == "Undertime" && r.Status == LeaveStatus.Approved).Sum(r => r.Hours),
                    ByType = Types.OrderBy(t => t.Id).Select(t => new TypeReportRow
                    {
                        Name = t.Name,
                        Credits = staff.Sum(u => Balances[(u.Id, t.Id)].Total),
                        Used = staff.Sum(u => Balances[(u.Id, t.Id)].Used),
                        Pending = staff.Sum(u => PendingDays(u.Id, t.Id))
                    }).ToList(),
                    ByDept = Depts.OrderBy(d => d.Name).Select(d =>
                    {
                        var members = staff.Where(u => u.DeptId == d.Id).Select(u => u.Id).ToList();
                        return new DeptReportRow
                        {
                            Name = d.Name,
                            Head = d.HeadId == null ? "—" : User(d.HeadId).Name,
                            Employees = members.Count,
                            DaysUsed = members.Sum(id => Types.Sum(t => Balances[(id, t.Id)].Used)),
                            Approved = Requests.Count(r => members.Contains(r.UserId) && r.Status == LeaveStatus.Approved),
                            Pending = Requests.Count(r => members.Contains(r.UserId) && (r.Status == LeaveStatus.PendingHead || r.Status == LeaveStatus.PendingHR)),
                            OnLeaveToday = ApprovedLeaveIn(members, today, today).Count
                        };
                    }).ToList(),
                    ByStatus = new[] { LeaveStatus.PendingHead, LeaveStatus.PendingHR, LeaveStatus.Returned, LeaveStatus.Approved, LeaveStatus.Rejected, LeaveStatus.Cancelled }
                        .Select(s => new OptionModel { Text = ShyftUi.FullStatus(s), Value = Requests.Count(r => r.Status == s).ToString() }).ToList()
                };
            }
        }

        // ================= Notifications (every role) =================

        // Shows the user's notifications, then marks them as read.
        public static NotificationsPageModel Notifications(string uid)
        {
            lock (Gate)
            {
                var mine = Notifs.Where(n => n.To == uid).OrderByDescending(n => n.At).ToList();
                var model = new NotificationsPageModel
                {
                    Items = mine.Select(n => new NotificationRowModel { Text = n.Text, Ago = ShyftUi.Ago(n.At), Unread = !n.Read }).ToList()
                };
                foreach (var n in mine) n.Read = true;
                return model;
            }
        }
    }
}
