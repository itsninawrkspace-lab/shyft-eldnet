using Employee_Leave_and_Overtime_Management_System.Helpers;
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
    // HR Personnel pages (new dark design, real database):
    //   /HR/Index           dashboard                 (Views/Dashboards/HR.cshtml)
    //   /HR/Requests        all requests, by status   (Views/Pages/HrRequests.cshtml)
    //   /HR/Decide/5        final decision: Approve / Return / Reject (leave, overtime, undertime)
    //   /HR/Employees       employees and leave credits, Adjust Credits
    //   /HR/LeaveTypes      add / edit / delete leave types
    //   /HR/Reports         yearly leave report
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

        private RequestCenter Requests_ => new(_db, _userManager);

        // =====================================================
        // DASHBOARD
        // =====================================================

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var center = Requests_;
            await center.SendWaitingForAwayHeadsToHrAsync();
            var me = (await center.EmployeeOfAsync(user))?.Id;
            var today = DateTime.Today;
            var monthStart = new DateTime(today.Year, today.Month, 1);
            await SetAwayNotice(center, me);

            var all = await center.LoadAsync();
            var recs = await center.RecommendationsAsync();
            var queue = all.Where(r => r.Status == LeaveStatus.PendingHR).OrderBy(r => r.Filed).ToList();

            var model = new HrDashModel
            {
                TotalEmployees = await _db.Employees
                    .CountAsync(e => e.ApplicationUser != null && e.ApplicationUser.IsActive),

                OnLeaveToday = all.Count(r => r.Kind == RequestRules.Leave &&
                                              r.Status == LeaveStatus.Approved &&
                                              r.From <= today && r.To >= today),

                PendingHr = queue.Count,

                // Every approval is written to the Activity Log.
                ApprovedThisMonth = await _db.ActivityLogs.CountAsync(l =>
                    (l.Action == "Leave Approved" || l.Action == "Overtime Approved" || l.Action == "Undertime Approved") &&
                    l.CreatedAt >= monthStart),

                Queue = queue.Take(4).Select(r => center.Row(r, me, recs)).ToList(),

                Activity = (await _db.ActivityLogs
                        .Where(l => l.Action.StartsWith("Leave") ||
                                    l.Action.StartsWith("Overtime") ||
                                    l.Action.StartsWith("Undertime"))
                        .OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
                        .Take(6)
                        .ToListAsync())
                    .Select(l => new ActivityModel
                    {
                        Actor = l.PerformedBy,
                        Text = RequestCenter.Untag(l.Description),
                        Ago = ShyftUi.Ago(l.CreatedAt),
                        Status = StatusOf(l.Action)
                    })
                    .ToList(),

                Week = WeekFrom(all, "On leave this week")
            };

            ViewData["Shell"] = await Shell(user, "dashboard");
            ViewData["DecideUrl"] = "/HR/Decide";
            return View("~/Views/Dashboards/HR.cshtml", model);
        }

        // =====================================================
        // REQUESTS
        // =====================================================

        public async Task<IActionResult> Requests(string? tab)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var center = Requests_;
            await center.SendWaitingForAwayHeadsToHrAsync();
            var me = (await center.EmployeeOfAsync(user))?.Id;
            var all = await center.LoadAsync();
            var recs = await center.RecommendationsAsync();
            await SetAwayNotice(center, me);

            var groups = new List<(string Label, List<RequestCenter.Req> Rows)>
            {
                ("Pending HR Review", all.Where(r => r.Status == LeaveStatus.PendingHR).OrderBy(r => r.Filed).ToList()),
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
                Rows = groups.First(g => g.Label == chosen).Rows.Select(r => center.Row(r, me, recs)).ToList()
            };

            ViewData["Shell"] = await Shell(user, "hr-requests");
            ViewData["DecideUrl"] = "/HR/Decide";
            return View("~/Views/Pages/HrRequests.cshtml", model);
        }

        // POST /HR/Decide/{id}?kind=Leave|Overtime|Undertime&mode=hr-approve|hr-return|hr-reject  (form field "why")
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Decide(int id, string? kind, string mode, string? why, string? reason, string? back)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            TempData["Toast"] = mode.StartsWith("hr-")
                ? await Requests_.DecideAsync(user, kind ?? RequestRules.Leave, id, mode, why, reason)
                : "Only HR can make the final decision.";

            return !string.IsNullOrEmpty(back) && Url.IsLocalUrl(back)
                ? LocalRedirect(back)
                : RedirectToAction(nameof(Index));
        }

        // =====================================================
        // EMPLOYEES & LEAVE CREDITS
        // =====================================================

        public async Task<IActionResult> Employees()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var types = await _db.LeaveTypes.OrderBy(t => t.LeaveName).ToListAsync();
            var employees = await _db.Employees
                .Include(e => e.Department)
                .Include(e => e.ApplicationUser)
                .Where(e => e.ApplicationUser != null)
                .OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
                .ToListAsync();
            var credits = await new LeaveLedger(_db).CreditsAsync();

            var model = new EmployeesPageModel
            {
                LeaveTypes = types.Select(t => t.LeaveName).ToList()
            };

            foreach (var e in employees)
            {
                var roles = await _userManager.GetRolesAsync(e.ApplicationUser!);
                if (roles.Contains("Admin")) continue;

                model.Employees.Add(new EmployeeCreditsModel
                {
                    Id = e.Id.ToString(),
                    Name = $"{e.FirstName} {e.LastName}".Trim(),
                    EmployeeId = e.ApplicationUser!.EmployeeNumber ?? "—",
                    Position = e.Position ?? "",
                    Department = e.Department?.DepartmentName ?? "—",
                    RoleLabel = ShyftUi.RoleLabel(NotificationCenter.ShellRole(roles)),
                    Active = e.ApplicationUser.IsActive,
                    Credits = types.Select(t =>
                    {
                        var (total, left) = LeaveLedger.Of(credits, e.Id, t);
                        return new CreditModel
                        {
                            TypeId = t.Id,
                            TypeName = t.LeaveName,
                            Total = total,
                            Used = total - left
                        };
                    }).ToList()
                });
            }

            ViewData["Shell"] = await Shell(user, "employees");
            return View("~/Views/Pages/Employees.cshtml", model);
        }

        // POST /HR/Credits/{id}   totals[typeId] = new yearly credits
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Credits(int id, Dictionary<int, decimal> totals)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var employee = await _db.Employees.FirstOrDefaultAsync(e => e.Id == id);

            if (employee == null)
            {
                TempData["Error"] = "That employee no longer exists.";
                return RedirectToAction(nameof(Employees));
            }

            var types = await _db.LeaveTypes.ToListAsync();
            var ledger = new LeaveLedger(_db);
            var credits = await ledger.CreditsAsync(new[] { id });
            var changes = new List<string>();

            // Check everything first, so nothing is half saved.
            foreach (var (typeId, total) in totals)
            {
                var type = types.FirstOrDefault(t => t.Id == typeId);
                if (type == null) continue;

                var (credited, left) = LeaveLedger.Of(credits, id, type);
                var used = credited - left;

                if (AdminRules.CheckCredits(type.LeaveName, total, used) is string error)
                {
                    TempData["Error"] = error;
                    return RedirectToAction(nameof(Employees));
                }
            }

            foreach (var (typeId, total) in totals)
            {
                var type = types.FirstOrDefault(t => t.Id == typeId);
                if (type == null) continue;

                var credit = await ledger.GetOrCreateAsync(id, type);
                var days = (int)total;

                if (credit.Days != days)
                {
                    // Days already used stay used; the remaining days follow the new total.
                    var usedDays = credit.Days - credit.Balance!.RemainingDays;
                    changes.Add($"{type.LeaveName} {credit.Days} → {days}");
                    credit.Days = days;
                    credit.Balance.RemainingDays = Math.Max(0, days - usedDays);
                }
            }

            var name = $"{employee.FirstName} {employee.LastName}".Trim();

            if (changes.Count > 0)
            {
                _db.ActivityLogs.Add(new ActivityLog
                {
                    Action = "Leave Credits Adjusted",
                    Description = $"Adjusted {name}'s leave credits: {string.Join(", ", changes)}",
                    PerformedBy = $"{user.FirstName} {user.LastName}".Trim(),
                    CreatedAt = DateTime.Now
                });
            }

            await _db.SaveChangesAsync();

            TempData["Toast"] = changes.Count > 0 ? $"Credits saved for {name}." : "No changes to save.";
            return RedirectToAction(nameof(Employees));
        }

        // =====================================================
        // LEAVE TYPES
        // =====================================================

        public async Task<IActionResult> LeaveTypes()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            ViewData["Shell"] = await Shell(user, "leave-types");
            return View("~/Views/Pages/LeaveTypes.cshtml", await BuildLeaveTypes());
        }

        private async Task<LeaveTypesPageModel> BuildLeaveTypes()
        {
            var types = await _db.LeaveTypes.OrderBy(t => t.LeaveName).ToListAsync();
            var used = (await new LeaveLedger(_db).CreditsAsync())
                .GroupBy(c => c.LeaveTypeId)
                .Select(g => new { g.Key, Used = g.Sum(c => c.Days - (c.Balance?.RemainingDays ?? c.Days)) })
                .ToList();
            var filed = await _db.LeaveRequests
                .GroupBy(r => r.LeaveTypeId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToListAsync();

            return new LeaveTypesPageModel
            {
                Types = types.Select(t => new LeaveTypeRowModel
                {
                    Id = t.Id,
                    Name = t.LeaveName,
                    DefaultDays = t.DefaultDays,
                    UsedByAll = used.FirstOrDefault(u => u.Key == t.Id)?.Used ?? 0,
                    RequestCount = filed.FirstOrDefault(f => f.Key == t.Id)?.Count ?? 0,
                    WhoFor = LeaveRules.WhoFor(t) +
                             (t.DocumentAfterDays is int doc
                                 ? $" · {(t.DocumentName ?? "document").ToLowerInvariant()} " + (doc == 1 ? "always" : $"from {doc} days")
                                 : "")
                }).ToList()
            };
        }

        // =====================================================
        // OVERTIME SUMMARY (per employee per month, for payroll)
        // GET  /HR/Overtime?month=2026-12
        // GET  /HR/OvertimeCsv?month=2026-12   (opens in Excel)
        // POST /HR/OvertimeLimit                (max hours per day)
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Overtime(string? month)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            ViewData["Shell"] = await Shell(user, "overtime");
            return View("~/Views/Pages/OvertimeSummary.cshtml", await BuildOvertime(month));
        }

        [HttpGet]
        public async Task<IActionResult> OvertimeCsv(string? month)
        {
            var model = await BuildOvertime(month);
            var csv = new System.Text.StringBuilder();
            csv.AppendLine("Employee ID,Name,Department,Requests,Approved hours,Pending hours");

            foreach (var r in model.Rows)
                csv.AppendLine(string.Join(",", Csv(r.EmployeeId), Csv(r.Name), Csv(r.Department),
                    r.Requests, r.ApprovedHours.ToString("0.##"), r.PendingHours.ToString("0.##")));

            csv.AppendLine($",Total,,{model.Rows.Sum(r => r.Requests)},{model.TotalApproved:0.##},{model.TotalPending:0.##}");

            // UTF-8 with BOM so Excel shows names correctly.
            var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
            return File(bytes, "text/csv", $"overtime-{model.Month:yyyy-MM}.csv");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OvertimeLimit(int hours, string? month)
        {
            if (hours < 1 || hours > 12)
                TempData["Error"] = "Choose between 1 and 12 hours.";
            else
            {
                await AppSettingsStore.SetAsync(_db, AppSettingsStore.MaxOvertimeHoursPerDay, hours.ToString());
                await _db.SaveChangesAsync();
                TempData["Toast"] = $"Overtime is now limited to {hours} hours a day.";
            }

            return Redirect("/HR/Overtime" + (string.IsNullOrEmpty(month) ? "" : "?month=" + Uri.EscapeDataString(month)));
        }

        private static string Csv(string value) =>
            value.Contains(',') || value.Contains('"') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;

        private async Task<OvertimeSummaryModel> BuildOvertime(string? month)
        {
            var start = DateTime.TryParseExact(month, "yyyy-MM", null, System.Globalization.DateTimeStyles.None, out var m)
                ? m
                : new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            var end = start.AddMonths(1);

            var ot = await _db.OvertimeRequests
                .Include(o => o.Employee).ThenInclude(e => e!.Department)
                .Include(o => o.Employee).ThenInclude(e => e!.ApplicationUser)
                .Where(o => o.OvertimeDate >= start && o.OvertimeDate < end &&
                            o.StatusId != StatusIds.Rejected && o.StatusId != StatusIds.Cancelled)
                .ToListAsync();

            return new OvertimeSummaryModel
            {
                Month = start,
                MaxHoursPerDay = await AppSettingsStore.GetIntAsync(_db, AppSettingsStore.MaxOvertimeHoursPerDay,
                                                                    AppSettingsStore.DefaultMaxOvertimeHours),
                Rows = ot.Where(o => o.Employee != null)
                    .GroupBy(o => o.EmployeeId)
                    .Select(g =>
                    {
                        var e = g.First().Employee!;
                        return new OvertimeSummaryRow
                        {
                            EmployeeId = e.ApplicationUser?.EmployeeNumber ?? "—",
                            Name = $"{e.FirstName} {e.LastName}".Trim(),
                            Department = e.Department?.DepartmentName ?? "—",
                            Requests = g.Count(),
                            ApprovedHours = g.Where(o => o.StatusId == StatusIds.Approved).Sum(o => o.Hours),
                            PendingHours = g.Where(o => o.StatusId != StatusIds.Approved).Sum(o => o.Hours)
                        };
                    })
                    .OrderBy(r => r.Department).ThenBy(r => r.Name)
                    .ToList()
            };
        }

        // =====================================================
        // START A NEW LEAVE YEAR
        // POST /HR/StartYear   year, carryOver (max unused days carried per leave type)
        // Creates next year's LeaveCredits (+ LeaveBalances) for every employee.
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StartYear(int year, int? carryOver)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            if (year < DateTime.Today.Year || year > DateTime.Today.Year + 1)
            {
                TempData["Error"] = "You can only start this year or next year.";
                return Redirect("/HR/LeaveTypes");
            }

            var carry = Math.Clamp(carryOver ?? 0, 0, 30);
            var types = await _db.LeaveTypes.ToListAsync();
            var employees = await _db.Employees.ToListAsync();

            var previous = await new LeaveLedger(_db).CreditsAsync(null, year - 1);
            var existing = (await _db.LeaveCredits
                    .Where(c => c.Year == year)
                    .Select(c => new { c.EmployeeId, c.LeaveTypeId })
                    .ToListAsync())
                .Select(c => (c.EmployeeId, c.LeaveTypeId))
                .ToHashSet();

            var created = 0;

            foreach (var e in employees)
            {
                foreach (var t in types.Where(t => LeaveRules.IsEligible(t, e)))
                {
                    if (existing.Contains((e.Id, t.Id))) continue;

                    // Unused days carried over, only for everyday leave (not Maternity,
                    // Paternity or Solo Parent Leave).
                    var carried = 0;
                    if (carry > 0 && t.EligibleSex == null && !t.MarriedOnly && !t.SoloParentOnly)
                    {
                        var (_, left) = LeaveLedger.Of(previous, e.Id, t);
                        carried = Math.Min(carry, Math.Max(0, left));
                    }

                    var days = Math.Min(365, t.DefaultDays + carried);
                    _db.LeaveCredits.Add(new LeaveCredit
                    {
                        EmployeeId = e.Id,
                        LeaveTypeId = t.Id,
                        Year = year,
                        Days = days,
                        Balance = new LeaveBalance { RemainingDays = days }
                    });
                    created++;
                }
            }

            _db.ActivityLogs.Add(new ActivityLog
            {
                Action = "Leave Year Started",
                Description = $"Started the {year} leave year: {created} leave credit(s) created" +
                              (carry > 0 ? $", up to {carry} unused day(s) carried over per leave type" : ""),
                PerformedBy = $"{user.FirstName} {user.LastName}".Trim(),
                CreatedAt = DateTime.Now
            });
            await _db.SaveChangesAsync();

            TempData["Toast"] = created == 0
                ? $"Everyone already has {year} credits."
                : $"{year} started: {created} leave credit(s) created" + (carry > 0 ? $" with up to {carry} day(s) carried over." : ".");
            return Redirect("/HR/LeaveTypes");
        }

        // =====================================================
        // MEDICAL CERTIFICATE RECEIVED
        // POST /HR/DocumentReceived/{leaveRequestId}
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DocumentReceived(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var doc = await _db.LeaveDocuments
                .Include(d => d.LeaveRequest).ThenInclude(r => r!.Employee)
                .FirstOrDefaultAsync(d => d.LeaveRequestId == id);

            if (doc != null && doc.ReceivedAt == null)
            {
                doc.ReceivedById = user.Id;
                doc.ReceivedAt = DateTime.Now;

                var owner = doc.LeaveRequest?.Employee == null ? "the employee"
                    : $"{doc.LeaveRequest.Employee.FirstName} {doc.LeaveRequest.Employee.LastName}".Trim();

                _db.ActivityLogs.Add(new ActivityLog
                {
                    Action = "Document Received",
                    Description = $"Received {owner}'s {doc.DocumentType.ToLowerInvariant()} for leave request #{id}",
                    PerformedBy = $"{user.FirstName} {user.LastName}".Trim(),
                    CreatedAt = DateTime.Now
                });
                await _db.SaveChangesAsync();

                TempData["Toast"] = $"{doc.DocumentType} marked as received. You can approve the leave now.";
            }

            return Redirect($"/Requests/Details/{id}?kind=Leave");
        }

        // =====================================================
        // HOLIDAYS (the company holiday calendar)
        // GET  /HR/Holidays?year=2026
        // POST /HR/AddHoliday      date, name
        // POST /HR/DeleteHoliday/{id}
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Holidays(int? year)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var y = year ?? DateTime.Today.Year;
            var from = new DateTime(y, 1, 1);
            var to = from.AddYears(1);

            var model = new HolidaysPageModel
            {
                Year = y,
                Holidays = await _db.Holidays
                    .Where(h => h.Date >= from && h.Date < to)
                    .OrderBy(h => h.Date)
                    .Select(h => new HolidayRowModel { Id = h.Id, Date = h.Date, Name = h.Name })
                    .ToListAsync()
            };

            ViewData["Shell"] = await Shell(user, "holidays");
            return View("~/Views/Pages/Holidays.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddHoliday(DateTime? date, string? name)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            name = (name ?? "").Trim();

            if (date == null || name.Length == 0)
                TempData["Error"] = "Enter the date and the holiday's name.";
            else if (name.Length > 100)
                TempData["Error"] = "Keep the name under 100 characters.";
            else if (await _db.Holidays.AnyAsync(h => h.Date == date.Value.Date))
                TempData["Error"] = $"{date.Value:MMMM d, yyyy} is already a holiday.";
            else
            {
                _db.Holidays.Add(new Holiday { Date = date.Value.Date, Name = name });
                _db.ActivityLogs.Add(new ActivityLog
                {
                    Action = "Holiday Added",
                    Description = $"Added {name} ({date.Value:MMMM d, yyyy}) as a holiday",
                    PerformedBy = $"{user.FirstName} {user.LastName}".Trim(),
                    CreatedAt = DateTime.Now
                });
                await _db.SaveChangesAsync();
                TempData["Toast"] = $"{name} added. Leave on {date.Value:MMM d} won’t count it as a leave day.";
            }

            return Redirect($"/HR/Holidays?year={(date ?? DateTime.Today).Year}");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteHoliday(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var holiday = await _db.Holidays.FindAsync(id);
            if (holiday == null) return Redirect("/HR/Holidays");

            _db.Holidays.Remove(holiday);
            _db.ActivityLogs.Add(new ActivityLog
            {
                Action = "Holiday Removed",
                Description = $"Removed {holiday.Name} ({holiday.Date:MMMM d, yyyy}) from the holidays",
                PerformedBy = $"{user.FirstName} {user.LastName}".Trim(),
                CreatedAt = DateTime.Now
            });
            await _db.SaveChangesAsync();

            TempData["Toast"] = $"{holiday.Name} removed.";
            return Redirect($"/HR/Holidays?year={holiday.Date.Year}");
        }

        // POST /HR/LeaveTypes   (add)
        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("LeaveTypes")]
        public async Task<IActionResult> AddLeaveType(string? name, decimal? days)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            name = (name ?? "").Trim();
            var names = await _db.LeaveTypes.Select(t => t.LeaveName).ToListAsync();
            var error = AdminRules.CheckName(name, names, "leave type") ?? AdminRules.CheckDefaultDays(days);

            if (error != null)
            {
                var model = await BuildLeaveTypes();
                model.NewName = name;
                model.NewDays = days;
                model.Error = error;

                ViewData["Shell"] = await Shell(user, "leave-types");
                return View("~/Views/Pages/LeaveTypes.cshtml", model);
            }

            _db.LeaveTypes.Add(new LeaveType { LeaveName = name, DefaultDays = (int)days!.Value });
            Log(user, "Leave Type Added", $"Added leave type {name} ({days:0.#} days)");
            await _db.SaveChangesAsync();

            TempData["Toast"] = $"{name} added. Every employee starts with {days:0.#} day(s).";
            return RedirectToAction(nameof(LeaveTypes));
        }

        // POST /HR/EditLeaveType/{id}
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditLeaveType(int id, string? name, decimal? days)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var type = await _db.LeaveTypes.FirstOrDefaultAsync(t => t.Id == id);

            if (type == null)
            {
                TempData["Error"] = "That leave type no longer exists.";
                return RedirectToAction(nameof(LeaveTypes));
            }

            name = (name ?? "").Trim();
            var others = await _db.LeaveTypes.Where(t => t.Id != id).Select(t => t.LeaveName).ToListAsync();
            var error = AdminRules.CheckName(name, others, "leave type") ?? AdminRules.CheckDefaultDays(days);

            if (error != null)
            {
                TempData["Error"] = error;
                return RedirectToAction(nameof(LeaveTypes));
            }

            // Employees still on the old default move to the new one.
            var moved = 0;

            var year = LeaveLedger.ThisYear;

            foreach (var c in await _db.LeaveCredits.Include(c => c.Balance)
                         .Where(c => c.LeaveTypeId == id && c.Year == year).ToListAsync())
            {
                var usedDays = c.Days - (c.Balance?.RemainingDays ?? c.Days);

                if (AdminRules.NewTotalAfterDefaultChange(type.DefaultDays, days!.Value, c.Days, usedDays) is decimal newTotal)
                {
                    c.Days = (int)newTotal;
                    if (c.Balance != null) c.Balance.RemainingDays = Math.Max(0, c.Days - usedDays);
                    moved++;
                }
            }

            var what = type.LeaveName == name ? name : $"{type.LeaveName} to {name}";
            type.LeaveName = name;
            type.DefaultDays = (int)days!.Value;

            Log(user, "Leave Type Edited", $"Edited leave type {what} ({days:0.#} days)");
            await _db.SaveChangesAsync();

            TempData["Toast"] = $"{name} saved." + (moved > 0 ? $" {moved} employee(s) on the default now have {days:0.#} days." : "");
            return RedirectToAction(nameof(LeaveTypes));
        }

        // POST /HR/DeleteLeaveType/{id}   (only a type nobody has filed or used)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteLeaveType(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var type = await _db.LeaveTypes.FirstOrDefaultAsync(t => t.Id == id);

            if (type == null)
            {
                TempData["Error"] = "That leave type no longer exists.";
                return RedirectToAction(nameof(LeaveTypes));
            }

            var blocked = AdminRules.CheckDeleteLeaveType(type.LeaveName,
                await _db.LeaveRequests.CountAsync(r => r.LeaveTypeId == id),
                await _db.LeaveCredits.AnyAsync(c => c.LeaveTypeId == id && c.Balance != null && c.Balance.RemainingDays < c.Days));

            if (blocked != null)
            {
                TempData["Error"] = blocked;
                return RedirectToAction(nameof(LeaveTypes));
            }

            // Its credits (and their balances, by cascade) go with it.
            _db.LeaveCredits.RemoveRange(await _db.LeaveCredits.Where(c => c.LeaveTypeId == id).ToListAsync());
            _db.LeaveTypes.Remove(type);
            Log(user, "Leave Type Deleted", $"Deleted leave type {type.LeaveName}");
            await _db.SaveChangesAsync();

            TempData["Toast"] = $"{type.LeaveName} deleted.";
            return RedirectToAction(nameof(LeaveTypes));
        }

        // =====================================================
        // REPORTS
        // =====================================================

        public async Task<IActionResult> Reports(DateTime? from, DateTime? to, int? dept, string? kind, string? status)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var today = DateTime.Today;
            var all = await Requests_.LoadAsync();
            var types = await _db.LeaveTypes.OrderBy(t => t.LeaveName).ToListAsync();
            var credits = await new LeaveLedger(_db).CreditsAsync();
            var departments = await _db.Departments.OrderBy(d => d.DepartmentName).ToListAsync();

            // Staff = active accounts with an employee record (not the Admin).
            var staff = new List<Employee>();
            foreach (var e in await _db.Employees.Include(e => e.ApplicationUser)
                         .Where(e => e.ApplicationUser != null && e.ApplicationUser.IsActive).ToListAsync())
            {
                if (!await _userManager.IsInRoleAsync(e.ApplicationUser!, "Admin"))
                    staff.Add(e);
            }

            var staffIds = staff.Select(e => e.Id).ToHashSet();
            var approved = all.Count(r => r.Status == LeaveStatus.Approved);
            var rejected = all.Count(r => r.Status == LeaveStatus.Rejected);

            decimal Total(int employeeId, LeaveType t) => LeaveLedger.Of(credits, employeeId, t).Credited;
            decimal Used(int employeeId, LeaveType t)
            {
                var (credited, left) = LeaveLedger.Of(credits, employeeId, t);
                return credited - left;
            }

            var model = new HrReportsModel
            {
                Year = today.Year,
                GeneratedAt = DateTime.Now,
                Employees = staff.Count,
                TotalRequests = all.Count,
                Approved = approved,
                Rejected = rejected,
                Open = all.Count(r => RequestRules.IsOpen(r.Status)),
                ApprovalRate = approved + rejected == 0 ? 0 : (int)Math.Round(100.0 * approved / (approved + rejected)),
                OvertimeHours = all.Where(r => r.Kind == RequestRules.Overtime && r.Status == LeaveStatus.Approved).Sum(r => r.Hours),
                UndertimeHours = all.Where(r => r.Kind == RequestRules.Undertime && r.Status == LeaveStatus.Approved).Sum(r => r.Hours),

                ByType = types.Select(t => new TypeReportRow
                {
                    Name = t.LeaveName,
                    Credits = staff.Sum(e => Total(e.Id, t)),
                    Used = staff.Sum(e => Used(e.Id, t)),
                    Pending = all.Where(r => r.Kind == RequestRules.Leave && r.LeaveTypeId == t.Id &&
                                             staffIds.Contains(r.Employee.Id) &&
                                             (r.Status == LeaveStatus.PendingHead || r.Status == LeaveStatus.PendingHR))
                                 .Sum(r => r.Days)
                }).ToList(),

                ByDept = departments.Select(d =>
                {
                    var members = staff.Where(e => e.DepartmentId == d.Id).ToList();
                    var ids = members.Select(e => e.Id).ToHashSet();
                    var head = members.FirstOrDefault(e => e.Position == RequestCenter.HeadPosition);

                    return new DeptReportRow
                    {
                        Name = d.DepartmentName,
                        Head = head == null ? "—" : $"{head.FirstName} {head.LastName}".Trim(),
                        Employees = members.Count,
                        DaysUsed = members.Sum(e => types.Sum(t => Used(e.Id, t))),
                        Approved = all.Count(r => ids.Contains(r.Employee.Id) && r.Status == LeaveStatus.Approved),
                        Pending = all.Count(r => ids.Contains(r.Employee.Id) &&
                                                 (r.Status == LeaveStatus.PendingHead || r.Status == LeaveStatus.PendingHR)),
                        OnLeaveToday = all.Count(r => ids.Contains(r.Employee.Id) && r.Kind == RequestRules.Leave &&
                                                      r.Status == LeaveStatus.Approved && r.From <= today && r.To >= today)
                    };
                }).ToList(),

                ByStatus = new[] { LeaveStatus.PendingHead, LeaveStatus.PendingHR, LeaveStatus.Returned, LeaveStatus.Approved, LeaveStatus.Rejected, LeaveStatus.Cancelled }
                    .Select(s => new OptionModel { Text = ShyftUi.FullStatus(s), Value = all.Count(r => r.Status == s).ToString() })
                    .ToList()
            };

            // ---------- Request report with filters (SRS RPT-1, RPT-2) ----------
            // Period: requests whose dates fall in it (default: this year).
            model.From = (from ?? new DateTime(today.Year, 1, 1)).Date;
            model.To = (to ?? new DateTime(today.Year, 12, 31)).Date;
            if (model.To < model.From)
            {
                model.FilterError = "The end of the period must be on or after the start.";
                (model.From, model.To) = (model.To, model.From);
            }

            model.DeptId = departments.Any(d => d.Id == dept) ? dept : null;
            model.Kind = kind is RequestRules.Leave or RequestRules.Overtime or RequestRules.Undertime ? kind : null;
            model.Status = status is "Pending" or LeaveStatus.Approved or LeaveStatus.Rejected
                                  or LeaveStatus.Returned or LeaveStatus.Cancelled ? status : null;
            model.Departments = departments
                .Select(d => new OptionModel { Value = d.Id.ToString(), Text = d.DepartmentName }).ToList();

            bool IsPending(string s) => s == LeaveStatus.PendingHead || s == LeaveStatus.PendingHR;
            var deptNames = departments.ToDictionary(d => d.Id, d => d.DepartmentName);

            var matches = all
                .Where(r => r.From.Date <= model.To && r.To.Date >= model.From)
                .Where(r => model.DeptId == null || r.Employee.DepartmentId == model.DeptId)
                .Where(r => model.Kind == null || r.Kind == model.Kind)
                .Where(r => model.Status == null ||
                            (model.Status == "Pending" ? IsPending(r.Status) : r.Status == model.Status))
                .OrderByDescending(r => r.Filed)
                .ToList();

            model.MatchApproved = matches.Count(r => r.Status == LeaveStatus.Approved);
            model.MatchRejected = matches.Count(r => r.Status == LeaveStatus.Rejected);
            model.MatchPending = matches.Count(r => IsPending(r.Status));
            model.Matches = matches.Select(r => new ReportRequestRow
            {
                Id = r.Id,
                Kind = r.Kind,
                Employee = r.OwnerName,
                Department = deptNames.TryGetValue(r.Employee.DepartmentId, out var dn) ? dn : "—",
                Title = r.Title,
                When = r.When,
                Length = r.Length,
                Status = r.Status,
                Filed = r.Filed
            }).ToList();

            ViewData["Shell"] = await Shell(user, "reports");
            return View("~/Views/Pages/HrReports.cshtml", model);
        }

        // =====================================================
        // HELPERS
        // =====================================================

        private async Task<ShellModel> Shell(ApplicationUser user, string page)
        {
            var shell = await new NotificationCenter(_db, _userManager).ShellFor(user, page);
            shell.MenuCounts["hr-requests"] =
                await _db.LeaveRequests.CountAsync(r => r.StatusId == StatusIds.PendingHR) +
                await _db.OvertimeRequests.CountAsync(r => r.StatusId == StatusIds.PendingHR) +
                await _db.UnderTimeRequest.CountAsync(r => r.StatusId == StatusIds.PendingHR);
            return shell;
        }

        // Who can't review today (HR and Dept Heads on leave), shown at the top.
        private async Task SetAwayNotice(RequestCenter center, int? me)
        {
            var text = RequestCenter.AwayText(await center.ApproversAwayAsync());

            if (me is int id && await center.OnLeaveUntilAsync(id) is DateTime until)
                text = $"You’re on leave until {until:MMM d}: other HR users decide requests while you’re away. " + text;

            if (text != null)
                ViewData["AwayNotice"] = text;
        }

        private void Log(ApplicationUser user, string action, string description)
        {
            _db.ActivityLogs.Add(new ActivityLog
            {
                Action = action,
                Description = description,
                PerformedBy = $"{user.FirstName} {user.LastName}".Trim(),
                CreatedAt = DateTime.Now
            });
        }

        private static string? StatusOf(string action) =>
            action.EndsWith(" Approved") ? "Approved"
            : action.EndsWith(" Rejected") || action.EndsWith(" Not Recommended") ? "Rejected"
            : action.EndsWith(" Returned") ? "Returned"
            : action.EndsWith(" Recommended") ? "Recommended"
            : action.EndsWith(" Submitted") || action.EndsWith(" Resubmitted") ? "Pending"
            : action.EndsWith(" Cancelled") ? "Cancelled"
            : null;

        // Everyone on approved leave this week (from the loaded requests).
        public static WeekLeaveModel WeekFrom(IEnumerable<RequestCenter.Req> all, string label)
        {
            var today = DateTime.Today;
            var sunday = today.AddDays(-(int)today.DayOfWeek);
            var saturday = sunday.AddDays(6);

            var leave = all.Where(r => r.Kind == RequestRules.Leave &&
                                       r.Status == LeaveStatus.Approved &&
                                       r.From <= saturday && r.To >= sunday)
                           .ToList();

            var week = new WeekLeaveModel { Label = label };

            for (var i = 0; i < 7; i++)
            {
                var day = sunday.AddDays(i);
                week.Days.Add(new WeekDayModel
                {
                    Date = day,
                    IsToday = day == today,
                    Out = leave.Count(r => r.From <= day && r.To >= day)
                });
            }

            foreach (var r in leave)
            {
                var days = (r.To - r.From).Days + 1;
                week.People.Add(new PersonOnLeaveModel
                {
                    Name = r.OwnerName,
                    Position = r.Employee.Position ?? "",
                    Title = r.Title,
                    When = today >= r.From && today <= r.To ? $"Day {(today - r.From).Days + 1} of {days}"
                         : r.From > today ? $"From {r.From:MMM d}" : $"Until {r.To:MMM d}"
                });
            }

            return week;
        }
    }
}
