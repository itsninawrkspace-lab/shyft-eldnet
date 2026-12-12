using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Services;
using Employee_Leave_and_Overtime_Management_System.Services.Rules;
using Employee_Leave_and_Overtime_Management_System.ViewModel;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Controllers
{
    // Department Head pages (new dark design, real database):
    //   /DepartmentHead/Index     dashboard           (Views/Dashboards/DepartmentHead.cshtml)
    //   /DepartmentHead/Reviews   Review Requests     (Views/Pages/Reviews.cshtml)
    //   /DepartmentHead/Team      My Team             (Views/Pages/Team.cshtml)
    //   /DepartmentHead/Decide/5  Recommend / Reject (recommend rejection) / Return
    // The head only sees their own department, never decides their own request,
    // and only recommends: HR makes the final decision.
    // Log in sends Department Heads to /DepartmentHead/Index.
    [Authorize(Roles = "DepartmentHead")]
    public class DepartmentHeadController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly EmploymentLeaveAndOvertimeManagementDbContext _db;

        public DepartmentHeadController(
            UserManager<ApplicationUser> userManager,
            EmploymentLeaveAndOvertimeManagementDbContext db)
        {
            _userManager = userManager;
            _db = db;
        }

        private RequestCenter Center => new(_db, _userManager);

        // =====================================================
        // DASHBOARD
        // =====================================================

        public async Task<IActionResult> Index()
        {
            var (user, me, team) = await Context_();
            if (user == null) return Challenge();
            if (me == null) return NoDepartment();

            var center = Center;
            await center.SendWaitingForAwayHeadsToHrAsync();
            await SetAwayNotice(center, me);
            var today = DateTime.Today;
            var requests = await center.LoadAsync(team.Select(e => e.Id).ToList());
            var recs = await center.RecommendationsAsync();
            var reviewed = await ReviewedByMe(user, requests);

            var model = new DeptHeadDashModel
            {
                DeptName = me.Department?.DepartmentName ?? "My Department",
                Employees = team.Count,
                OnLeaveToday = requests.Count(r => r.Kind == RequestRules.Leave &&
                                                   r.Status == LeaveStatus.Approved &&
                                                   r.From <= today && r.To >= today),
                Queue = Waiting(requests, me).Select(r => center.Row(r, me.Id, recs)).ToList(),
                ReviewedCount = reviewed.Count,
                RecentReviewed = reviewed.Take(4).Select(r => center.Row(r, me.Id, recs)).ToList(),
                Week = HRController.WeekFrom(requests.Where(r => r.Employee.Id != me.Id), "Team on leave this week")
            };

            ViewData["Shell"] = await Shell(user, "dashboard", model.Queue.Count);
            ViewData["DecideUrl"] = "/DepartmentHead/Decide";
            return View("~/Views/Dashboards/DepartmentHead.cshtml", model);
        }

        // =====================================================
        // REVIEW REQUESTS (tabs: Waiting, Reviewed)
        // =====================================================

        public async Task<IActionResult> Reviews(string? tab)
        {
            var (user, me, team) = await Context_();
            if (user == null) return Challenge();
            if (me == null) return NoDepartment();

            var center = Center;
            await center.SendWaitingForAwayHeadsToHrAsync();
            await SetAwayNotice(center, me);
            var requests = await center.LoadAsync(team.Select(e => e.Id).ToList());
            var recs = await center.RecommendationsAsync();
            var waiting = Waiting(requests, me);
            var reviewed = await ReviewedByMe(user, requests);

            tab = tab == "Reviewed" ? "Reviewed" : "Waiting";

            var model = new ReviewsPageModel
            {
                Tab = tab,
                Tabs = new List<TabModel>
                {
                    new() { Label = "Waiting", Count = waiting.Count, Selected = tab == "Waiting", Url = "/DepartmentHead/Reviews?tab=Waiting" },
                    new() { Label = "Reviewed", Selected = tab == "Reviewed", Url = "/DepartmentHead/Reviews?tab=Reviewed" }
                },
                Waiting = waiting.Select(r => center.Row(r, me.Id, recs)).ToList(),
                Reviewed = reviewed.Select(r => center.Row(r, me.Id, recs)).ToList()
            };

            ViewData["Shell"] = await Shell(user, "reviews", waiting.Count);
            ViewData["DecideUrl"] = "/DepartmentHead/Decide";
            return View("~/Views/Pages/Reviews.cshtml", model);
        }

        // POST /DepartmentHead/Decide/{id}?kind=...&mode=head-approve|head-reject|head-return  (form field "why")
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Decide(int id, string? kind, string mode, string? why, string? back)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            TempData["Toast"] = mode.StartsWith("head-")
                ? await Center.DecideAsync(user, kind ?? RequestRules.Leave, id, mode, why)
                : "Department Heads recommend; HR makes the final decision.";

            return !string.IsNullOrEmpty(back) && Url.IsLocalUrl(back)
                ? LocalRedirect(back)
                : RedirectToAction(nameof(Reviews));
        }

        // =====================================================
        // MY TEAM
        // =====================================================

        public async Task<IActionResult> Team()
        {
            var (user, me, team) = await Context_();
            if (user == null) return Challenge();
            if (me == null) return NoDepartment();

            var today = DateTime.Today;
            var types = await _db.LeaveTypes.OrderBy(t => t.LeaveName).ToListAsync();
            var ids = team.Select(e => e.Id).ToList();
            var balances = await _db.LeaveBalances.Where(b => ids.Contains(b.EmployeeId)).ToListAsync();
            var onLeave = await _db.LeaveRequests
                .Where(r => ids.Contains(r.EmployeeId) && r.Status == LeaveStatus.Approved &&
                            r.StartDate.Date <= today && r.EndDate.Date >= today)
                .Select(r => r.EmployeeId)
                .ToListAsync();

            var model = new TeamPageModel
            {
                DeptName = me.Department?.DepartmentName ?? "My Department",
                LeaveTypes = types.Select(t => t.LeaveName).ToList(),
                Members = team.Select(e => new TeamMemberModel
                {
                    Name = $"{e.FirstName} {e.LastName}".Trim(),
                    EmployeeId = e.ApplicationUser?.EmployeeNumber ?? "—",
                    Position = e.Position ?? "",
                    IsYou = e.Id == me.Id,
                    OnLeaveToday = onLeave.Contains(e.Id),
                    DaysLeft = types.Select(t =>
                    {
                        var b = balances.FirstOrDefault(x => x.EmployeeId == e.Id && x.LeaveTypeId == t.Id);
                        return (b?.TotalDays ?? t.DefaultDays) - (b?.UsedDays ?? 0);
                    }).ToList()
                }).ToList()
            };

            ViewData["Shell"] = await Shell(user, "team", null);
            return View("~/Views/Pages/Team.cshtml", model);
        }

        // =====================================================
        // HELPERS
        // =====================================================

        // The head, their employee record, and the active people in their department.
        private async Task<(ApplicationUser? User, Employee? Me, List<Employee> Team)> Context_()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return (null, null, new());

            var me = await Center.EmployeeOfAsync(user);
            if (me == null) return (user, null, new());

            var team = await _db.Employees
                .Include(e => e.ApplicationUser)
                .Include(e => e.Department)
                .Where(e => e.DepartmentId == me.DepartmentId &&
                            e.ApplicationUser != null && e.ApplicationUser.IsActive)
                .OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
                .ToListAsync();

            return (user, me, team);
        }

        // Waiting for this head: Pending (Dept Head step), not their own. Oldest first.
        private static List<RequestCenter.Req> Waiting(List<RequestCenter.Req> requests, Employee me) =>
            requests.Where(r => r.Status == LeaveStatus.PendingHead && r.Employee.Id != me.Id)
                    .OrderBy(r => r.Filed)
                    .ToList();

        // Requests this head recommended, recommended rejecting, or returned (newest first).
        private async Task<List<RequestCenter.Req>> ReviewedByMe(ApplicationUser user, List<RequestCenter.Req> requests)
        {
            var name = $"{user.FirstName} {user.LastName}".Trim();

            var logs = await _db.ActivityLogs
                .Where(l => l.PerformedBy == name &&
                            (l.Action.EndsWith(" Recommended") || l.Action.EndsWith(" Not Recommended") || l.Action.EndsWith(" Returned")))
                .OrderByDescending(l => l.CreatedAt)
                .Select(l => l.Description)
                .ToListAsync();

            return requests
                .Where(r => logs.Any(d => d.Contains(r.Tag)))
                .OrderByDescending(r => r.Filed)
                .ToList();
        }

        private async Task<ShellModel> Shell(ApplicationUser user, string page, int? waiting)
        {
            var shell = await new NotificationCenter(_db, _userManager).ShellFor(user, page);

            if (waiting is int count)
                shell.MenuCounts["reviews"] = count;

            return shell;
        }

        // While the head is on leave, new requests skip them and go to HR.
        private async Task SetAwayNotice(RequestCenter center, Employee me)
        {
            if (await center.OnLeaveUntilAsync(me.Id) is DateTime until)
                ViewData["AwayNotice"] =
                    $"You’re on leave until {until:MMM d}. Requests from {me.Department?.DepartmentName ?? "your department"} go straight to HR, and you can review again when you’re back.";
        }

        private IActionResult NoDepartment()
        {
            TempData["Toast"] = "Your account isn’t linked to a department yet. Ask the System Administrator.";
            return Redirect("/Me/Profile");
        }
    }
}
