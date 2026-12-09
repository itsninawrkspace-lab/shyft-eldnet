using Employee_Leave_and_Overtime_Management_System.Models;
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

            if (string.IsNullOrWhiteSpace(user.Email))
            {
                return Forbid();
            }

            var employeeMatches = await _dbContext.Employees
                .Where(employee => employee.Email == user.Email)
                .Select(employee => new
                {
                    employee.Id,
                    employee.FirstName,
                    employee.LastName
                })
                .Take(2)
                .ToListAsync();

            // Fail closed if the existing email-based link is missing or ambiguous.
            if (employeeMatches.Count != 1)
            {
                return Forbid();
            }

            var employee = employeeMatches[0];
            var employeeId = employee.Id;
            var today = DateTime.Today;
            var monthStart = new DateTime(today.Year, today.Month, 1);
            var nextMonth = monthStart.AddMonths(1);

            var pendingCount =
                await _dbContext.LeaveRequests.CountAsync(request =>
                    request.EmployeeId == employeeId && request.Status.StartsWith("Pending"))
                + await _dbContext.OvertimeRequests.CountAsync(request =>
                    request.EmployeeId == employeeId && request.Status.StartsWith("Pending"))
                + await _dbContext.UnderTimeRequest.CountAsync(request =>
                    request.EmployeeId == employeeId && request.Status.StartsWith("Pending"));

            var approvedCount =
                await _dbContext.LeaveRequests.CountAsync(request =>
                    request.EmployeeId == employeeId && request.Status == "Approved")
                + await _dbContext.OvertimeRequests.CountAsync(request =>
                    request.EmployeeId == employeeId && request.Status == "Approved")
                + await _dbContext.UnderTimeRequest.CountAsync(request =>
                    request.EmployeeId == employeeId && request.Status == "Approved");

            var overtimeCount = await _dbContext.OvertimeRequests
                .CountAsync(request => request.EmployeeId == employeeId);
            var underTimeCount = await _dbContext.UnderTimeRequest
                .CountAsync(request => request.EmployeeId == employeeId);

            var balances = await _dbContext.LeaveBalances
                .Where(balance => balance.EmployeeId == employeeId)
                .Select(balance => new LeaveBalanceItemViewModel
                {
                    LeaveType = balance.LeaveType == null
                        ? "Leave"
                        : balance.LeaveType.LeaveName,
                    TotalDays = balance.TotalDays,
                    UsedDays = balance.UsedDays,
                    AvailableDays = balance.TotalDays - balance.UsedDays
                })
                .ToListAsync();

            var approvedLeaveRows = await _dbContext.LeaveRequests
                .Where(request =>
                    request.EmployeeId == employeeId
                    && request.Status == "Approved"
                    && request.EndDate >= monthStart
                    && request.StartDate < nextMonth)
                .Select(request => new { request.StartDate, request.EndDate })
                .ToListAsync();

            var approvedLeaveDates = new List<DateTime>();
            foreach (var leave in approvedLeaveRows)
            {
                var firstDate = leave.StartDate.Date < monthStart
                    ? monthStart
                    : leave.StartDate.Date;
                var lastDate = leave.EndDate.Date >= nextMonth
                    ? nextMonth.AddDays(-1)
                    : leave.EndDate.Date;

                for (var date = firstDate; date <= lastDate; date = date.AddDays(1))
                {
                    approvedLeaveDates.Add(date);
                }
            }

            var leaveRows = await _dbContext.LeaveRequests
                .Where(request => request.EmployeeId == employeeId)
                .OrderByDescending(request => request.DateFiled)
                .Take(10)
                .Select(request => new
                {
                    request.DateFiled,
                    request.StartDate,
                    request.EndDate,
                    request.Status
                })
                .ToListAsync();

            var overtimeRows = await _dbContext.OvertimeRequests
                .Where(request => request.EmployeeId == employeeId)
                .OrderByDescending(request => request.DateFiled)
                .Take(10)
                .Select(request => new
                {
                    request.DateFiled,
                    request.OvertimeDate,
                    request.StartTime,
                    request.EndTime,
                    request.Status
                })
                .ToListAsync();

            var underTimeRows = await _dbContext.UnderTimeRequest
                .Where(request => request.EmployeeId == employeeId)
                .OrderByDescending(request => request.DateFiled)
                .Take(10)
                .Select(request => new
                {
                    request.DateFiled,
                    request.RequestDate,
                    request.RequestedStartTime,
                    request.RequestedEndTime,
                    request.Status
                })
                .ToListAsync();

            var recentRequests = new List<RequestHistoryViewModel>();
            recentRequests.AddRange(leaveRows.Select(request => new RequestHistoryViewModel
            {
                RequestType = "Leave",
                DateFiled = request.DateFiled,
                RequestedSchedule = $"{request.StartDate:MMM dd, yyyy} - {request.EndDate:MMM dd, yyyy}",
                Status = request.Status
            }));
            recentRequests.AddRange(overtimeRows.Select(request => new RequestHistoryViewModel
            {
                RequestType = "Overtime",
                DateFiled = request.DateFiled,
                RequestedSchedule = $"{request.OvertimeDate:MMM dd, yyyy}, {request.StartTime} - {request.EndTime}",
                Status = request.Status
            }));
            recentRequests.AddRange(underTimeRows.Select(request => new RequestHistoryViewModel
            {
                RequestType = "Undertime",
                DateFiled = request.DateFiled,
                RequestedSchedule = $"{request.RequestDate:MMM dd, yyyy}, {request.RequestedStartTime} - {request.RequestedEndTime}",
                Status = request.Status
            }));

            var model = new EmployeeDashboardViewModel
            {
                EmployeeName = $"{employee.FirstName} {employee.LastName}",
                EmployeeNumber = user.EmployeeNumber ?? string.Empty,
                PendingRequestsCount = pendingCount,
                ApprovedRequestsCount = approvedCount,
                OvertimeRequestsCount = overtimeCount,
                UnderTimeRequestsCount = underTimeCount,
                LeaveBalances = balances,
                ApprovedLeaveDates = approvedLeaveDates,
                RecentRequests = recentRequests
                    .OrderByDescending(request => request.DateFiled)
                    .Take(10)
                    .ToList()
            };

            return View("EmployeeDashboard", model);
        }
    }
}
