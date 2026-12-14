using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Models.Request;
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
    // Requests of any kind (leave, overtime, undertime), real database:
    //   /Requests/Overtime, /Requests/Undertime   file overtime / undertime (Views/Pages/TimeRequest.cshtml)
    //   /Requests/Details/5?kind=Leave            details + history (owner, their Dept Head, HR)
    //   /Requests/Edit/5?kind=Overtime            edit a returned request and resubmit
    //   /Requests/Cancel/5?kind=Undertime         owner cancels while still open
    // Leave itself is filed on /LeaveRequest/Create (your groupmates' page).
    [Authorize(Roles = "Employee,DepartmentHead,HR")]
    public class RequestsController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly EmploymentLeaveAndOvertimeManagementDbContext _db;

        public RequestsController(
            UserManager<ApplicationUser> userManager,
            EmploymentLeaveAndOvertimeManagementDbContext db)
        {
            _userManager = userManager;
            _db = db;
        }

        private RequestCenter Center => new(_db, _userManager);

        // =====================================================
        // OVERTIME / UNDERTIME
        // =====================================================

        [HttpGet]
        public Task<IActionResult> Overtime() =>
            TimeForm(RequestRules.Overtime, TimeSpan.FromHours(18), TimeSpan.FromHours(21));

        [HttpGet]
        public Task<IActionResult> Undertime() =>
            TimeForm(RequestRules.Undertime, TimeSpan.FromHours(15), TimeSpan.FromHours(17));

        private async Task<IActionResult> TimeForm(string kind, TimeSpan start, TimeSpan end)
        {
            var (user, employee) = await Me();
            if (user == null) return Challenge();
            if (employee == null) return NoEmployee();

            var model = new TimeRequestFormViewModel
            {
                Kind = kind,
                Date = DateTime.Today,
                StartTime = start,
                EndTime = end
            };

            return await ShowTimeForm(user, employee, model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("Overtime")]
        public Task<IActionResult> SubmitOvertime(TimeRequestFormViewModel model) => SubmitTime(RequestRules.Overtime, model);

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("Undertime")]
        public Task<IActionResult> SubmitUndertime(TimeRequestFormViewModel model) => SubmitTime(RequestRules.Undertime, model);

        private async Task<IActionResult> SubmitTime(string kind, TimeRequestFormViewModel model)
        {
            var (user, employee) = await Me();
            if (user == null) return Challenge();
            if (employee == null) return NoEmployee();

            model.Kind = kind;
            model.Reason = (model.Reason ?? "").Trim();
            ModelState.Clear();   // the checks below (RequestRules.CheckTime) decide

            var center = Center;

            // Editing a returned request: same kind, still theirs, still Returned.
            RequestCenter.Req? editing = null;
            if (model.EditId is int editId)
            {
                editing = await center.FindAsync(kind, editId);

                if (editing == null || editing.Employee.Id != employee.Id || editing.Status != LeaveStatus.Returned)
                {
                    TempData["Error"] = "This request can no longer be edited.";
                    return Redirect("/LeaveRequest/Index");
                }
            }

            // The employee's other requests, for the overlap checks.
            var mine = (await center.LoadAsync(new[] { employee.Id }))
                .Where(r => editing == null || !(r.Kind == editing.Kind && r.Id == editing.Id))
                .Select(r => new ExistingRequest(r.Id, r.Kind, r.Status, r.From, r.To, r.Start, r.End, r.When))
                .ToList();

            int? onLeave = null;
            if (model.Date is DateTime day)
            {
                onLeave = mine.FirstOrDefault(r => r.Kind == RequestRules.Leave &&
                                                   r.Status == LeaveStatus.Approved &&
                                                   r.From <= day.Date && r.To >= day.Date)?.Id;
            }

            var errors = RequestRules.CheckTime(kind, model.Date, model.StartTime, model.EndTime,
                model.Reason, DateTime.Today, mine, onLeave);

            if (model.Reason.Length > 500)
                errors["Reason"] = "Keep the reason under 500 characters.";

            // Overtime rule: at most N hours a day (AppSettings, default 4),
            // counting the employee's other overtime that day.
            if (kind == RequestRules.Overtime && !errors.Any() &&
                model.Date is DateTime otDay && model.StartTime is TimeSpan otStart && model.EndTime is TimeSpan otEnd)
            {
                var max = await AppSettingsStore.GetIntAsync(_db, AppSettingsStore.MaxOvertimeHoursPerDay,
                                                             AppSettingsStore.DefaultMaxOvertimeHours);
                var already = mine
                    .Where(x => x.Kind == RequestRules.Overtime && x.From.Date == otDay.Date &&
                                x.Status != LeaveStatus.Rejected && x.Status != LeaveStatus.Cancelled &&
                                x.Start != null && x.End != null)
                    .Sum(x => RequestRules.Hours(x.Start!.Value, x.End!.Value));
                var hours = RequestRules.Hours(otStart, otEnd);

                if (already + hours > max)
                    errors["EndTime"] = already > 0
                        ? $"Overtime is limited to {max} hours a day. You already filed {already:0.#} hour(s) on {otDay:MMM d}."
                        : $"Overtime is limited to {max} hours a day. This request is {hours:0.#} hours.";
            }

            if (errors.Any())
            {
                foreach (var (field, text) in errors)
                    ModelState.AddModelError(field, text);

                return await ShowTimeForm(user, employee, model);
            }

            var route = await center.RouteAsync(employee);
            var name = $"{employee.FirstName} {employee.LastName}".Trim();
            var date = model.Date!.Value.Date;
            var start = model.StartTime!.Value;
            var end = model.EndTime!.Value;
            var when = $"{date:MMM d, yyyy} {RequestCenter.Time(start)} – {RequestCenter.Time(end)}";
            int id;

            if (editing != null)
            {
                switch (editing.Entity)
                {
                    case OvertimeRequest o:
                        o.OvertimeDate = date; o.StartTime = start; o.EndTime = end;
                        o.Hours = Math.Round(RequestRules.Hours(start, end), 2);
                        o.Reason = model.Reason; o.Status = route.Status;
                        break;
                    case UnderTimeRequest u:
                        u.RequestDate = date; u.RequestedStartTime = start; u.RequestedEndTime = end;
                        u.Reason = model.Reason; u.Status = route.Status;
                        break;
                }

                id = editing.Id;
                await _db.SaveChangesAsync();

                center.Log($"{kind} Resubmitted", $"{name} edited and resubmitted {kind.ToLowerInvariant()} for {when}. {route.Note}",
                    name, await center.FindAsync(kind, id));
            }
            else
            {
                if (kind == RequestRules.Overtime)
                {
                    var o = new OvertimeRequest
                    {
                        EmployeeId = employee.Id,
                        OvertimeDate = date,
                        StartTime = start,
                        EndTime = end,
                        Hours = Math.Round(RequestRules.Hours(start, end), 2),
                        Reason = model.Reason,
                        Status = route.Status,
                        DateFiled = DateTime.Now
                    };
                    _db.OvertimeRequests.Add(o);
                    await _db.SaveChangesAsync();
                    id = o.Id;
                }
                else
                {
                    var u = new UnderTimeRequest
                    {
                        EmployeeId = employee.Id,
                        RequestDate = date,
                        RequestedStartTime = start,
                        RequestedEndTime = end,
                        Reason = model.Reason,
                        Status = route.Status,
                        DateFiled = DateTime.Now
                    };
                    _db.UnderTimeRequest.Add(u);
                    await _db.SaveChangesAsync();
                    id = u.Id;
                }

                center.Log($"{kind} Request Submitted", $"{name} filed {kind.ToLowerInvariant()} for {when}. {route.Note}",
                    name, await center.FindAsync(kind, id));
            }

            await _db.SaveChangesAsync();

            TempData["Success"] = route.Status == LeaveStatus.PendingHead
                ? $"{kind} request #{id} {(editing != null ? "resubmitted" : "submitted")}. It's waiting for {route.Reviewer} to review."
                : $"{kind} request #{id} {(editing != null ? "resubmitted" : "submitted")}. It went straight to HR for the final decision.";

            return Redirect("/LeaveRequest/Index");
        }

        private async Task<IActionResult> ShowTimeForm(ApplicationUser user, Employee employee, TimeRequestFormViewModel model)
        {
            var route = await Center.RouteAsync(employee);
            model.RouteNote = route.Note;

            ViewData["Shell"] = await new NotificationCenter(_db, _userManager).ShellFor(user, "my-requests");
            return View("~/Views/Pages/TimeRequest.cshtml", model);
        }

        // =====================================================
        // EDIT (a returned request)
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Edit(int id, string? kind)
        {
            kind = RequestCenter.NormalKind(kind);

            if (kind == RequestRules.Leave)
                return Redirect($"/LeaveRequest/Edit/{id}");

            var (user, employee) = await Me();
            if (user == null) return Challenge();
            if (employee == null) return NoEmployee();

            var r = await Center.FindAsync(kind, id);

            if (r == null || r.Employee.Id != employee.Id || r.Status != LeaveStatus.Returned)
            {
                TempData["Error"] = "Only a returned request can be edited.";
                return Redirect("/LeaveRequest/Index");
            }

            var model = new TimeRequestFormViewModel
            {
                Kind = kind,
                EditId = r.Id,
                Date = r.From,
                StartTime = r.Start,
                EndTime = r.End,
                Reason = r.Reason,
                ReturnNote = await ReturnNote(r)
            };

            return await ShowTimeForm(user, employee, model);
        }

        // =====================================================
        // DETAILS
        // =====================================================

        [HttpGet]
        public async Task<IActionResult> Details(int id, string? kind)
        {
            var (user, me) = await Me();
            if (user == null) return Challenge();

            var center = Center;
            var r = await center.FindAsync(kind, id);
            var roles = await _userManager.GetRolesAsync(user);
            var head = r == null ? null : await center.HeadOfAsync(r.Employee);

            var isMine = r != null && me != null && r.Employee.Id == me.Id;
            var isTheirHead = r != null && me != null && head != null && head.Id == me.Id;
            var isHr = roles.Contains("HR");

            if (r == null || !(isMine || isTheirHead || isHr))
            {
                TempData["Toast"] = "That request isn’t available.";
                return Redirect(isHr ? "/HR/Requests" : "/LeaveRequest/Index");
            }

            // The request's steps, from the RequestHistory table.
            var steps = await center.HistoryOfAsync(r);
            var recs = await center.RecommendationsAsync();

            // The latest note that explains a Return or Rejection.
            var remark = steps.LastOrDefault(h =>
                (h.Action == "Returned" || h.Action == "Rejected") &&
                (h.Remarks != null || h.Reason != null));

            string? RemarkText(RequestHistory? h) =>
                h == null ? null
                : h.Reason != null && h.Remarks != null ? $"{h.Reason.Name} — {h.Remarks}"
                : h.Reason?.Name ?? h.Remarks;

            var history = new List<HistoryItemModel>();

            // Requests filed before history was recorded still show when they were filed.
            if (!steps.Any(h => h.Action == "Submitted"))
            {
                history.Add(new HistoryItemModel
                {
                    Text = "Request filed",
                    By = r.OwnerName,
                    At = r.Filed,
                    Tone = "pending"
                });
            }

            history.AddRange(steps.Select(h => new HistoryItemModel
            {
                Text = RequestHistoryWriter.Describe(h),
                By = RequestHistoryWriter.NameOf(h),
                At = h.ActedAt,
                Tone = h.Action is "Approved" or "Recommended" ? "approved"
                     : h.Action is "Rejected" or "Not Recommended" ? "rejected"
                     : h.Action == "Returned" ? "returned"
                     : h.Action is "Submitted" or "Resubmitted" ? "pending"
                     : "neutral"
            }));

            var model = new RequestDetailsModel
            {
                Id = r.Id,
                Kind = r.Kind,
                Title = r.Title,
                Icon = r.Kind == RequestRules.Leave ? (r.Title.Contains("Sick") ? "umbrella" : "calendar") : "clock",
                When = r.When,
                Length = r.Length,
                Reason = r.Reason,
                Status = r.Status,
                Recommendation = recs.TryGetValue(r.Tag, out var rec) ? rec : "None",
                FiledAt = r.Filed,
                OwnerName = r.OwnerName,
                OwnerEmployeeId = r.Employee.ApplicationUser?.EmployeeNumber ?? "—",
                OwnerDept = r.Employee.Department?.DepartmentName ?? "—",
                OwnerPosition = r.Employee.Position ?? "",
                ReviewPath = head == null || r.Employee.Position == RequestCenter.HeadPosition
                    ? "HR only"
                    : $"{head.FirstName} {head.LastName} (Dept Head), then HR",
                IsMine = isMine,
                CanEdit = RequestRules.CanEdit(r.Status, isMine),
                CanCancel = RequestRules.CanCancel(r.Status, isMine),
                LatestRemark = RemarkText(remark),
                LatestRemarkBy = remark == null ? null : RequestHistoryWriter.NameOf(remark),
                BackUrl = isMine ? "/LeaveRequest/Index" : isHr ? "/HR/Requests?tab=All" : "/DepartmentHead/Reviews?tab=Reviewed",
                BackLabel = isMine ? "My Requests" : isHr ? "Requests" : "Review Requests",
                History = history.OrderBy(h => h.At).ToList()
            };

            // Medical certificate, if this leave needs one.
            if (r.Kind == RequestRules.Leave)
            {
                var doc = await _db.LeaveDocuments
                    .Include(d => d.ReceivedBy)
                    .FirstOrDefaultAsync(d => d.LeaveRequestId == r.Id);

                if (doc != null)
                {
                    model.DocumentType = doc.DocumentType;
                    model.DocumentIssued = $"{DocumentSubmission.Describe(doc.SubmittedVia)} · {doc.SubmittedAt:MMM d, yyyy}";
                    model.DocumentReceived = doc.ReceivedAt == null ? null
                        : $"Received by {(doc.ReceivedBy == null ? "HR" : (doc.ReceivedBy.FirstName + " " + doc.ReceivedBy.LastName).Trim())} on {doc.ReceivedAt:MMM d, yyyy}";
                    model.CanMarkReceived = isHr && doc.ReceivedAt == null && !isMine;
                }
            }

            ViewData["Shell"] = await new NotificationCenter(_db, _userManager)
                .ShellFor(user, isMine ? "my-requests" : isHr ? "hr-requests" : "reviews");

            return View("~/Views/Pages/RequestDetails.cshtml", model);
        }

        // =====================================================
        // CANCEL
        // =====================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id, string? kind, string? back)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return Challenge();

            var message = await Center.CancelAsync(user, RequestCenter.NormalKind(kind), id);

            // My Requests shows "Success" as a notice; other pages show the toast.
            TempData[string.IsNullOrEmpty(back) || back.StartsWith("/LeaveRequest") ? "Success" : "Toast"] = message;

            return !string.IsNullOrEmpty(back) && Url.IsLocalUrl(back)
                ? LocalRedirect(back)
                : Redirect("/LeaveRequest/Index");
        }

        // =====================================================
        // HELPERS
        // =====================================================

        private async Task<(ApplicationUser? User, Employee? Employee)> Me()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null || !user.IsActive) return (null, null);
            return (user, await Center.EmployeeOfAsync(user));
        }

        private IActionResult NoEmployee()
        {
            TempData["Toast"] = "Your account isn’t linked to a department yet. Ask the System Administrator.";
            return Redirect("/Me/Profile");
        }

        private async Task<string?> ReturnNote(RequestCenter.Req r)
        {
            var step = (await Center.HistoryOfAsync(r)).LastOrDefault(h => h.Action == "Returned");
            if (step == null) return null;

            var note = step.Reason != null && step.Remarks != null ? $"{step.Reason.Name} — {step.Remarks}"
                     : step.Reason?.Name ?? step.Remarks ?? "Returned for revision";
            return $"{RequestHistoryWriter.NameOf(step)}: {note}";
        }
    }
}
