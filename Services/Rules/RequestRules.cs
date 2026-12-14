using Employee_Leave_and_Overtime_Management_System.Controllers;

namespace Employee_Leave_and_Overtime_Management_System.Services.Rules
{
    // ------------------------------------------------------------------
    // The business rules of Shyft, with no database and no web code.
    //
    // Each method takes plain values and answers a question
    // ("is this leave valid?", "who reviews it first?", "can HR approve it?").
    // The preview (PreviewStore) uses these today; the MySQL version will
    // call the very same methods, so the rules only live in one place.
    // Tests: Shyft.Tests/RequestRulesTests.cs
    // ------------------------------------------------------------------

    /// <summary>A request already on file, as far as the checks need to know.</summary>
    public record ExistingRequest(
        int Id,
        string Kind,            // Leave | Overtime | Undertime
        string Status,
        DateTime From,
        DateTime To,
        TimeSpan? Start = null,
        TimeSpan? End = null,
        string When = "");      // how the request's dates read in a message

    /// <summary>The department facts that decide who reviews a request first.</summary>
    public record RouteInput(string? DeptName, string? HeadId, bool HeadActive, string RequesterId);

    public record RequestRoute(string Status, string? Note);

    public static class RequestRules
    {
        public const string Leave = "Leave";
        public const string Overtime = "Overtime";
        public const string Undertime = "Undertime";

        // ---------------- Status helpers ----------------

        /// <summary>Open requests still hold the employee's dates and credits.</summary>
        public static bool IsOpen(string status) => LeaveStatus.Open.Contains(status);

        /// <summary>Open or approved: these block the same dates being filed again.</summary>
        public static bool BlocksDates(string status) => IsOpen(status) || status == LeaveStatus.Approved;

        // ---------------- Counting ----------------

        /// <summary>Calendar days from start to end, counting both days (Dec 15–17 = 3).</summary>
        public static decimal LeaveDays(DateTime from, DateTime to) => (to.Date - from.Date).Days + 1;

        /// <summary>Hours between two times of the same day (6:00 PM–8:30 PM = 2.5).</summary>
        public static decimal Hours(TimeSpan start, TimeSpan end) => (decimal)(end - start).TotalHours;

        // ---------------- Routing ----------------

        /// <summary>
        /// Who reviews a new request first.
        /// The department head, unless there is none, they are inactive,
        /// or the requester is the head themself: then it goes straight to HR.
        /// </summary>
        public static RequestRoute RouteFor(RouteInput d)
        {
            if (d.DeptName == null || d.HeadId == null)
                return new(LeaveStatus.PendingHR, $"Sent to HR: {d.DeptName ?? "no department"} has no department head");
            if (d.HeadId == d.RequesterId)
                return new(LeaveStatus.PendingHR, "Sent to HR: requester is the department head");
            if (!d.HeadActive)
                return new(LeaveStatus.PendingHR, $"Sent to HR: {d.DeptName} has no active department head");
            return new(LeaveStatus.PendingHead, null);
        }

        // ---------------- Filing leave ----------------

        /// <summary>
        /// Checks a leave request. Returns field name → message; empty means valid.
        /// mine: the employee's other requests (leave out the one being edited).
        /// available: credits left for this type after pending requests,
        /// or null when no type was chosen.
        /// </summary>
        public static Dictionary<string, string> CheckLeave(
            int? leaveTypeId, string? typeName, DateTime? start, DateTime? end, string? reason,
            DateTime today, IEnumerable<ExistingRequest> mine, decimal? available)
        {
            var errs = new Dictionary<string, string>();
            if (leaveTypeId == null || typeName == null) errs["LeaveTypeId"] = "Choose a leave type.";

            if (start == null || end == null) errs["StartDate"] = "Choose the start and end dates.";
            else if (start.Value.Date < today.Date) errs["StartDate"] = "The start date can't be in the past.";
            else if (end.Value.Date < start.Value.Date) errs["EndDate"] = "The end date must be on or after the start date.";

            if (!errs.ContainsKey("StartDate") && !errs.ContainsKey("EndDate"))
            {
                var from = start!.Value.Date;
                var to = end!.Value.Date;
                // Two date ranges overlap when each starts before the other ends.
                var clash = mine.FirstOrDefault(r => r.Kind == Leave && BlocksDates(r.Status) && r.From <= to && r.To >= from);
                if (clash != null)
                    errs["StartDate"] = $"These dates overlap your request #{clash.Id} ({clash.When}).";
                else if (available != null && typeName != null && LeaveDays(from, to) > available.Value)
                    errs["LeaveTypeId"] = $"Not enough credits: {available.Value:0.#} {typeName} day(s) available after your pending requests.";
            }

            if (string.IsNullOrWhiteSpace(reason)) errs["Reason"] = "Add a short reason.";
            return errs;
        }

        // ---------------- Filing overtime / undertime ----------------

