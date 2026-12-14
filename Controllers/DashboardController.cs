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
    [Authorize(Roles = "Employee")]
    public class DashboardController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly EmploymentLeaveAndOvertimeManagementDbContext _dbContext;

        public DashboardController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            EmploymentLeaveAndOvertimeManagementDbContext dbContext)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _dbContext = dbContext;
        }

        // =====================================================
        // EMPLOYEE DASHBOARD (new dark design, real database)
        // URL: /Dashboard/Index
        // Uses the same page as the preview: Views/Dashboards/Employee.cshtml
        // =====================================================

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
            {
                return Challenge();
            }

            if (!user.IsActive)
            {
                await _signInManager.SignOutAsync();
                return RedirectToAction("Login", "Account");
            }

            // The employee record: linked by account id (older records by email).
            var employee = await _dbContext.Employees
                .FirstOrDefaultAsync(e => e.ApplicationUserId == user.Id)
                ?? await _dbContext.Employees
                    .FirstOrDefaultAsync(e => e.Email == user.Email);

            var model = new EmployeeDashModel();

            if (employee != null)
            {
                var employeeId = employee.Id;

                // ---------- My requests (leave, overtime, undertime) ----------
                var leave = await _dbContext.LeaveRequests
                    .Include(r => r.LeaveType)
                    .Where(r => r.EmployeeId == employeeId)
                    .ToListAsync();

                var overtime = await _dbContext.OvertimeRequests
                    .Where(r => r.EmployeeId == employeeId)
                    .ToListAsync();

                var undertime = await _dbContext.UnderTimeRequest
                    .Where(r => r.EmployeeId == employeeId)
                    .ToListAsync();

                var mine = new List<(DateTime Filed, RequestRowModel Row)>();

                mine.AddRange(leave.Select(r => (r.DateFiled, new RequestRowModel
                {
                    Id = r.Id,
                    OwnerName = employee.FirstName + " " + employee.LastName,
                    Title = (r.LeaveType?.LeaveName ?? "Leave").Contains("Leave")
                        ? r.LeaveType?.LeaveName ?? "Leave"
                        : (r.LeaveType?.LeaveName ?? "") + " Leave",
                    When = r.StartDate.Date == r.EndDate.Date
                        ? r.StartDate.ToString("MMM d, yyyy")
                        : $"{r.StartDate:MMM d} – {r.EndDate:MMM d, yyyy}",
                    Length = ShyftUi.Plural(LeaveDays(r.StartDate, r.EndDate), "day"),
                    Icon = (r.LeaveType?.LeaveName ?? "").Contains("Sick") ? "umbrella" : "calendar",
                    Status = r.Status,
                    Reason = r.Reason,
                    IsMine = true
                })));

                mine.AddRange(overtime.Select(r => (r.DateFiled, new RequestRowModel
                {
                    Id = r.Id,
                    OwnerName = employee.FirstName + " " + employee.LastName,
                    Title = "Overtime",
                    When = $"{r.OvertimeDate:MMM d, yyyy} · {Time(r.StartTime)} – {Time(r.EndTime)}",
                    Length = ShyftUi.Plural(r.Hours > 0 ? r.Hours : Hours(r.StartTime, r.EndTime), "hr"),
                    Icon = "clock",
                    Status = r.Status,
                    Reason = r.Reason,
                    IsMine = true
                })));

                mine.AddRange(undertime.Select(r => (r.DateFiled, new RequestRowModel
                {
                    Id = r.Id,
                    OwnerName = employee.FirstName + " " + employee.LastName,
                    Title = "Undertime",
                    When = $"{r.RequestDate:MMM d, yyyy} · {Time(r.RequestedStartTime)} – {Time(r.RequestedEndTime)}",
                    Length = ShyftUi.Plural(Hours(r.RequestedStartTime, r.RequestedEndTime), "hr"),
                    Icon = "clock",
                    Status = r.Status,
                    Reason = r.Reason,
                    IsMine = true
                })));

                model.Pending = mine.Count(m => m.Row.Status.StartsWith("Pending"));
                model.Returned = mine.Count(m => m.Row.Status.StartsWith("Returned"));
                model.Recent = mine
                    .OrderByDescending(m => m.Filed)
                    .Take(5)
                    .Select(m => m.Row)
                    .ToList();

                // ---------- Leave balances ----------
                // A leave type without credits yet this year shows its default days.
                // Only the leave types this employee may file (e.g. no Paternity for women).
                var types = (await _dbContext.LeaveTypes
                    .OrderBy(t => t.LeaveName)
                    .ToListAsync())
                    .Where(t => Services.Rules.LeaveRules.IsEligible(t, employee))
                    .ToList();

                var credits = await new LeaveLedger(_dbContext).CreditsAsync(new[] { employeeId });

                foreach (var type in types)
                {
                    var (total, left) = LeaveLedger.Of(credits, employeeId, type);

                    model.Balances.Add(new BalanceLineModel
                    {
                        Name = type.LeaveName,
                        Total = total,
                        Left = Math.Max(0, left)
                    });
                }

                model.DaysTotal = model.Balances.Sum(b => b.Total);
                model.DaysLeft = model.Balances.Sum(b => b.Left);

                // ---------- Teammates on approved leave this week ----------
                var today = DateTime.Today;
                var sunday = today.AddDays(-(int)today.DayOfWeek);
                var saturday = sunday.AddDays(6);

                var teamLeave = await _dbContext.LeaveRequests
                    .Include(r => r.Employee)
                    .Include(r => r.LeaveType)
                    .Where(r => r.StatusId == StatusIds.Approved &&
                                r.Employee != null &&
                                r.Employee.DepartmentId == employee.DepartmentId &&
                                r.EmployeeId != employeeId &&
                                r.StartDate <= saturday &&
                                r.EndDate >= sunday)
                    .ToListAsync();

                model.Week = new WeekLeaveModel { Label = "Teammates on leave this week" };

                for (var i = 0; i < 7; i++)
                {
                    var day = sunday.AddDays(i);

                    model.Week.Days.Add(new WeekDayModel
                    {
                        Date = day,
                        IsToday = day == today,
                        Out = teamLeave.Count(r => r.StartDate.Date <= day && r.EndDate.Date >= day)
                    });
                }

                foreach (var r in teamLeave)
                {
                    var days = LeaveDays(r.StartDate, r.EndDate);
                    var when = today >= r.StartDate.Date && today <= r.EndDate.Date
                        ? $"Day {(today - r.StartDate.Date).Days + 1} of {days}"
                        : r.StartDate.Date > today
                            ? $"From {r.StartDate:MMM d}"
                            : $"Until {r.EndDate:MMM d}";

                    model.Week.People.Add(new PersonOnLeaveModel
                    {
                        Name = $"{r.Employee!.FirstName} {r.Employee.LastName}",
                        Position = r.Employee.Position ?? "",
                        Title = r.LeaveType?.LeaveName ?? "Leave",
                        When = when
                    });
                }
            }
            else
            {
                // No employee record yet (the Admin hasn't put them in a department).
                var today = DateTime.Today;
                var sunday = today.AddDays(-(int)today.DayOfWeek);

                for (var i = 0; i < 7; i++)
                {
                    var day = sunday.AddDays(i);
                    model.Week.Days.Add(new WeekDayModel { Date = day, IsToday = day == today });
                }

                TempData["Toast"] = "Your account isn’t linked to a department yet. Ask the System Administrator.";
            }

            // Is my Department Head on leave? Then my requests go straight to HR.
            if (employee != null && employee.Position != "Department Head")
            {
                var center = new RequestCenter(_dbContext, _userManager);
                var head = await center.HeadOfAsync(employee);

                if (head != null && await center.OnLeaveUntilAsync(head.Id) is DateTime until)
                    ViewData["AwayNotice"] =
                        $"Your Department Head, {head.FirstName} {head.LastName}, is on leave until {until:MMM d}. New requests go straight to HR.";
            }

            ViewData["Shell"] = await new NotificationCenter(_dbContext, _userManager)
                .ShellFor(user, "dashboard");

            return View("~/Views/Dashboards/Employee.cshtml", model);
        }

        // Calendar days from start to end, counting both.
        private static int LeaveDays(DateTime start, DateTime end) =>
            Math.Max(1, (end.Date - start.Date).Days + 1);

        private static decimal Hours(TimeSpan start, TimeSpan end) =>
            Math.Round((decimal)(end - start).TotalHours, 1);

        private static string Time(TimeSpan t) =>
            DateTime.Today.Add(t).ToString("h:mm tt");
    }
}
