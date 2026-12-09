using Employee_Leave_and_Overtime_Management_System.Services;
using Employee_Leave_and_Overtime_Management_System.ViewModel;
using Employee_Leave_and_Overtime_Management_System.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Employee_Leave_and_Overtime_Management_System.Controllers
{
    // FRONT-END PREVIEW ONLY.
    // Shows the real views filled with the prototype's sample data, so the
    // design can be built without MySQL. Use "Prototype: switch account" in
    // the top bar to see each role's dashboard. Works only while
    // "FrontEndPreview" is true in appsettings.Development.json.
    [AllowAnonymous]
    public class PreviewController : Controller
    {
        private const string UserCookie = "shyft_preview_user";
        private readonly bool _enabled;
        private readonly IConfiguration _config;

        public PreviewController(IConfiguration config)
        {
            _config = config;
            _enabled = config.GetValue<bool>("FrontEndPreview");
        }

        // Pages anyone can open without logging in.
        private static readonly string[] OpenPages = { nameof(Login), nameof(Register), nameof(SwitchUser), nameof(About) };

        public override void OnActionExecuting(ActionExecutingContext context)
        {
            if (!_enabled)
                context.Result = NotFound();
            else if (!SignedIn && !OpenPages.Contains(context.RouteData.Values["action"] as string))
                context.Result = RedirectToAction(nameof(Login));
            base.OnActionExecuting(context);
        }

        private bool SignedIn => Request.Cookies[UserCookie] is { } id && PreviewStore.UserExists(id);

        // The account that is logged in to the preview.
        private string CurrentUser
        {
            get
            {
                var id = Request.Cookies[UserCookie];
                return id != null && PreviewStore.UserExists(id) ? id : "u1";
            }
        }

        private void SignInAs(string id) =>
            Response.Cookies.Append(UserCookie, id, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Lax });

        // ---------------- Log in / Create account / Sign out ----------------
        // Same views as the real AccountController; these use the sample accounts.

        // The sample accounts are listed in docs/sample-accounts.md, not on the page.
        private void LoginViewData() => ViewData["Preview"] = true;

        [HttpGet]
        public IActionResult Login()
        {
            if (SignedIn) return RedirectToAction(nameof(Dashboard));
            LoginViewData();
            return View("~/Views/Account/Login.cshtml", new LoginViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Login(LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                var id = PreviewStore.LogIn(model.LoginIdentifier, model.Password, out var error);
                if (id != null)
                {
                    SignInAs(id);
                    return RedirectToAction(nameof(Dashboard));
                }
                ModelState.AddModelError(string.Empty, error);
            }
            model.Password = "";
            LoginViewData();
            return View("~/Views/Account/Login.cshtml", model);
        }

        [HttpGet]
        public IActionResult Register()
        {
            ViewData["Preview"] = true;
            return View("~/Views/Account/Register.cshtml", new RegisterViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Register(RegisterViewModel model)
        {
            if (ModelState.IsValid)
            {
                var error = PreviewStore.Register(model.FirstName, model.LastName, model.Email);
                if (error.Length == 0)
                {
                    TempData["SuccessMessage"] = "Account request sent. You can log in once your System Administrator approves it and gives you an Employee ID.";
                    return RedirectToAction(nameof(Login));
                }
                ModelState.AddModelError(nameof(model.Email), error);
            }
            ViewData["Preview"] = true;
            return View("~/Views/Account/Register.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Logout()
        {
            Response.Cookies.Delete(UserCookie);
            return RedirectToAction(nameof(Login));
        }

        private void UseShell(string activePage) =>
            ViewData["Shell"] = PreviewStore.Shell(CurrentUser, activePage);

        // /Preview/SwitchUser?id=u3
        public IActionResult SwitchUser(string id)
        {
            if (PreviewStore.UserExists(id)) SignInAs(id);
            return RedirectToAction(nameof(Dashboard));
        }

        // /Preview/Dashboard : the dashboard for the current account's role
        public IActionResult Dashboard()
        {
            var uid = CurrentUser;
            UseShell("dashboard");
            return PreviewStore.RoleOf(uid) switch
            {
                "DeptHead" => View("~/Views/Dashboards/DepartmentHead.cshtml", PreviewStore.DeptHeadDash(uid)),
                "HR" => View("~/Views/Dashboards/HR.cshtml", PreviewStore.HrDash(uid)),
                "Admin" => View("~/Views/Dashboards/Admin.cshtml", PreviewStore.AdminDash(uid)),
                _ => View("~/Views/Dashboards/Employee.cshtml", PreviewStore.EmployeeDash(uid))
            };
        }

        // /Preview/Index : My Leave Requests
        public IActionResult Index()
        {
            if (PreviewStore.RoleOf(CurrentUser) == "Admin") return RedirectToAction(nameof(Dashboard));
            UseShell("my-requests");
            return View("~/Views/LeaveRequest/Index.cshtml", PreviewStore.MyLeave(CurrentUser));
        }

        // /Preview/Create : Request Time Off
        public IActionResult Create()
        {
            if (PreviewStore.RoleOf(CurrentUser) == "Admin") return RedirectToAction(nameof(Dashboard));
            UseShell("my-requests");
            var model = PreviewStore.FillForm(CurrentUser, new LeaveRequestFormViewModel
            {
                StartDate = DateTime.Today,
                EndDate = DateTime.Today
            });
            return View("~/Views/LeaveRequest/Create.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(LeaveRequestFormViewModel model)
        {
            // The store does all the checks, so ignore the attribute ones.
            ModelState.Clear();
            var errors = PreviewStore.SubmitLeave(CurrentUser, model, out var message);
            if (errors.Any())
            {
                foreach (var (field, text) in errors) ModelState.AddModelError(field, text);
                UseShell("my-requests");
                return View("~/Views/LeaveRequest/Create.cshtml", PreviewStore.FillForm(CurrentUser, model));
            }

            TempData["Success"] = message;
            return RedirectToAction(nameof(Index));
        }

        // ---------------- Overtime + Undertime (everyone except the Admin) ----------------

        public IActionResult Overtime() => TimeForm("Overtime", TimeSpan.FromHours(18), TimeSpan.FromHours(21));
        public IActionResult Undertime() => TimeForm("Undertime", TimeSpan.FromHours(15), TimeSpan.FromHours(17));

        // Defaults match the prototype: overtime 6–9 PM, undertime leave at 3 PM with a 5 PM shift end.
        private IActionResult TimeForm(string kind, TimeSpan start, TimeSpan end)
        {
            if (PreviewStore.RoleOf(CurrentUser) == "Admin") return RedirectToAction(nameof(Dashboard));
            UseShell("my-requests");
            var model = PreviewStore.FillTimeForm(CurrentUser, new TimeRequestFormViewModel
            {
                Kind = kind, Date = DateTime.Today, StartTime = start, EndTime = end
            });
            return View("~/Views/Pages/TimeRequest.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("Overtime")]
        public IActionResult SubmitOvertime(TimeRequestFormViewModel model) => SubmitTime("Overtime", model);

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("Undertime")]
        public IActionResult SubmitUndertime(TimeRequestFormViewModel model) => SubmitTime("Undertime", model);

        private IActionResult SubmitTime(string kind, TimeRequestFormViewModel model)
        {
            if (PreviewStore.RoleOf(CurrentUser) == "Admin") return RedirectToAction(nameof(Dashboard));
            model.Kind = kind;
            ModelState.Clear();   // the store does all the checks
            var errors = PreviewStore.SubmitTime(CurrentUser, model, out var message);
            if (errors.Any())
            {
                foreach (var (field, text) in errors) ModelState.AddModelError(field, text);
                UseShell("my-requests");
                return View("~/Views/Pages/TimeRequest.cshtml", PreviewStore.FillTimeForm(CurrentUser, model));
            }
            TempData["Success"] = message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Cancel(int id, string? back)
        {
            var message = PreviewStore.Cancel(CurrentUser, id);
            if (message == "Request cancelled.") TempData["Success"] = message;
            else TempData["Error"] = message;
            return Back(back, "/Preview/Index");
        }

        // ---------------- Request details + history ----------------
        // The owner, the Dept Head who reviews them, and HR can open it (not the Admin).

        public IActionResult Details(int id)
        {
            var model = PreviewStore.Details(CurrentUser, id);
            if (model == null)
            {
                TempData["Toast"] = "That request doesn’t exist or isn’t yours to see.";
                return RedirectToAction(nameof(Dashboard));
            }
            UseShell(model.IsMine ? "my-requests" : PreviewStore.RoleOf(CurrentUser) == "HR" ? "hr-requests" : "reviews");
            return View("~/Views/Pages/RequestDetails.cshtml", model);
        }

        // ---------------- Edit a Returned request ----------------
        // Opens the same form it was filed with; saving sends it through review again.
        // The forms post back to Create / Overtime / Undertime with EditId set.

        public IActionResult Edit(int id)
        {
            var kind = PreviewStore.EditableKind(CurrentUser, id);
            if (kind == null)
            {
                TempData["Error"] = "Only your own Returned requests can be edited.";
                return RedirectToAction(nameof(Index));
            }
            UseShell("my-requests");
            return kind == "Leave"
                ? View("~/Views/LeaveRequest/Create.cshtml", PreviewStore.FillForm(CurrentUser, PreviewStore.LeaveFormForEdit(CurrentUser, id)))
                : View("~/Views/Pages/TimeRequest.cshtml", PreviewStore.FillTimeForm(CurrentUser, PreviewStore.TimeFormForEdit(CurrentUser, id)));
        }

        // Recommend / Return / Reject (Dept Head) and Approve / Return / Reject (HR)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Decide(int id, string mode, string? why, string? back)
        {
            TempData["Toast"] = PreviewStore.Decide(CurrentUser, id, mode, why);
            return !string.IsNullOrEmpty(back) && Url.IsLocalUrl(back)
                ? LocalRedirect(back)
                : RedirectToAction(nameof(Dashboard));
        }

        // Pages a role may not open send the user back to their dashboard.
        // (The roles rules are in docs/shyft-roles.md.)
        private IActionResult? Deny(params string[] roles)
        {
            if (roles.Contains(PreviewStore.RoleOf(CurrentUser))) return null;
            TempData["Toast"] = "You don’t have access to that page.";
            return RedirectToAction(nameof(Dashboard));
        }

        // ---------------- My Profile (every role) ----------------

        public IActionResult Profile()
        {
            UseShell("profile");
            return View("~/Views/Pages/Profile.cshtml", PreviewStore.Profile(CurrentUser));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("Profile")]
        public IActionResult SaveProfile(ProfileModel form)
        {
            if (ModelState.IsValid)
            {
                var error = PreviewStore.UpdateProfile(CurrentUser, form.Email, form.Phone);
                if (error.Length == 0)
                {
                    TempData["Success"] = "Your contact details were saved.";
                    return RedirectToAction(nameof(Profile));
                }
                ModelState.AddModelError(nameof(form.Email), error);
            }

            // Show the form again with the read-only details filled back in.
            var model = PreviewStore.Profile(CurrentUser);
            model.Email = form.Email;
            model.Phone = form.Phone;
            UseShell("profile");
            return View("~/Views/Pages/Profile.cshtml", model);
        }

        // ---------------- Department Head ----------------

        public IActionResult Reviews(string? tab)
        {
            if (Deny("DeptHead") is { } no) return no;
            UseShell("reviews");
            return View("~/Views/Pages/Reviews.cshtml", PreviewStore.Reviews(CurrentUser, tab));
        }

        public IActionResult Team()
        {
            if (Deny("DeptHead") is { } no) return no;
            UseShell("team");
            return View("~/Views/Pages/Team.cshtml", PreviewStore.Team(CurrentUser));
        }

        // ---------------- HR ----------------

        public IActionResult HrRequests(string? tab)
        {
            if (Deny("HR") is { } no) return no;
            UseShell("hr-requests");
            return View("~/Views/Pages/HrRequests.cshtml", PreviewStore.HrRequests(CurrentUser, tab));
        }

        public IActionResult Employees()
        {
            if (Deny("HR") is { } no) return no;
            UseShell("employees");
            return View("~/Views/Pages/Employees.cshtml", PreviewStore.Employees());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Credits(string id, Dictionary<int, decimal> totals)
        {
            if (Deny("HR") is { } no) return no;
            var result = PreviewStore.SetCredits(CurrentUser, id, totals);
            if (result.StartsWith("Credits saved")) TempData["Toast"] = result;
            else TempData["Error"] = result;
            return RedirectToAction(nameof(Employees));
        }

        public IActionResult LeaveTypes()
        {
            if (Deny("HR") is { } no) return no;
            UseShell("leave-types");
            return View("~/Views/Pages/LeaveTypes.cshtml", PreviewStore.LeaveTypes());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("LeaveTypes")]
        public IActionResult AddLeaveType(string? name, decimal? days)
        {
            if (Deny("HR") is { } no) return no;
            var error = PreviewStore.AddLeaveType(CurrentUser, name, days);
            if (error.Length == 0)
            {
                TempData["Toast"] = $"{name!.Trim()} added to every employee’s balance.";
                return RedirectToAction(nameof(LeaveTypes));
            }

            var model = PreviewStore.LeaveTypes();
            model.NewName = name;
            model.NewDays = days;
            model.Error = error;
            UseShell("leave-types");
            return View("~/Views/Pages/LeaveTypes.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditLeaveType(int id, string? name, decimal? days)
        {
            if (Deny("HR") is { } no) return no;
            Report(PreviewStore.EditLeaveType(CurrentUser, id, name, days), " saved.");
            return RedirectToAction(nameof(LeaveTypes));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteLeaveType(int id)
        {
            if (Deny("HR") is { } no) return no;
            Report(PreviewStore.DeleteLeaveType(CurrentUser, id), " deleted.");
            return RedirectToAction(nameof(LeaveTypes));
        }

        public IActionResult Reports()
        {
            if (Deny("HR") is { } no) return no;
            UseShell("reports");
            return View("~/Views/Pages/HrReports.cshtml", PreviewStore.HrReports());
        }

        // ---------------- Notifications (every role) ----------------

        // Leave Balance: anyone who files leave (not the Admin).
        public IActionResult Balance()
        {
            if (PreviewStore.RoleOf(CurrentUser) == "Admin") return RedirectToAction(nameof(Dashboard));
            UseShell("balance");
            return View("~/Views/Pages/Balance.cshtml", PreviewStore.Balance(CurrentUser));
        }

        public IActionResult Notifications()
        {
            var model = PreviewStore.Notifications(CurrentUser);   // marks them read
            UseShell("notifications");
            return View("~/Views/Pages/Notifications.cshtml", model);
        }

        // ---------------- System Administrator ----------------

        // After a form, go back to the page it came from (same site only).
        private IActionResult Back(string? back, string fallback) =>
            !string.IsNullOrEmpty(back) && Url.IsLocalUrl(back) ? LocalRedirect(back) : Redirect(fallback);

        // Messages that start like these are successes (toast); anything else is an error (red notice).
        private void Report(string message, params string[] okStarts)
        {
            if (okStarts.Any(s => message.Contains(s))) TempData["Toast"] = message;
            else TempData["Error"] = message;
        }

        public IActionResult Accounts(string? tab, string? q, bool create = false)
        {
            if (Deny("Admin") is { } no) return no;
            UseShell("accounts");
            var model = PreviewStore.Accounts(CurrentUser, tab, q);
            model.ShowCreateForm = create;
            return View("~/Views/Pages/Accounts.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult CreateAccount([Bind(Prefix = "Form")] CreateAccountForm form)
        {
            if (Deny("Admin") is { } no) return no;
            if (ModelState.IsValid)
            {
                var (error, message) = PreviewStore.CreateAccount(CurrentUser, form);
                if (error.Length == 0)
                {
                    TempData["Toast"] = message;
                    return Redirect("/Preview/Accounts");
                }
                ModelState.AddModelError(string.Empty, error);
            }
            // Show the list again with the form open and the errors under each field.
            UseShell("accounts");
            var model = PreviewStore.Accounts(CurrentUser, null, null);
            model.Form = form;
            model.ShowCreateForm = true;
            return View("~/Views/Pages/Accounts.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AccountActive(string id, bool active, string? back)
        {
            if (Deny("Admin") is { } no) return no;
            Report(PreviewStore.SetActive(CurrentUser, id, active), "is now");
            return Back(back, "/Preview/Accounts");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AccountRole(string id, string role, string? deptId, string? back)
        {
            if (Deny("Admin") is { } no) return no;
            Report(PreviewStore.ChangeRole(CurrentUser, id, role, deptId), "is now");
            return Back(back, "/Preview/Accounts");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult EditAccount(string id, string? name, string? email, string? phone, string? position, DateTime? hired, string? back)
        {
            if (Deny("Admin") is { } no) return no;
            Report(PreviewStore.EditAccount(CurrentUser, id, name, email, phone, position, hired), "Details saved");
            return Back(back, "/Preview/Accounts");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ApproveRegistration(int id, string role, string? deptId, string? position, string? back)
        {
            if (Deny("Admin") is { } no) return no;
            Report(PreviewStore.ApproveRegistration(CurrentUser, id, role, deptId, position), "approved.");
            return Back(back, "/Preview/Accounts?tab=Registrations");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeclineRegistration(int id, string? back)
        {
            if (Deny("Admin") is { } no) return no;
            Report(PreviewStore.DeclineRegistration(CurrentUser, id), "was declined");
            return Back(back, "/Preview/Accounts?tab=Registrations");
        }

        public IActionResult Departments()
        {
            if (Deny("Admin") is { } no) return no;
            UseShell("departments");
            return View("~/Views/Pages/Departments.cshtml", PreviewStore.Departments());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AddDepartment(string? name)
        {
            if (Deny("Admin") is { } no) return no;
            var error = PreviewStore.AddDepartment(CurrentUser, name);
            if (error.Length == 0)
            {
                TempData["Toast"] = $"{name!.Trim()} added. Assign a head so its requests are reviewed before HR.";
                return Redirect("/Preview/Departments");
            }
            UseShell("departments");
            var model = PreviewStore.Departments();
            model.NewName = name;
            model.Error = error;
            return View("~/Views/Pages/Departments.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AssignHead(string id, string userId)
        {
            if (Deny("Admin") is { } no) return no;
            Report(PreviewStore.AssignHead(CurrentUser, id, userId), "is now head");
            return Redirect("/Preview/Departments");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RemoveHead(string id)
        {
            if (Deny("Admin") is { } no) return no;
            Report(PreviewStore.RemoveHead(CurrentUser, id), "no longer head");
            return Redirect("/Preview/Departments");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RenameDepartment(string id, string? name)
        {
            if (Deny("Admin") is { } no) return no;
            Report(PreviewStore.RenameDepartment(CurrentUser, id, name), " renamed to ", " saved.");
            return Redirect("/Preview/Departments");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteDepartment(string id)
        {
            if (Deny("Admin") is { } no) return no;
            Report(PreviewStore.DeleteDepartment(CurrentUser, id), " deleted.");
            return Redirect("/Preview/Departments");
        }

        public IActionResult Logs(string? tab)
        {
            if (Deny("Admin") is { } no) return no;
            UseShell("logs");
            return View("~/Views/Pages/ActivityLog.cshtml", PreviewStore.ActivityLog(tab));
        }

        // ---------------- About / Contact (anyone, signed in or not) ----------------

        private AboutPageModel AboutModel(ContactForm? form = null)
        {
            var model = new AboutPageModel
            {
                About = _config.GetSection("About").Get<AboutSettings>() ?? new AboutSettings(),
                SignedIn = SignedIn,
                Form = form ?? new ContactForm()
            };
            // Signed in: fill in who is writing.
            if (form == null && SignedIn)
                (model.Form.Name, model.Form.Email) = PreviewStore.Contact(CurrentUser);
            if (SignedIn) UseShell("about");
            return model;
        }

        public IActionResult About() => View("~/Views/Pages/About.cshtml", AboutModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("About")]
        public IActionResult SendContact([Bind(Prefix = "Form")] ContactForm form)
        {
            if (!ContactForm.Topics.Any(t => t.Value == form.Topic))
                ModelState.AddModelError("Form.Topic", "Choose what your message is about.");
            if (!ModelState.IsValid)
                return View("~/Views/Pages/About.cshtml", AboutModel(form));

            var sentTo = PreviewStore.SendContact(SignedIn ? CurrentUser : null, form);
            TempData["ContactSent"] = $"Message sent to {(sentTo == "HR" ? "HR" : "the System Administrator")}. They’ll reply to {form.Email.Trim()}.";
            return Redirect("/Preview/About#contact");
        }

        // Menu pages that aren't built yet.
        public IActionResult Soon(string id)
        {
            UseShell(id);
            ViewData["Title"] = "Coming soon";
            ViewData["PageName"] = id;
            return View("~/Views/Dashboards/Soon.cshtml");
        }
    }
}
