using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Models.Request;
using Employee_Leave_and_Overtime_Management_System.Services.Rules;
using Employee_Leave_and_Overtime_Management_System.ViewModel;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Controllers
{
    // Status names (the RequestStatuses table; requests store only the StatusId).
    // "Pending" means "waiting for the Department Head".
    public static class LeaveStatus
    {
        public const string PendingHead = "Pending";
        public const string PendingHR = "Pending HR Review";
        public const string Returned = "Returned";
        public const string Approved = "Approved";
        public const string Rejected = "Rejected";
        public const string Cancelled = "Cancelled";

        // Requests that still hold the employee's dates and credits.
        public static readonly string[] Open = { PendingHead, PendingHR, Returned };
    }

    [Authorize(Roles = "Employee,DepartmentHead,HR")]
    public class LeaveRequestController : Controller
    {
        private const string DepartmentHeadPosition = "Department Head";

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly EmploymentLeaveAndOvertimeManagementDbContext _db;

        public LeaveRequestController(
            UserManager<ApplicationUser> userManager,
            EmploymentLeaveAndOvertimeManagementDbContext db)
        {
            _userManager = userManager;
            _db = db;
        }

        // GET: /LeaveRequest  (My Leave Requests)
        public async Task<IActionResult> Index()
        {
            var employee = await GetCurrentEmployeeAsync();
            if (employee == null) return Forbid();

            var rows = await _db.LeaveRequests
                .Where(r => r.EmployeeId == employee.Id)
                .OrderByDescending(r => r.DateFiled)
                .Select(r => new
                {
                    r.Id,
                    LeaveType = r.LeaveType == null ? "Leave" : r.LeaveType.LeaveName,
                    r.StartDate,
                    r.EndDate,
                    r.Reason,
                    r.StatusId,
                    r.DateFiled
                })
                .ToListAsync();

            var model = rows.Select(r => new LeaveRequestListItem
            {
                Id = r.Id,
                LeaveType = r.LeaveType,
                StartDate = r.StartDate,
                EndDate = r.EndDate,
                Days = DaysBetween(r.StartDate, r.EndDate),
                Reason = r.Reason,
                Status = StatusIds.NameOf(r.StatusId),
                DateFiled = r.DateFiled
            }).ToList();

            // Overtime and undertime are listed too (one "My Requests" page).
            var center = new Services.RequestCenter(_db, _userManager);
            foreach (var r in (await center.LoadAsync(new[] { employee.Id }))
                         .Where(r => r.Kind != Services.Rules.RequestRules.Leave))
            {
                model.Add(new LeaveRequestListItem
                {
                    Id = r.Id,
                    Kind = r.Kind,
                    LeaveType = r.Title,
                    WhenText = r.When,
                    LengthText = r.Length,
                    StartDate = r.From,
                    EndDate = r.To,
                    Reason = r.Reason,
                    Status = r.Status,
                    DateFiled = r.Filed
                });
            }
            model = model.OrderByDescending(r => r.DateFiled).ToList();

            await SetShellDataAsync(employee);
            return View(model);
        }

        // GET: /LeaveRequest/Edit/5  (only a request a reviewer returned)
        public async Task<IActionResult> Edit(int id)
        {
            var employee = await GetCurrentEmployeeAsync();
            if (employee == null) return Forbid();

            var request = await _db.LeaveRequests
                .FirstOrDefaultAsync(r => r.Id == id && r.EmployeeId == employee.Id);

            if (request == null || request.Status != LeaveStatus.Returned)
            {
                TempData["Error"] = "Only a returned request can be edited.";
                return RedirectToAction(nameof(Index));
            }

            var model = new LeaveRequestFormViewModel
            {
                EditId = request.Id,
                LeaveTypeId = request.LeaveTypeId,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                Reason = request.Reason
            };
            await FillFormDataAsync(model, employee);

            // What the reviewer asked to change (latest "Returned" entry for this request).
            var tag = Services.RequestCenter.Tag("Leave", request.Id);
            var returned = await _db.ActivityLogs
                .Where(l => l.Action == "Leave Returned" && l.Description.Contains(tag))
                .OrderByDescending(l => l.CreatedAt)
                .FirstOrDefaultAsync();
            if (returned != null)
            {
                var text = Services.RequestCenter.Untag(returned.Description);
                var at = text.IndexOf("Remarks: ", StringComparison.Ordinal);
                model.ReturnNote = $"{returned.PerformedBy}: {(at >= 0 ? text[(at + 9)..] : text)}";
            }

            await SetShellDataAsync(employee);
            return View("Create", model);
        }

        // GET: /LeaveRequest/Create
        public async Task<IActionResult> Create()
        {
            var employee = await GetCurrentEmployeeAsync();
            if (employee == null) return Forbid();

            var model = new LeaveRequestFormViewModel
            {
                StartDate = DateTime.Today,
                EndDate = DateTime.Today
            };
            await FillFormDataAsync(model, employee);

            await SetShellDataAsync(employee);
            return View(model);
        }

        // POST: /LeaveRequest/Create  (also saves an edited Returned request: EditId)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(LeaveRequestFormViewModel model)
        {
            var employee = await GetCurrentEmployeeAsync();
            if (employee == null) return Forbid();

            LeaveRequest? editing = null;
            if (model.EditId is int editId)
            {
                editing = await _db.LeaveRequests
                    .FirstOrDefaultAsync(r => r.Id == editId && r.EmployeeId == employee.Id);

                if (editing == null || editing.Status != LeaveStatus.Returned)
                {
                    TempData["Error"] = "This request can no longer be edited.";
                    return RedirectToAction(nameof(Index));
                }
            }
            var editingId = editing?.Id ?? 0;

            model.Reason = (model.Reason ?? string.Empty).Trim();
            if (model.Reason.Length == 0)
                ModelState.AddModelError(nameof(model.Reason), "Add a short reason.");

            LeaveType? leaveType = null;
            if (model.LeaveTypeId.HasValue)
            {
                leaveType = await _db.LeaveTypes.FindAsync(model.LeaveTypeId.Value);
                if (leaveType == null)
                    ModelState.AddModelError(nameof(model.LeaveTypeId), "That leave type no longer exists.");
                else if (LeaveRules.WhyNotEligible(leaveType, employee) is string notEligible)
                {
                    // Maternity: female · Paternity: married male · Solo Parent: solo parents.
                    ModelState.AddModelError(nameof(model.LeaveTypeId), notEligible);
                    leaveType = null;
                }
            }

            var datesOk = model.StartDate.HasValue && model.EndDate.HasValue;
            var start = model.StartDate?.Date ?? DateTime.MinValue;
            var end = model.EndDate?.Date ?? DateTime.MinValue;

            if (datesOk && start < DateTime.Today)
            {
                ModelState.AddModelError(nameof(model.StartDate), "The start date can't be in the past.");
                datesOk = false;
            }
            if (datesOk && end < start)
            {
                ModelState.AddModelError(nameof(model.EndDate), "The end date must be on or after the start date.");
                datesOk = false;
            }

            if (datesOk)
            {
                // No two open or approved leave requests may share a day.
                var clash = await _db.LeaveRequests
                    .Where(r => r.EmployeeId == employee.Id
                        && r.Id != editingId
                        && (r.StatusId == StatusIds.PendingHead
                            || r.StatusId == StatusIds.PendingHR
                            || r.StatusId == StatusIds.Returned
                            || r.StatusId == StatusIds.Approved)
                        && r.StartDate <= end
                        && r.EndDate >= start)
                    .Select(r => new { r.Id, r.StartDate, r.EndDate })
                    .FirstOrDefaultAsync();

                if (clash != null)
                {
                    ModelState.AddModelError(nameof(model.StartDate),
                        $"These dates overlap your request #{clash.Id} ({clash.StartDate:MMM d} – {clash.EndDate:MMM d, yyyy}).");
                    datesOk = false;
                }
            }

            if (datesOk && leaveType != null)
            {
                // Credits are only deducted when HR approves, but pending
                // requests are held so the employee can't over-book.
                var balance = await GetOrCreateBalanceAsync(employee.Id, leaveType);
                var held = await PendingDaysAsync(employee.Id, leaveType.Id);
                if (editing != null && editing.LeaveTypeId == leaveType.Id)
                    held -= DaysBetween(editing.StartDate, editing.EndDate);
                var available = balance.RemainingDays - held;
                var requested = DaysBetween(start, end);

                if (requested == 0)
                {
                    ModelState.AddModelError(nameof(model.StartDate),
                        "These dates are all weekends or holidays. Pick at least one working day.");
                }
                else if (leaveType.DocumentAfterDays is int docDays && requested >= docDays)
                {
                    // Sick Leave of 3+ working days, Maternity Leave: a medical certificate.
                    model.DocIssuedBy = (model.DocIssuedBy ?? "").Trim();

                    if (model.DocIssuedBy.Length == 0)
                        ModelState.AddModelError(nameof(model.DocIssuedBy), "Enter the clinic or doctor that issued the medical certificate.");
                    if (model.DocIssuedOn == null)
                        ModelState.AddModelError(nameof(model.DocIssuedOn), "Enter the date the medical certificate was issued.");
                    else if (model.DocIssuedOn.Value.Date > DateTime.Today)
                        ModelState.AddModelError(nameof(model.DocIssuedOn), "The issue date can't be in the future.");
                    if (!model.DocWillSubmit)
                        ModelState.AddModelError(nameof(model.DocWillSubmit), "Confirm that you'll hand the original to HR.");
                }
                else if (requested > available)
                {
                    ModelState.AddModelError(nameof(model.LeaveTypeId),
                        $"Not enough credits: {available:0.#} {leaveType.LeaveName} day(s) left after your pending requests.");
                }
            }

            if (!ModelState.IsValid)
            {
                await FillFormDataAsync(model, employee);
                await SetShellDataAsync(employee);
                return View(model);
            }

            var route = await RouteForAsync(employee);
            var fullName = $"{employee.FirstName} {employee.LastName}";

            if (editing != null)
            {
                // Resubmitting: same request, new details, back to the first reviewer.
                editing.LeaveTypeId = leaveType!.Id;
                editing.StartDate = start;
                editing.EndDate = end;
                editing.Reason = model.Reason;
                editing.Status = route.Status;
                await SaveDocumentAsync(editing, leaveType!, model);

                _db.ActivityLogs.Add(new ActivityLog
                {
                    Action = "Leave Resubmitted",
                    Description = $"{fullName} edited and resubmitted {leaveType.LeaveName} for {start:MMM d} – {end:MMM d, yyyy}. {route.Note}".Trim()
                                  + " " + Services.RequestCenter.Tag("Leave", editing.Id),
                    PerformedBy = fullName
                });
                await _db.SaveChangesAsync();

                TempData["Success"] = route.Status == LeaveStatus.PendingHead
                    ? $"Request #{editing.Id} resubmitted. It's waiting for {route.ReviewerName} to review."
                    : $"Request #{editing.Id} resubmitted. It went straight to HR.";
                return RedirectToAction(nameof(Index));
            }

            var request = new LeaveRequest
            {
                EmployeeId = employee.Id,
                LeaveTypeId = leaveType!.Id,
                StartDate = start,
                EndDate = end,
                Reason = model.Reason,
                Status = route.Status,
                DateFiled = DateTime.Now
            };
            _db.LeaveRequests.Add(request);
            await _db.SaveChangesAsync();   // gives the request its id for the log tag
            await SaveDocumentAsync(request, leaveType!, model);

            _db.ActivityLogs.Add(new ActivityLog
            {
                Action = "Leave Request Submitted",
                Description = $"{fullName} filed {leaveType.LeaveName} for {start:MMM d} – {end:MMM d, yyyy}. {route.Note}".Trim()
                              + " " + Services.RequestCenter.Tag("Leave", request.Id),
                PerformedBy = fullName
            });

            await _db.SaveChangesAsync();

            TempData["Success"] = route.Status == LeaveStatus.PendingHead
                ? $"Request submitted. It's waiting for {route.ReviewerName} to review."
                : "Request submitted. It went straight to HR for the final decision.";

            return RedirectToAction(nameof(Index));
        }

        // POST: /LeaveRequest/Cancel/5  (only while nobody has decided yet)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var employee = await GetCurrentEmployeeAsync();
            if (employee == null) return Forbid();

            var request = await _db.LeaveRequests
                .FirstOrDefaultAsync(r => r.Id == id && r.EmployeeId == employee.Id);
            if (request == null) return NotFound();

            if (!LeaveStatus.Open.Contains(request.Status))
            {
                TempData["Error"] = "Only pending or returned requests can be cancelled.";
                return RedirectToAction(nameof(Index));
            }

            request.Status = LeaveStatus.Cancelled;
            var fullName = $"{employee.FirstName} {employee.LastName}";
            _db.ActivityLogs.Add(new ActivityLog
            {
                Action = "Leave Request Cancelled",
                Description = $"{fullName} cancelled leave request #{request.Id}. " + Services.RequestCenter.Tag("Leave", request.Id),
                PerformedBy = fullName
            });
            await _db.SaveChangesAsync();

            TempData["Success"] = $"Request #{request.Id} was cancelled.";
            return RedirectToAction(nameof(Index));
        }

        // ---------------------------------------------------------------
        // Helpers
        // ---------------------------------------------------------------

        // Working days, both ends included: weekends and holidays (the Holidays
        // table HR manages) don't count. Fri → Mon = 2 days.
        private int DaysBetween(DateTime start, DateTime end)
            => LeaveRules.WorkingDays(start, end, Holidays);

        // Saves (or removes) the medical certificate details of a leave.
        // The caller saves the changes.
        private async Task SaveDocumentAsync(LeaveRequest request, LeaveType type, LeaveRequestFormViewModel model)
        {
            var needed = type.DocumentAfterDays is int docDays &&
                         DaysBetween(request.StartDate, request.EndDate) >= docDays;
            var doc = await _db.LeaveDocuments.FirstOrDefaultAsync(d => d.LeaveRequestId == request.Id);

            if (!needed)
            {
                if (doc != null) _db.LeaveDocuments.Remove(doc);
                return;
            }

            if (doc == null)
            {
                doc = new LeaveDocument { LeaveRequestId = request.Id };
                _db.LeaveDocuments.Add(doc);
            }

            doc.DocumentType = "Medical certificate";
            doc.IssuedBy = model.DocIssuedBy ?? "";
            doc.IssuedOn = model.DocIssuedOn?.Date ?? DateTime.Today;
        }

        private HashSet<DateTime>? _holidays;
        private HashSet<DateTime> Holidays => _holidays ??= _db.Holidays.AsNoTracking()
            .Select(h => h.Date).ToList()
            .Select(d => d.Date).ToHashSet();

        // Finds the Employee row for the logged-in user: by the account link
        // first, then by email for older records that have no link yet.
        private async Task<Employee?> GetCurrentEmployeeAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null || !user.IsActive) return null;

            var employee = await _db.Employees
                .Include(e => e.Department)
                .FirstOrDefaultAsync(e => e.ApplicationUserId == user.Id);

            if (employee == null && !string.IsNullOrWhiteSpace(user.Email))
            {
                var matches = await _db.Employees
                    .Include(e => e.Department)
                    .Where(e => e.Email == user.Email)
                    .Take(2)
                    .ToListAsync();
                if (matches.Count == 1) employee = matches[0];
            }

            return employee;
        }

        // Who reviews a new request first?
        // The Department Head, unless the requester IS the head,
        // or the department has no active head. Then it goes straight to HR.
        private async Task<(string Status, string Note, string ReviewerName)> RouteForAsync(Employee employee)
        {
            if (employee.Position == DepartmentHeadPosition)
                return (LeaveStatus.PendingHR, "Sent to HR: requester is the department head.", "HR");

            var head = await _db.Employees
                .Where(e => e.DepartmentId == employee.DepartmentId
                    && e.Position == DepartmentHeadPosition
                    && e.Id != employee.Id
                    && (e.ApplicationUser == null || e.ApplicationUser.IsActive))
                .Select(e => new { e.Id, e.FirstName, e.LastName })
                .FirstOrDefaultAsync();

            if (head == null)
            {
                var dept = employee.Department?.DepartmentName ?? "Your department";
                return (LeaveStatus.PendingHR, $"Sent to HR: {dept} has no active department head.", "HR");
            }

            // A head who is on leave doesn't receive requests while away.
            if (await new Services.RequestCenter(_db, _userManager).OnLeaveUntilAsync(head.Id) is DateTime until)
                return (LeaveStatus.PendingHR, $"Sent to HR: {head.FirstName} {head.LastName} (Dept Head) is on leave until {until:MMM d}.", "HR");

            return (LeaveStatus.PendingHead, string.Empty, $"{head.FirstName} {head.LastName}");
        }

        // Every employee gets this year's credits (LeaveCredits) and remaining
        // days (LeaveBalances) per leave type, starting at the type's default
        // yearly credits, the first time they need them.
        private async Task<LeaveBalance> GetOrCreateBalanceAsync(int employeeId, LeaveType type)
        {
            var credit = await new Services.LeaveLedger(_db).GetOrCreateAsync(employeeId, type);

            if (credit.Id == 0 || credit.Balance!.Id == 0)
                await _db.SaveChangesAsync();

            return credit.Balance!;
        }

        private async Task<int> PendingDaysAsync(int employeeId, int leaveTypeId)
        {
            var open = await _db.LeaveRequests
                .Where(r => r.EmployeeId == employeeId
                    && r.LeaveTypeId == leaveTypeId
                    && (r.StatusId == StatusIds.PendingHead
                        || r.StatusId == StatusIds.PendingHR
                        || r.StatusId == StatusIds.Returned))
                .Select(r => new { r.StartDate, r.EndDate })
                .ToListAsync();

            return open.Sum(r => DaysBetween(r.StartDate, r.EndDate));
        }

        private async Task FillFormDataAsync(LeaveRequestFormViewModel model, Employee employee)
        {
            var allTypes = await _db.LeaveTypes.OrderBy(t => t.LeaveName).ToListAsync();

            // Only the leave types this employee may file (Philippine law).
            var types = allTypes.Where(t => LeaveRules.IsEligible(t, employee)).ToList();
            model.HiddenTypes = allTypes.Count - types.Count;
            model.Holidays = Holidays.Select(d => d.ToString("yyyy-MM-dd")).ToList();

            model.LeaveTypes = new List<LeaveTypeOption>();
            foreach (var type in types)
            {
                var balance = await GetOrCreateBalanceAsync(employee.Id, type);
                var held = await PendingDaysAsync(employee.Id, type.Id);
                model.LeaveTypes.Add(new LeaveTypeOption
                {
                    Id = type.Id,
                    Name = type.LeaveName,
                    DaysLeft = balance.RemainingDays - held,
                    DocumentAfterDays = type.DocumentAfterDays
                });
            }

            var route = await RouteForAsync(employee);
            model.RouteNote = route.Status == LeaveStatus.PendingHead
                ? $"It goes to {route.ReviewerName} (Dept Head) first, then HR."
                : route.Note.Replace("Sent to HR: ", "It goes straight to HR because ");
        }

        // Name, role and department for the sidebar and top bar.
        private async Task SetShellDataAsync(Employee employee)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user != null)
            {
                ViewData["Shell"] = await new Services.NotificationCenter(_db, _userManager).ShellFor(user, "my-requests");
                return;
            }
            SetShellData(employee);
        }

        private void SetShellData(Employee employee)
        {
            var role = User.IsInRole("HR") ? "HR"
                : User.IsInRole("DepartmentHead") ? "DeptHead"
                : User.IsInRole("Admin") ? "Admin"
                : "Employee";

            ViewData["Shell"] = new ShellModel
            {
                UserName = $"{employee.FirstName} {employee.LastName}",
                Role = role,
                RoleLabel = Helpers.ShyftUi.RoleLabel(role),
                DeptName = employee.Department?.DepartmentName,
                ActivePage = "my-requests"
            };
        }
    }
}
