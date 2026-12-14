using System.Text.RegularExpressions;
using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Services.Rules;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Services
{
    // Turns request events written to the Activity Log ("Leave Approved",
    // "...  [leave#5]") into RequestHistory rows. Called by the DbContext on
    // every save, so all the places that log a request event also fill the
    // normalized RequestHistory table.
    public static class RequestHistoryWriter
    {
        // The step names kept in RequestHistory.Action.
        public static readonly string[] Actions =
        {
            "Submitted", "Resubmitted", "Sent to HR", "Recommended", "Not Recommended",
            "Approved", "Rejected", "Returned", "Cancelled"
        };

        private static readonly Regex TagPattern =
            new(@"\[(leave|overtime|undertime)#(\d+)\]", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // "Leave Request Submitted" → "Submitted", "Overtime Not Recommended" → "Not Recommended".
        public static string? ActionOf(string logAction)
        {
            var space = logAction.IndexOf(' ');
            if (space < 0) return null;

            var rest = logAction[(space + 1)..];
            if (rest.StartsWith("Request ")) rest = rest["Request ".Length..];

            return Actions.Contains(rest) ? rest : null;
        }

        public static bool IsRequestEvent(ActivityLog log) =>
            ActionOf(log.Action) != null && TagPattern.IsMatch(log.Description);

        // The note after "Remarks: " (or "Reason: " for HR rejections), without the tag.
        public static string? RemarksOf(string description)
        {
            var text = RequestCenter.Untag(description);
            var label = "Remarks: ";
            var at = text.IndexOf(label, StringComparison.Ordinal);
            if (at < 0) { label = "Reason: "; at = text.IndexOf(label, StringComparison.Ordinal); }
            if (at < 0) return null;

            var note = text[(at + label.Length)..].Trim();
            if (note.Length == 0) return null;
            return note.Length > 500 ? note[..500] : note;
        }

        public static List<RequestHistory> Build(EmploymentLeaveAndOvertimeManagementDbContext db, List<ActivityLog> logs)
        {
            var rows = new List<RequestHistory>();
            var reasons = db.DecisionReasons.AsNoTracking().ToList();

            foreach (var log in logs)
            {
                var action = ActionOf(log.Action);
                var m = TagPattern.Match(log.Description);
                if (action == null || !m.Success) continue;

                var type = RequestCenter.NormalKind(m.Groups[1].Value);   // Leave / Overtime / Undertime
                var id = int.Parse(m.Groups[2].Value);

                // The request's status right after this step (it was saved just before).
                int? status = type switch
                {
                    RequestRules.Overtime => db.OvertimeRequests.AsNoTracking().Where(r => r.Id == id).Select(r => (int?)r.StatusId).FirstOrDefault(),
                    RequestRules.Undertime => db.UnderTimeRequest.AsNoTracking().Where(r => r.Id == id).Select(r => (int?)r.StatusId).FirstOrDefault(),
                    _ => db.LeaveRequests.AsNoTracking().Where(r => r.Id == id).Select(r => (int?)r.StatusId).FirstOrDefault()
                };
                if (status == null) continue;   // the request no longer exists

                // Who did it: the user with that name (the Activity Log stores names).
                var name = log.PerformedBy;
                var actor = db.Users.AsNoTracking()
                    .Where(u => (u.FirstName + " " + u.LastName) == name)
                    .Select(u => u.Id)
                    .FirstOrDefault();

                var reasonName = RequestRules.ReasonIn(RequestCenter.Untag(log.Description));
                var reason = reasonName == null ? null
                    : reasons.FirstOrDefault(r => string.Equals(r.Name, reasonName, StringComparison.OrdinalIgnoreCase));

                rows.Add(new RequestHistory
                {
                    RequestType = type,
                    RequestId = id,
                    Action = action,
                    StatusId = status.Value,
                    ActedById = actor,
                    ReasonId = reason?.Id,
                    Remarks = RemarksOf(log.Description),
                    ActedAt = log.CreatedAt
                });
            }

            return rows;
        }

        // One line for a history timeline: "Approved · Reason: ... · “note”".
        public static string Describe(RequestHistory h)
        {
            var text = h.Action switch
            {
                "Submitted" => "Filed the request",
                "Resubmitted" => "Edited and resubmitted the request",
                "Sent to HR" => "Sent to HR (no department head available)",
                "Recommended" => "Recommended approval",
                "Not Recommended" => "Recommended rejection",
                "Returned" => "Returned for revision",
                _ => h.Action
            };

            if (h.Reason != null) text += $" · Reason: {h.Reason.Name}";
            if (!string.IsNullOrWhiteSpace(h.Remarks)) text += $" · “{h.Remarks}”";
            return text;
        }

        public static string NameOf(RequestHistory h) =>
            h.ActedBy == null ? "System" : $"{h.ActedBy.FirstName} {h.ActedBy.LastName}".Trim();
    }
}