        /// <summary>
        /// Checks an overtime or undertime request. Returns field name → message.
        /// Overtime: start and end of the extra work. Undertime: the time they
        /// leave (start) and when the shift normally ends (end).
        /// approvedLeaveId: the approved leave covering that day, if any.
        /// </summary>
        public static Dictionary<string, string> CheckTime(
            string kind, DateTime? date, TimeSpan? start, TimeSpan? end, string? reason,
            DateTime today, IEnumerable<ExistingRequest> mine, int? approvedLeaveId)
        {
            var overtime = kind != Undertime;
            var errs = new Dictionary<string, string>();

            if (date == null) errs["Date"] = "Choose the date.";
            else if (date.Value.Date < today.Date) errs["Date"] = "The date can't be in the past.";

            if (start == null || end == null)
                errs["StartTime"] = overtime ? "Enter the start and end time." : "Enter when you leave and when your shift usually ends.";
            else if (end <= start)
                errs["StartTime"] = overtime ? "The end time must be after the start time." : "You must leave before the end of your shift.";

            if (!errs.Any())
            {
                var day = date!.Value.Date;
                if (approvedLeaveId != null)
                    errs["Date"] = $"You are on approved leave that day (#{approvedLeaveId}).";
                else
                {
                    // Undertime: one per day. Overtime: times can't overlap another overtime.
                    var clash = mine.FirstOrDefault(r => r.Kind == (overtime ? Overtime : Undertime) && r.From.Date == day
                        && BlocksDates(r.Status)
                        && (!overtime || (r.Start < end && r.End > start)));
                    if (clash != null)
                        errs["StartTime"] = overtime
                            ? $"This overlaps your overtime request #{clash.Id} ({clash.When})."
                            : $"You already filed undertime for this day (#{clash.Id}).";
                }
            }

            if (string.IsNullOrWhiteSpace(reason)) errs["Reason"] = "Add a short reason.";
            return errs;
        }

        // ---------------- Owner actions ----------------

        /// <summary>Only the owner, only while the request is still open.</summary>
        public static bool CanCancel(string status, bool isOwner) => isOwner && IsOpen(status);

        /// <summary>Only the owner, only when a reviewer returned it.</summary>
        public static bool CanEdit(string status, bool isOwner) => isOwner && status == LeaveStatus.Returned;

        // ---------------- Reviews ----------------

        /// <summary>Return and reject must say why; recommend and approve may.</summary>
        public static bool NeedsReason(string mode) => mode is "head-return" or "head-reject" or "hr-return" or "hr-reject";

        // The reason picked from the list when rejecting or returning a request
        // (shown as "Reason" in the employee's notification).
        public static readonly string[] DecisionReasons =
        {
            "Coverage conflict",
            "Not enough leave credits",
            "Dates overlap another request",
            "Incomplete or unclear details",
            "Missing supporting document",
            "Filed too late",
            "Other"
        };

        // A reason from the list, or null (anything else is ignored).
        public static string? CleanReason(string? reason) =>
            DecisionReasons.FirstOrDefault(r => string.Equals(r, reason?.Trim(), StringComparison.OrdinalIgnoreCase));

        // Reads "Category: X" back out of a decision's Activity Log text.
        public static string? ReasonIn(string description)
        {
            const string label = "Category: ";
            var at = description.IndexOf(label, StringComparison.Ordinal);
            if (at < 0) return null;
            var start = at + label.Length;
            var end = description.IndexOf(". ", start, StringComparison.Ordinal);
            return (end < 0 ? description[start..] : description[start..end]).Trim();
        }

        /// <summary>
        /// Can this Dept Head act on the request? Returns an error, or null if yes.
        /// The head reviews requests from their own department only, never their own.
        /// </summary>
        public static string? CheckHeadReview(string status, bool reviewerIsHeadOfOwner, bool reviewerIsOwner)
        {
            if (reviewerIsOwner || !reviewerIsHeadOfOwner || status != LeaveStatus.PendingHead)
                return "This request is no longer waiting for your review.";
            return null;
        }

        /// <summary>
        /// Can this user make HR's final decision? Returns an error, or null if yes.
        /// Only HR decides (not Dept Heads, not the Admin), only after the head's
        /// step, and never on their own request.
        /// </summary>
        public static string? CheckHrDecision(string role, string status, bool isOwner)
        {
            if (role != "HR") return "Only HR can make the final decision.";
            if (status != LeaveStatus.PendingHR) return "This request is no longer waiting for HR.";
            if (isOwner) return "You can’t decide your own request. Another HR user must.";
            return null;
        }

        /// <summary>
        /// Leave days are deducted only when HR approves. Approval fails if the
        /// employee no longer has enough credits (e.g. HR lowered them meanwhile).
        /// </summary>
        public static bool HasCredits(decimal remaining, decimal days) => remaining >= days;

        /// <summary>The Dept Head's recommendation text for the request record.</summary>
        public static string Recommendation(bool approve) => approve ? "Recommend Approval" : "Recommend Rejection";
    }
}
