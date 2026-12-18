using System.Text.RegularExpressions;
using Employee_Leave_and_Overtime_Management_System.Controllers;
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
    // Leave, overtime and undertime requests in one place, for the real
    // (database) pages: listing, details, the Department Head's
    // recommendation, HR's final decision, and cancelling.
    //
    // The tables have no columns for the head's recommendation, remarks or a
    // history, so those are kept in the Activity Log: every entry about a
    // request ends with a tag like "[leave#5]" or "[overtime#2]". The tag is
    // hidden wherever the log is shown (see Untag). No migration is needed.
    public class RequestCenter
    {
        public const string HeadPosition = "Department Head";

        private readonly EmploymentLeaveAndOvertimeManagementDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public RequestCenter(
            EmploymentLeaveAndOvertimeManagementDbContext db,
            UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        // One request of any kind.
        public class Req
        {
            public string Kind { get; init; } = RequestRules.Leave;   // Leave | Overtime | Undertime
            public int Id { get; init; }
            public Employee Employee { get; init; } = null!;
            public string Status { get; set; } = "";
            public DateTime Filed { get; init; }
            public string Title { get; init; } = "";
            public string When { get; init; } = "";
            public string Length { get; init; } = "";
            public decimal Days { get; init; }            // leave only
            public decimal Hours { get; init; }           // overtime / undertime
            public int? LeaveTypeId { get; init; }
            public string Reason { get; init; } = "";
            public DateTime From { get; init; }
            public DateTime To { get; init; }
            public TimeSpan? Start { get; init; }
            public TimeSpan? End { get; init; }
            public object Entity { get; init; } = null!;  // the LeaveRequest / OvertimeRequest / UnderTimeRequest

            public string OwnerName => $"{Employee.FirstName} {Employee.LastName}".Trim();
            public string Tag => RequestCenter.Tag(Kind, Id);

            public void SetStatus(string status)
            {
                Status = status;
                switch (Entity)
                {
                    case LeaveRequest l: l.Status = status; break;
                    case OvertimeRequest o: o.Status = status; break;
                    case UnderTimeRequest u: u.Status = status; break;
                }
            }
        }

        // ---------- tags in the Activity Log ----------

        public static string Tag(string kind, int id) => $"[{kind.ToLowerInvariant()}#{id}]";

        private static readonly Regex TagPattern =
            new(@"\s*\[(leave|overtime|undertime)#\d+\]", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static string Untag(string text) => TagPattern.Replace(text ?? "", "").Trim();

        public static string NormalKind(string? kind) => kind?.ToLowerInvariant() switch
        {
            "overtime" => RequestRules.Overtime,
            "undertime" => RequestRules.Undertime,
            _ => RequestRules.Leave
        };

        // ---------- loading ----------

        // All requests, or only those of the given employees. Newest first.
        public async Task<List<Req>> LoadAsync(ICollection<int>? employeeIds = null)
        {
            var leaveQuery = _db.LeaveRequests
                .Include(r => r.LeaveType)
                .Include(r => r.Employee).ThenInclude(e => e!.Department)
                .Include(r => r.Employee).ThenInclude(e => e!.ApplicationUser)
                .AsQueryable();
            var otQuery = _db.OvertimeRequests
                .Include(r => r.Employee).ThenInclude(e => e!.Department)
                .Include(r => r.Employee).ThenInclude(e => e!.ApplicationUser)
                .AsQueryable();
            var utQuery = _db.UnderTimeRequest
                .Include(r => r.Employee).ThenInclude(e => e!.Department)
                .Include(r => r.Employee).ThenInclude(e => e!.ApplicationUser)
                .AsQueryable();

            if (employeeIds != null)
            {
                leaveQuery = leaveQuery.Where(r => employeeIds.Contains(r.EmployeeId));
                otQuery = otQuery.Where(r => employeeIds.Contains(r.EmployeeId));
                utQuery = utQuery.Where(r => employeeIds.Contains(r.EmployeeId));
            }

            var all = new List<Req>();
            all.AddRange((await leaveQuery.ToListAsync()).Where(r => r.Employee != null).Select(FromLeave));
            all.AddRange((await otQuery.ToListAsync()).Where(r => r.Employee != null).Select(FromOvertime));
            all.AddRange((await utQuery.ToListAsync()).Where(r => r.Employee != null).Select(FromUndertime));

            return all.OrderByDescending(r => r.Filed).ToList();
        }

        public async Task<Req?> FindAsync(string? kind, int id)
        {
            switch (NormalKind(kind))
            {
                case RequestRules.Overtime:
                    var o = await _db.OvertimeRequests
                        .Include(r => r.Employee).ThenInclude(e => e!.Department)
                        .Include(r => r.Employee).ThenInclude(e => e!.ApplicationUser)
                        .FirstOrDefaultAsync(r => r.Id == id);
                    return o?.Employee == null ? null : FromOvertime(o);

                case RequestRules.Undertime:
                    var u = await _db.UnderTimeRequest
                        .Include(r => r.Employee).ThenInclude(e => e!.Department)
                        .Include(r => r.Employee).ThenInclude(e => e!.ApplicationUser)
                        .FirstOrDefaultAsync(r => r.Id == id);
                    return u?.Employee == null ? null : FromUndertime(u);

                default:
                    var l = await _db.LeaveRequests
                        .Include(r => r.LeaveType)
                        .Include(r => r.Employee).ThenInclude(e => e!.Department)
                        .Include(r => r.Employee).ThenInclude(e => e!.ApplicationUser)
                        .FirstOrDefaultAsync(r => r.Id == id);
                    return l?.Employee == null ? null : FromLeave(l);
            }
        }

        // Holidays HR manages (leave days are calendar days and no longer skip them).
        private HashSet<DateTime>? _holidays;
        private HashSet<DateTime> Holidays => _holidays ??= _db.Holidays.AsNoTracking()
            .Select(h => h.Date).ToList()
            .Select(d => d.Date).ToHashSet();

        private Req FromLeave(LeaveRequest r)
        {
            var name = r.LeaveType?.LeaveName ?? "Leave";
            var days = LeaveRules.LeaveDays(r.StartDate, r.EndDate);   // calendar days (SRS LEAVE-3)

            return new Req
            {
                Kind = RequestRules.Leave,
                Id = r.Id,
                Employee = r.Employee!,
                Status = r.Status,
                Filed = r.DateFiled,
                Title = name.Contains("Leave") ? name : name + " Leave",
                When = r.StartDate.Date == r.EndDate.Date
                    ? r.StartDate.ToString("MMM d, yyyy")
                    : $"{r.StartDate:MMM d} – {r.EndDate:MMM d, yyyy}",
                Length = ShyftUi.Plural(days, "day"),
                Days = days,
                LeaveTypeId = r.LeaveTypeId,
                Reason = r.Reason,
                From = r.StartDate.Date,
                To = r.EndDate.Date,
                Entity = r
            };
        }

        private static Req FromOvertime(OvertimeRequest r)
        {
            var hours = r.Hours > 0 ? r.Hours : Math.Round(RequestRules.Hours(r.StartTime, r.EndTime), 1);

            return new Req
            {
                Kind = RequestRules.Overtime,
                Id = r.Id,
                Employee = r.Employee!,
                Status = r.Status,
                Filed = r.DateFiled,
                Title = "Overtime",
                When = $"{r.OvertimeDate:MMM d, yyyy} · {Time(r.StartTime)} – {Time(r.EndTime)}",
                Length = ShyftUi.Plural(hours, "hr"),
                Hours = hours,
                Reason = r.Reason,
                From = r.OvertimeDate.Date,
                To = r.OvertimeDate.Date,
                Start = r.StartTime,
                End = r.EndTime,
                Entity = r
            };
        }

        private static Req FromUndertime(UnderTimeRequest r)
        {
            var hours = Math.Round(RequestRules.Hours(r.RequestedStartTime, r.RequestedEndTime), 1);

            return new Req
            {
                Kind = RequestRules.Undertime,
                Id = r.Id,
                Employee = r.Employee!,
                Status = r.Status,
                Filed = r.DateFiled,
                Title = "Undertime",
                When = $"{r.RequestDate:MMM d, yyyy} · leaves {Time(r.RequestedStartTime)} (shift ends {Time(r.RequestedEndTime)})",
                Length = ShyftUi.Plural(hours, "hr"),
                Hours = hours,
                Reason = r.Reason,
                From = r.RequestDate.Date,
                To = r.RequestDate.Date,
                Start = r.RequestedStartTime,
                End = r.RequestedEndTime,
                Entity = r
            };
        }

        public static string Time(TimeSpan t) => DateTime.Today.Add(t).ToString("h:mm tt");

        // ---------- people ----------

        // The active head of the employee's department (not the employee).
        public async Task<Employee?> HeadOfAsync(Employee employee) =>
            await _db.Employees
                .Include(e => e.ApplicationUser)
                .Where(e => e.DepartmentId == employee.DepartmentId &&
                            e.Position == HeadPosition &&
                            e.Id != employee.Id &&
                            (e.ApplicationUser == null || e.ApplicationUser.IsActive))
                .FirstOrDefaultAsync();

        public async Task<Employee?> EmployeeOfAsync(ApplicationUser user) =>
            await _db.Employees
                .Include(e => e.Department)
                .FirstOrDefaultAsync(e => e.ApplicationUserId == user.Id)
            ?? await _db.Employees
                .Include(e => e.Department)
                .FirstOrDefaultAsync(e => e.Email == user.Email);

        // Who reviews a new (or resubmitted) request first.
        public async Task<(string Status, string Note, string Reviewer)> RouteAsync(Employee employee)
        {
            if (employee.Position == HeadPosition)
                return (LeaveStatus.PendingHR, "You are the department head, so it goes straight to HR.", "HR");

            var head = await HeadOfAsync(employee);

            if (head == null)
                return (LeaveStatus.PendingHR,
                    $"{employee.Department?.DepartmentName ?? "Your department"} has no department head, so it goes straight to HR.", "HR");

            var name = $"{head.FirstName} {head.LastName}".Trim();

            // A head who is on leave doesn't receive requests: they go to HR.
            if (await OnLeaveUntilAsync(head.Id) is DateTime until)
                return (LeaveStatus.PendingHR,
                    $"{name} (Department Head) is on leave until {until:MMM d}, so it goes straight to HR.", "HR");

            return (LeaveStatus.PendingHead, $"{name} (Department Head) reviews it first, then HR decides.", name);
        }

        // ---------- who is on leave ----------

        // The last day of the approved leave covering today (joined
        // back-to-back leave counts as one), or null if not on leave.
        public async Task<DateTime?> OnLeaveUntilAsync(int employeeId)
        {
            var today = DateTime.Today;

            var leave = await _db.LeaveRequests
                .Where(r => r.EmployeeId == employeeId && r.StatusId == StatusIds.Approved && r.EndDate >= today)
                .Select(r => new { r.StartDate, r.EndDate })
                .ToListAsync();

            if (!leave.Any(r => r.StartDate.Date <= today && r.EndDate.Date >= today))
                return null;

            var until = today;
            bool extended;
            do
            {
                extended = false;
                foreach (var r in leave)
                {
                    if (r.StartDate.Date <= until.AddDays(1) && r.EndDate.Date > until)
                    {
                        until = r.EndDate.Date;
                        extended = true;
                    }
                }
            } while (extended);

            return until;
        }

        public record Away(string Name, string Role, string Department, DateTime Until);

        // HR users and Department Heads who are on approved leave today.
        public async Task<List<Away>> ApproversAwayAsync()
        {
            var today = DateTime.Today;
            var result = new List<Away>();

            var onLeave = await _db.LeaveRequests
                .Where(r => r.StatusId == StatusIds.Approved && r.StartDate <= today && r.EndDate >= today)
                .Select(r => r.EmployeeId)
                .Distinct()
                .ToListAsync();

            var people = await _db.Employees
                .Include(e => e.ApplicationUser)
                .Include(e => e.Department)
                .Where(e => onLeave.Contains(e.Id) && e.ApplicationUser != null && e.ApplicationUser.IsActive)
                .ToListAsync();

            foreach (var e in people)
            {
                var roles = await _userManager.GetRolesAsync(e.ApplicationUser!);
                var role = roles.Contains("HR") ? "HR Personnel"
                         : roles.Contains("DepartmentHead") || e.Position == HeadPosition ? "Department Head"
                         : null;

                if (role != null && await OnLeaveUntilAsync(e.Id) is DateTime until)
                    result.Add(new Away($"{e.FirstName} {e.LastName}".Trim(), role,
                        e.Department?.DepartmentName ?? "—", until));
            }

            return result.OrderBy(a => a.Role).ThenBy(a => a.Name).ToList();
        }

        // "On leave today: Maria Santos (HR, until Dec 14) · Ramon Aquino (Head of Finance, until Dec 16)."
        public static string? AwayText(List<Away> away) =>
            away.Count == 0 ? null :
            "Approvers on leave today: " + string.Join(" · ", away.Select(a =>
                $"{a.Name} ({(a.Role == "HR Personnel" ? "HR" : "Head of " + a.Department)}, back after {a.Until:MMM d})")) +
            (away.Any(a => a.Role == "Department Head") ? ". Their departments’ requests come straight to HR meanwhile." : ".");

        // Requests waiting for a head who is now on leave (or gone) move on to HR,
        // so nothing waits while the head is away. Saves its own changes.
        public async Task<int> SendWaitingForAwayHeadsToHrAsync()
        {
            var waiting = (await LoadAsync()).Where(r => r.Status == LeaveStatus.PendingHead).ToList();
            var moved = 0;

            foreach (var group in waiting.GroupBy(r => r.Employee.DepartmentId))
            {
                var anyone = group.First().Employee;
                var head = await HeadOfAsync(anyone);
                DateTime? until = head == null ? null : await OnLeaveUntilAsync(head.Id);

                if (head != null && until == null) continue;

                foreach (var r in group)
                {
                    // The head's own requests never wait for themselves (already HR), skip safety.
                    r.SetStatus(LeaveStatus.PendingHR);
                    Log($"{r.Kind} Sent to HR",
                        head == null
                            ? $"{r.OwnerName}'s {r.Title.ToLowerInvariant()} request ({r.When}) went to HR because the department has no head"
                            : $"{r.OwnerName}'s {r.Title.ToLowerInvariant()} request ({r.When}) went to HR because {head.FirstName} {head.LastName} (Department Head) is on leave until {until:MMM d}",
                        "Shyft", r);
                    moved++;
                }
            }

            if (moved > 0) await _db.SaveChangesAsync();
            return moved;
        }

        // ---------- recommendations and history (from the Activity Log) ----------

        // tag -> "Recommend Approval" / "Recommend Rejection" (latest head review
        // since the request was last filed or edited).
        public async Task<Dictionary<string, string>> RecommendationsAsync()
        {
            // From RequestHistory: the head's latest recommendation per request
            // (a Return or Resubmit clears it).
            var steps = await _db.RequestHistories
                .Where(h => h.Action == "Recommended" || h.Action == "Not Recommended" ||
                            h.Action == "Resubmitted" || h.Action == "Returned")
                .OrderBy(h => h.ActedAt).ThenBy(h => h.Id)
                .ToListAsync();

            var result = new Dictionary<string, string>();

            foreach (var h in steps)
            {
                var tag = Tag(h.RequestType, h.RequestId);

                if (h.Action == "Not Recommended")
                    result[tag] = RequestRules.Recommendation(false);
                else if (h.Action == "Recommended")
                    result[tag] = RequestRules.Recommendation(true);
                else
                    result.Remove(tag);
            }

            return result;
        }

        // A request's history (RequestHistory), oldest first, with who did it and the reason.
        public async Task<List<RequestHistory>> HistoryOfAsync(Req r) =>
            await _db.RequestHistories
                .Include(h => h.ActedBy)
                .Include(h => h.Reason)
                .Where(h => h.RequestType == r.Kind && h.RequestId == r.Id)
                .OrderBy(h => h.ActedAt).ThenBy(h => h.Id)
                .ToListAsync();

        public async Task<List<ActivityLog>> LogsOfAsync(Req r)
        {
            var tag = r.Tag;
            return await _db.ActivityLogs
                .Where(l => l.Description.Contains(tag))
                .OrderBy(l => l.CreatedAt)
                .ToListAsync();
        }

        public void Log(string action, string description, string by, Req? r = null)
        {
            var text = description + (r == null ? "" : " " + r.Tag);

            if (text.Length > 500)
            {
                var tag = r == null ? "" : " " + r.Tag;
                text = text[..(497 - tag.Length)] + "..." + tag;
            }

            _db.ActivityLogs.Add(new ActivityLog
            {
                Action = action,
                Description = text,
                PerformedBy = by.Length > 150 ? by[..150] : by,
                CreatedAt = DateTime.Now
            });
        }

        // ---------- rows for the pages ----------

        public RequestRowModel Row(Req r, int? myEmployeeId, Dictionary<string, string>? recommendations = null)
        {
            var row = new RequestRowModel
            {
                Id = r.Id,
                Kind = r.Kind,
                OwnerName = r.OwnerName,
                OwnerDept = r.Employee.Department?.DepartmentName ?? "—",
                Title = r.Title,
                When = r.When,
                Length = r.Length,
                Icon = r.Kind == RequestRules.Leave
                    ? (r.Title.Contains("Sick") ? "umbrella" : "calendar")
                    : "clock",
                Status = r.Status,
                Reason = r.Reason,
                IsMine = myEmployeeId != null && r.Employee.Id == myEmployeeId,
                Recommendation = recommendations != null && recommendations.TryGetValue(r.Tag, out var rec) ? rec : "None"
            };

            if (r.Kind == RequestRules.Leave)
                row.DeductNote = $"{r.Days:0.#} {r.Title} day(s) will be deducted from {r.OwnerName}.";
            else
                row.DeductNote = $"{r.Length} of {r.Kind.ToLowerInvariant()} for {r.OwnerName}. No leave credits are used.";

            return row;
        }

        // ---------- decisions ----------

        // mode: head-approve | head-reject | head-return | hr-approve | hr-reject | hr-return
        // Returns the message to show.
        // reason: one of RequestRules.DecisionReasons (rejecting / returning only).
        public async Task<string> DecideAsync(ApplicationUser actor, string kind, int id, string mode, string? why, string? reason = null)
        {
            why = (why ?? "").Trim();
            var category = RequestRules.NeedsReason(mode) ? RequestRules.CleanReason(reason) : null;
            var cat = category == null ? "" : $". Category: {category}";

            if (RequestRules.NeedsReason(mode) && why.Length == 0)
                return "Add a short reason.";

            var r = await FindAsync(kind, id);
            if (r == null) return "That request no longer exists.";

            var roles = await _userManager.GetRolesAsync(actor);
            var actorEmployee = await EmployeeOfAsync(actor);
            var actorName = $"{actor.FirstName} {actor.LastName}".Trim();
            var isOwner = actorEmployee != null && actorEmployee.Id == r.Employee.Id;

            // Approvers on leave don't decide: other HR / HR (for heads) handle it.
            if (actorEmployee != null && await OnLeaveUntilAsync(actorEmployee.Id) is DateTime away)
                return $"You’re on leave until {away:MMM d}, so you can’t review requests now. " +
                       (mode.StartsWith("head-") ? "Requests from your department go to HR while you’re away." : "Another HR user will decide.");
            var what = $"{r.OwnerName}'s {r.Title.ToLowerInvariant()} request ({r.When})";

            if (mode.StartsWith("head-"))
            {
                var head = await HeadOfAsync(r.Employee);
                var isHead = roles.Contains("DepartmentHead") && head != null && actorEmployee != null && head.Id == actorEmployee.Id;

                var error = RequestRules.CheckHeadReview(r.Status, isHead, isOwner);
                if (error != null) return error;

                if (mode == "head-return")
                {
                    r.SetStatus(LeaveStatus.Returned);
                    Log($"{r.Kind} Returned", $"Returned {what} for revision{cat}. Remarks: {why}", actorName, r);
                    await _db.SaveChangesAsync();
                    return $"Returned to {r.Employee.FirstName} with your note.";
                }

                var approve = mode == "head-approve";
                r.SetStatus(LeaveStatus.PendingHR);
                Log(approve ? $"{r.Kind} Recommended" : $"{r.Kind} Not Recommended",
                    (approve ? $"Recommended approval of {what}" : $"Recommended rejection of {what}{cat}") +
                    (why.Length > 0 ? $". Remarks: {why}" : ""), actorName, r);
                await _db.SaveChangesAsync();

                return approve
                    ? $"Recommended. {r.Employee.FirstName}’s request moved to HR."
                    : "Rejection recommended. HR makes the final decision.";
            }

            var hrError = RequestRules.CheckHrDecision(roles.Contains("HR") ? "HR" : "", r.Status, isOwner);
            if (hrError != null) return hrError;

            switch (mode)
            {
                case "hr-approve":
                    var deducted = "";

                    // A leave that needs a document (medical / birth certificate) waits until HR has it.
                    if (r.Kind == RequestRules.Leave &&
                        await _db.LeaveDocuments.FirstOrDefaultAsync(d => d.LeaveRequestId == r.Id && d.ReceivedAt == null) is LeaveDocument missing)
                        return $"Mark the {missing.DocumentType.ToLowerInvariant()} as received first (open the request's details).";

                    if (r.Kind == RequestRules.Leave && r.LeaveTypeId is int typeId)
                    {
                        var type = await _db.LeaveTypes.FindAsync(typeId);
                        if (type == null) return "That leave type no longer exists.";

                        // This year's credits and remaining days (created from the default if missing).
                        var balance = (await new LeaveLedger(_db).GetOrCreateAsync(r.Employee.Id, type)).Balance!;
                        var left = balance.RemainingDays;

                        if (!RequestRules.HasCredits(left, r.Days))
                            return $"Not enough credits: {r.OwnerName} has {left} {r.Title} day(s) left. Return or reject it instead.";

                        // Only HR approval takes the days off the remaining balance.
                        balance.RemainingDays -= (int)Math.Ceiling(r.Days);
                        deducted = $" {r.Days:0.#} day(s) deducted.";
                    }

                    r.SetStatus(LeaveStatus.Approved);
                    Log($"{r.Kind} Approved", $"Approved {what}" + (why.Length > 0 ? $". Remarks: {why}" : ""), actorName, r);
                    await _db.SaveChangesAsync();
                    return "Request approved." + deducted;

                case "hr-reject":
                    r.SetStatus(LeaveStatus.Rejected);
                    Log($"{r.Kind} Rejected", $"Rejected {what}{cat}. Reason: {why}", actorName, r);
                    await _db.SaveChangesAsync();
                    return "Request rejected. No credits were deducted.";

                case "hr-return":
                    r.SetStatus(LeaveStatus.Returned);
                    Log($"{r.Kind} Returned", $"Returned {what} for revision{cat}. Remarks: {why}", actorName, r);
                    await _db.SaveChangesAsync();
                    return "Request returned for revision.";

                default:
                    return "Unknown action.";
            }
        }

        // A department lost its head (removed or deactivated): requests that were
        // waiting for the head would be stuck, so they move on to HR.
        // Saves nothing itself; the caller saves. Returns how many moved.
        public async Task<int> SendWaitingToHrAsync(int departmentId, string by)
        {
            var ids = await _db.Employees
                .Where(e => e.DepartmentId == departmentId)
                .Select(e => e.Id)
                .ToListAsync();

            var waiting = (await LoadAsync(ids))
                .Where(r => r.Status == LeaveStatus.PendingHead)
                .ToList();

            foreach (var r in waiting)
            {
                r.SetStatus(LeaveStatus.PendingHR);
                Log($"{r.Kind} Sent to HR",
                    $"{r.OwnerName}'s {r.Title.ToLowerInvariant()} request ({r.When}) went to HR because the department has no head now",
                    by, r);
            }

            return waiting.Count;
        }

        // The owner cancels a request nobody has decided yet.
        public async Task<string> CancelAsync(ApplicationUser owner, string kind, int id)
        {
            var r = await FindAsync(kind, id);
            var me = await EmployeeOfAsync(owner);

            if (r == null || me == null || r.Employee.Id != me.Id)
                return "That request no longer exists.";

            if (!RequestRules.CanCancel(r.Status, true))
                return "Only pending or returned requests can be cancelled.";

            r.SetStatus(LeaveStatus.Cancelled);
            Log($"{r.Kind} Request Cancelled", $"{r.OwnerName} cancelled their {r.Title.ToLowerInvariant()} request ({r.When})", r.OwnerName, r);
            await _db.SaveChangesAsync();

            return $"{r.Title} request #{r.Id} was cancelled.";
        }
    }
}
