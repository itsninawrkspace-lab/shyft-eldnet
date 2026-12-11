using Employee_Leave_and_Overtime_Management_System.Helpers;
using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Models.Request;
using Employee_Leave_and_Overtime_Management_System.Services;
using Employee_Leave_and_Overtime_Management_System.ViewModel;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Controllers
{
    // HR Personnel pages (new dark design, real database):
    //   /HR/Index      HR dashboard   (Views/Dashboards/HR.cshtml)
    //   /HR/Requests   Requests list  (Views/Pages/HrRequests.cshtml)
    //   /HR/Decide/5   Approve / Return / Reject a leave request (final decision)
    // Log in sends HR users to /HR/Index.
    [Authorize(Roles = "HR")]
    public class HRController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly EmploymentLeaveAndOvertimeManagementDbContext _db;

        public HRController(
            UserManager<ApplicationUser> userManager,
            EmploymentLeaveAndOvertimeManagementDbContext db)
        {
            _userManager = userManager;
            _db = db;
        }

        // =====================================================
        // DASHBOARD
        // =====================================================

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var me = await MyEmployeeId(user);
            var today = DateTime.Today;
            var monthStart = new DateTime(today.Year, today.Month, 1);

            // Staff = employee records whose account is active (Admins have none).
            var staffCount = await _db.Employees
                .CountAsync(e => e.ApplicationUser != null && e.ApplicationUser.IsActive);

            var queue = await _db.LeaveRequests
                .Include(r => r.Employee).ThenInclude(e => e!.Department)
                .Include(r => r.LeaveType)
                .Where(r => r.Status == LeaveStatus.PendingHR)
                .OrderBy(r => r.DateFiled)
                .ToListAsync();

            var model = new HrDashModel
            {
                TotalEmployees = staffCount,

                OnLeaveToday = await _db.LeaveRequests.CountAsync(r =>
                    r.Status == LeaveStatus.Approved &&
                    r.StartDate.Date <= today && r.EndDate.Date >= today),

                PendingHr = queue.Count,

                // Each HR approval is written to the Activity Log.
                ApprovedThisMonth = await _db.ActivityLogs.CountAsync(l =>
                    l.Action == "Leave Approved" && l.CreatedAt >= monthStart),

                Queue = queue.Take(4).Select(r => Row(r, me)).ToList(),

                Activity = (await _db.ActivityLogs
                        .Where(l => l.Action.StartsWith("Leave") ||
                                    l.Action.StartsWith("Overtime") ||
                                    l.Action.StartsWith("Undertime"))
                        .OrderByDescending(l => l.CreatedAt)
                        .Take(6)
                        .ToListAsync())
                    .Select(l => new ActivityModel
                    {
                        Actor = l.PerformedBy,
                        Text = l.Description,
                        Ago = ShyftUi.Ago(l.CreatedAt),
                        Status = StatusOf(l.Action)
                    })
                    .ToList(),

                Week = await WeekAsync()
            };

            ViewData["Shell"] = await Shell(user, "dashboard");
            ViewData["DecideUrl"] = "/HR/Decide";
            return View("~/Views/Dashboards/HR.cshtml", model);
        }

        // =====================================================
        // REQUESTS (tabs: Pending HR Review, With Dept Heads, Approved,
        // Rejected, Returned, All)
        // =====================================================

        public async Task<IActionResult> Requests(string? tab)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var me = await MyEmployeeId(user);

            var all = await _db.LeaveRequests
                .Include(r => r.Employee).ThenInclude(e => e!.Department)
                .Include(r => r.LeaveType)
                .OrderByDescending(r => r.DateFiled)
                .ToListAsync();

            var groups = new List<(string Label, List<LeaveRequest> Rows)>
            {
                ("Pending HR Review", all.Where(r => r.Status == LeaveStatus.PendingHR).Reverse().ToList()),
                ("With Dept Heads", all.Where(r => r.Status == LeaveStatus.PendingHead).ToList()),
                ("Approved", all.Where(r => r.Status == LeaveStatus.Approved).ToList()),
                ("Rejected", all.Where(r => r.Status == LeaveStatus.Rejected).ToList()),
                ("Returned", all.Where(r => r.Status == LeaveStatus.Returned).ToList()),
                ("All", all)
            };

            var chosen = groups.Any(g => g.Label == tab) ? tab! : groups[0].Label;

            var model = new HrRequestsPageModel
            {
                Tab = chosen,
                Tabs = groups.Select(g => new TabModel
                {
                    Label = g.Label,
                    Count = g.Label == "Pending HR Review" ? g.Rows.Count : 0,
                    Selected = g.Label == chosen,
                    Url = "/HR/Requests?tab=" + Uri.EscapeDataString(g.Label)
                }).ToList(),
                Rows = groups.First(g => g.Label == chosen).Rows.Select(r => Row(r, me)).ToList()
            };

            ViewData["Shell"] = await Shell(user, "hr-requests");
            ViewData["DecideUrl"] = "/HR/Decide";
            return View("~/Views/Pages/HrRequests.cshtml", model);
        }

        // =====================================================
        // FINAL DECISION on a leave request
        // POST /HR/Decide/{id}?mode=hr-approve|hr-return|hr-reject   (form field "why")
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Decide(int id, string mode, string? why, string? back)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            TempData["Toast"] = await DecideLeave(user, id, mode, (why ?? "").Trim());

            return !string.IsNullOrEmpty(back) && Url.IsLocalUrl(back)
                ? LocalRedirect(back)
                : RedirectToAction(nameof(Index));
        }

        private async Task<string> DecideLeave(ApplicationUser hr, int id, string mode, string why)
        {
            var request = await _db.LeaveRequests
                .Include(r => r.Employee)
                .Include(r => r.LeaveType)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (request == null)
                return "That request no longer exists.";

            if (request.Status != LeaveStatus.PendingHR)
                return "That request isn’t waiting for HR anymore.";

            if (request.Employee?.ApplicationUserId == hr.Id)
                return "You can’t decide your own request. Another HR user has to.";

            if (mode != "hr-approve" && why.Length == 0)
                return "Add a short reason.";

            var owner = $"{request.Employee?.FirstName} {request.Employee?.LastName}".Trim();
            var type = request.LeaveType?.LeaveName ?? "Leave";
            var days = LeaveDays(request.StartDate, request.EndDate);
            var hrName = $"{hr.FirstName} {hr.LastName}".Trim();
            string action, message;

            switch (mode)
            {
                case "hr-approve":
                    // Credits are deducted only now, on approval.
                    var balance = await _db.LeaveBalances.FirstOrDefaultAsync(b =>
                        b.EmployeeId == request.EmployeeId && b.LeaveTypeId == request.LeaveTypeId);

                    if (balance == null)
                    {
                        balance = new LeaveBalance
                        {
                            EmployeeId = request.EmployeeId,
                            LeaveTypeId = request.LeaveTypeId,
                            TotalDays = request.LeaveType?.DefaultDays ?? 0,
                            UsedDays = 0
                        };
                        _db.LeaveBalances.Add(balance);
                    }

                    if (balance.TotalDays - balance.UsedDays < days)
                        return $"{owner} has only {balance.TotalDays - balance.UsedDays:0.#} {type} day(s) left, but this request needs {days}. Return or reject it instead.";

                    balance.UsedDays += days;
                    request.Status = LeaveStatus.Approved;
                    action = "Leave Approved";
                    message = $"Approved. {days} {type} day(s) deducted from {owner}.";
                    break;

                case "hr-return":
                    request.Status = LeaveStatus.Returned;
                    action = "Leave Returned";
                    message = $"Returned to {owner} for revision.";
                    break;

                case "hr-reject":
                    request.Status = LeaveStatus.Rejected;
                    action = "Leave Rejected";
                    message = $"{owner}'s request was rejected. No credits were deducted.";
                    break;

                default:
                    return "Unknown action.";
            }

            var text = $"{action.Replace("Leave ", "")} {owner}'s {type} request #{request.Id} " +
                       $"({request.StartDate:MMM d} – {request.EndDate:MMM d})" +
                       (why.Length > 0 ? $". Remarks: {why}" : "");

            _db.ActivityLogs.Add(new ActivityLog
            {
                Action = action,
                Description = text.Length > 500 ? text[..497] + "..." : text,
                PerformedBy = hrName,
                CreatedAt = DateTime.Now
            });

            await _db.SaveChangesAsync();
            return message;
        }

        // =====================================================
        // HELPERS
        // =====================================================

        private async Task<ShellModel> Shell(ApplicationUser user, string page)
        {
            var shell = await new NotificationCenter(_db, _userManager).ShellFor(user, page);
            shell.MenuCounts["hr-requests"] = await _db.LeaveRequests
                .CountAsync(r => r.Status == LeaveStatus.PendingHR);
            return shell;
        }

        private async Task<int?> MyEmployeeId(ApplicationUser user) =>
            await _db.Employees
                .Where(e => e.ApplicationUserId == user.Id)
                .Select(e => (int?)e.Id)
                .FirstOrDefaultAsync();

        private static int LeaveDays(DateTime start, DateTime end) =>
            Math.Max(1, (end.Date - start.Date).Days + 1);

        private static RequestRowModel Row(LeaveRequest r, int? me)
        {
            var type = r.LeaveType?.LeaveName ?? "Leave";
            var owner = $"{r.Employee?.FirstName} {r.Employee?.LastName}".Trim();
            var days = LeaveDays(r.StartDate, r.EndDate);

            return new RequestRowModel
            {
                Id = r.Id,
                OwnerName = owner,
                OwnerDept = r.Employee?.Department?.DepartmentName ?? "—",
                Title = type,
                When = r.StartDate.Date == r.EndDate.Date
                    ? r.StartDate.ToString("MMM d, yyyy")
                    : $"{r.StartDate:MMM d} – {r.EndDate:MMM d, yyyy}",
                Length = ShyftUi.Plural(days, "day"),
                Icon = type.Contains("Sick") ? "umbrella" : "calendar",
                Status = r.Status,
                Reason = r.Reason,
                Recommendation = "None",
                IsMine = me != null && r.EmployeeId == me,
                DeductNote = $"{days} {type} day(s) will be deducted from {owner}."
            };
        }

        private static string? StatusOf(string action) => action switch
        {
            "Leave Approved" => "Approved",
            "Leave Rejected" => "Rejected",
            "Leave Returned" => "Returned",
            "Leave Request Submitted" => "Pending",
            _ => null
        };

        // Everyone on approved leave this week (all departments).
        private async Task<WeekLeaveModel> WeekAsync()
        {
            var today = DateTime.Today;
            var sunday = today.AddDays(-(int)today.DayOfWeek);
            var saturday = sunday.AddDays(6);

            var leave = await _db.LeaveRequests
                .Include(r => r.Employee)
                .Include(r => r.LeaveType)
                .Where(r => r.Status == LeaveStatus.Approved &&
                            r.StartDate <= saturday && r.EndDate >= sunday)
                .ToListAsync();

            var week = new WeekLeaveModel { Label = "On leave this week" };

            for (var i = 0; i < 7; i++)
            {
                var day = sunday.AddDays(i);
                week.Days.Add(new WeekDayModel
                {
                    Date = day,
                    IsToday = day == today,
                    Out = leave.Count(r => r.StartDate.Date <= day && r.EndDate.Date >= day)
                });
            }

            foreach (var r in leave)
            {
                var when = today >= r.StartDate.Date && today <= r.EndDate.Date
                    ? $"Day {(today - r.StartDate.Date).Days + 1} of {LeaveDays(r.StartDate, r.EndDate)}"
                    : r.StartDate.Date > today ? $"From {r.StartDate:MMM d}" : $"Until {r.EndDate:MMM d}";

                week.People.Add(new PersonOnLeaveModel
                {
                    Name = $"{r.Employee?.FirstName} {r.Employee?.LastName}".Trim(),
                    Position = r.Employee?.Position ?? "",
                    Title = r.LeaveType?.LeaveName ?? "Leave",
                    When = when
                });
            }

            return week;
        }
    }
}
