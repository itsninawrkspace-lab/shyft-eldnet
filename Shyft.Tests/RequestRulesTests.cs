using Employee_Leave_and_Overtime_Management_System.Controllers;
using Employee_Leave_and_Overtime_Management_System.Services.Rules;

namespace Shyft.Tests;

// Unit tests for filing, routing and reviewing requests (Services/Rules/RequestRules.cs).
// "Today" is fixed so the tests give the same result on any day.
public class RequestRulesTests
{
    private static readonly DateTime Today = new(2026, 12, 10);
    private static DateTime Day(int d) => new(2026, 12, d);
    private static readonly List<ExistingRequest> None = new();

    // ---------------- Counting ----------------

    [Fact]
    public void LeaveDays_counts_both_the_first_and_last_day()
    {
        Assert.Equal(3, RequestRules.LeaveDays(Day(15), Day(17)));
        Assert.Equal(1, RequestRules.LeaveDays(Day(15), Day(15)));
    }

    [Fact]
    public void Hours_handles_half_hours()
    {
        Assert.Equal(2.5m, RequestRules.Hours(new TimeSpan(18, 0, 0), new TimeSpan(20, 30, 0)));
    }

    // ---------------- Routing ----------------

    [Fact]
    public void Route_goes_to_the_department_head_first()
    {
        var r = RequestRules.RouteFor(new RouteInput("IT", "u2", true, "u1"));
        Assert.Equal(LeaveStatus.PendingHead, r.Status);
        Assert.Null(r.Note);
    }

    [Theory]
    [InlineData(null, null, true, "u1", "no department has no department head")]
    [InlineData("Finance", null, true, "u7", "Finance has no department head")]
    [InlineData("IT", "u2", true, "u2", "requester is the department head")]
    [InlineData("IT", "u2", false, "u1", "IT has no active department head")]
    public void Route_goes_straight_to_HR_when_no_head_can_review(string? dept, string? head, bool headActive, string requester, string why)
    {
        var r = RequestRules.RouteFor(new RouteInput(dept, head, headActive, requester));
        Assert.Equal(LeaveStatus.PendingHR, r.Status);
        Assert.Equal("Sent to HR: " + why, r.Note);
    }

    // ---------------- Filing leave ----------------

    private static Dictionary<string, string> Leave(DateTime? from, DateTime? to, string? reason = "Family trip",
        IEnumerable<ExistingRequest>? mine = null, decimal? available = 15, int? type = 1) =>
        RequestRules.CheckLeave(type, type == null ? null : "Vacation Leave", from, to, reason, Today, mine ?? None, available);

    [Fact]
    public void Valid_leave_has_no_errors()
    {
        Assert.Empty(Leave(Day(15), Day(17)));
    }

    [Fact]
    public void Leave_needs_a_type_dates_and_reason()
    {
        var errs = RequestRules.CheckLeave(null, null, null, null, "  ", Today, None, null);
        Assert.Equal("Choose a leave type.", errs["LeaveTypeId"]);
        Assert.Equal("Choose the start and end dates.", errs["StartDate"]);
        Assert.Equal("Add a short reason.", errs["Reason"]);
    }

    [Fact]
    public void Leave_cannot_start_in_the_past()
    {
        Assert.Equal("The start date can't be in the past.", Leave(Day(9), Day(11))["StartDate"]);
    }

    [Fact]
    public void Leave_can_start_today()
    {
        Assert.Empty(Leave(Today, Today));
    }

    [Fact]
    public void Leave_end_cannot_be_before_start()
    {
        Assert.Equal("The end date must be on or after the start date.", Leave(Day(17), Day(15))["EndDate"]);
    }

    [Fact]
    public void Leave_needs_enough_credits()
    {
        var errs = Leave(Day(15), Day(19), available: 3);
        Assert.Equal("Not enough credits: 3 Vacation Leave day(s) available after your pending requests.", errs["LeaveTypeId"]);
    }

    [Fact]
    public void Leave_using_exactly_the_remaining_credits_is_allowed()
    {
        Assert.Empty(Leave(Day(15), Day(17), available: 3));
    }

    [Theory]
    [InlineData(LeaveStatus.PendingHead)]
    [InlineData(LeaveStatus.PendingHR)]
    [InlineData(LeaveStatus.Returned)]
    [InlineData(LeaveStatus.Approved)]
    public void Leave_cannot_overlap_an_open_or_approved_leave(string status)
    {
        var mine = new[] { new ExistingRequest(1041, "Leave", status, Day(16), Day(18), When: "Dec 16 – Dec 18, 2026") };
        Assert.Equal("These dates overlap your request #1041 (Dec 16 – Dec 18, 2026).", Leave(Day(15), Day(16), mine: mine)["StartDate"]);
    }

    [Theory]
    [InlineData(LeaveStatus.Rejected)]
    [InlineData(LeaveStatus.Cancelled)]
    public void Rejected_or_cancelled_leave_frees_the_dates(string status)
    {
        var mine = new[] { new ExistingRequest(1041, "Leave", status, Day(15), Day(17)) };
        Assert.Empty(Leave(Day(15), Day(17), mine: mine));
    }

    [Fact]
    public void Overtime_on_the_same_day_does_not_block_leave()
    {
        var mine = new[] { new ExistingRequest(7, "Overtime", LeaveStatus.Approved, Day(15), Day(15)) };
        Assert.Empty(Leave(Day(15), Day(15), mine: mine));
    }

    // ---------------- Filing overtime / undertime ----------------

    private static readonly TimeSpan SixPm = new(18, 0, 0), EightPm = new(20, 0, 0), NinePm = new(21, 0, 0);

    private static Dictionary<string, string> Time(string kind, DateTime? date, TimeSpan? start, TimeSpan? end,
        IEnumerable<ExistingRequest>? mine = null, int? onLeave = null, string? reason = "Release") =>
        RequestRules.CheckTime(kind, date, start, end, reason, Today, mine ?? None, onLeave);

    [Fact]
    public void Valid_overtime_has_no_errors()
    {
        Assert.Empty(Time("Overtime", Day(12), SixPm, NinePm));
    }

    [Fact]
    public void Overtime_end_must_be_after_start()
    {
        Assert.Equal("The end time must be after the start time.", Time("Overtime", Day(12), NinePm, SixPm)["StartTime"]);
    }

    [Fact]
    public void Undertime_must_leave_before_the_shift_ends()
    {
        Assert.Equal("You must leave before the end of your shift.", Time("Undertime", Day(12), NinePm, NinePm)["StartTime"]);
    }

    [Fact]
    public void Time_request_cannot_be_in_the_past()
    {
        Assert.Equal("The date can't be in the past.", Time("Overtime", Day(1), SixPm, NinePm)["Date"]);
    }

    [Fact]
    public void Overlapping_overtime_is_blocked()
    {
        var mine = new[] { new ExistingRequest(5, "Overtime", LeaveStatus.PendingHead, Day(12), Day(12), SixPm, EightPm, "6–8 PM") };
        Assert.Equal("This overlaps your overtime request #5 (6–8 PM).", Time("Overtime", Day(12), new TimeSpan(19, 0, 0), NinePm, mine)["StartTime"]);
    }

    [Fact]
    public void Back_to_back_overtime_is_allowed()
    {
        var mine = new[] { new ExistingRequest(5, "Overtime", LeaveStatus.Approved, Day(12), Day(12), SixPm, EightPm) };
        Assert.Empty(Time("Overtime", Day(12), EightPm, NinePm, mine));
    }

    [Fact]
    public void Only_one_undertime_per_day()
    {
        var mine = new[] { new ExistingRequest(9, "Undertime", LeaveStatus.PendingHR, Day(12), Day(12), new TimeSpan(15, 0, 0), new TimeSpan(17, 0, 0)) };
        Assert.Equal("You already filed undertime for this day (#9).",
            Time("Undertime", Day(12), new TimeSpan(16, 0, 0), new TimeSpan(17, 0, 0), mine)["StartTime"]);
    }

    [Fact]
    public void No_time_request_on_a_day_of_approved_leave()
    {
        Assert.Equal("You are on approved leave that day (#1036).", Time("Overtime", Day(12), SixPm, NinePm, onLeave: 1036)["Date"]);
    }

    // ---------------- Owner actions ----------------

    [Theory]
    [InlineData(LeaveStatus.PendingHead, true, true)]
    [InlineData(LeaveStatus.PendingHR, true, true)]
    [InlineData(LeaveStatus.Returned, true, true)]
    [InlineData(LeaveStatus.Approved, true, false)]
    [InlineData(LeaveStatus.Rejected, true, false)]
    [InlineData(LeaveStatus.PendingHead, false, false)]
    public void Only_the_owner_cancels_and_only_while_open(string status, bool owner, bool expected)
    {
        Assert.Equal(expected, RequestRules.CanCancel(status, owner));
    }

    [Theory]
    [InlineData(LeaveStatus.Returned, true, true)]
    [InlineData(LeaveStatus.Returned, false, false)]
    [InlineData(LeaveStatus.PendingHead, true, false)]
    [InlineData(LeaveStatus.Approved, true, false)]
    public void Only_the_owner_edits_and_only_returned_requests(string status, bool owner, bool expected)
    {
        Assert.Equal(expected, RequestRules.CanEdit(status, owner));
    }

    // ---------------- Reviews ----------------

    [Theory]
    [InlineData("head-return", true)]
    [InlineData("head-reject", true)]
    [InlineData("hr-return", true)]
    [InlineData("hr-reject", true)]
    [InlineData("head-approve", false)]
    [InlineData("hr-approve", false)]
    public void Return_and_reject_need_a_reason(string mode, bool expected)
    {
        Assert.Equal(expected, RequestRules.NeedsReason(mode));
    }

    [Fact]
    public void Head_reviews_their_departments_pending_requests()
    {
        Assert.Null(RequestRules.CheckHeadReview(LeaveStatus.PendingHead, reviewerIsHeadOfOwner: true, reviewerIsOwner: false));
    }

    [Theory]
    [InlineData(LeaveStatus.PendingHR, true, false)]   // already passed to HR
    [InlineData(LeaveStatus.PendingHead, false, false)] // another department
    [InlineData(LeaveStatus.PendingHead, true, true)]   // their own request
    public void Head_cannot_review_other_requests(string status, bool isHead, bool isOwner)
    {
        Assert.Equal("This request is no longer waiting for your review.", RequestRules.CheckHeadReview(status, isHead, isOwner));
    }

    [Fact]
    public void HR_decides_requests_waiting_for_HR()
    {
        Assert.Null(RequestRules.CheckHrDecision("HR", LeaveStatus.PendingHR, isOwner: false));
    }

    [Theory]
    [InlineData("DeptHead")]
    [InlineData("Admin")]
    [InlineData("Employee")]
    public void Only_HR_makes_the_final_decision(string role)
    {
        Assert.Equal("Only HR can make the final decision.", RequestRules.CheckHrDecision(role, LeaveStatus.PendingHR, false));
    }

    [Fact]
    public void HR_waits_for_the_head_step()
    {
        Assert.Equal("This request is no longer waiting for HR.", RequestRules.CheckHrDecision("HR", LeaveStatus.PendingHead, false));
    }

    [Fact]
    public void HR_cannot_decide_their_own_request()
    {
        Assert.Equal("You can’t decide your own request. Another HR user must.", RequestRules.CheckHrDecision("HR", LeaveStatus.PendingHR, true));
    }

    [Theory]
    [InlineData(5, 3, true)]
    [InlineData(3, 3, true)]
    [InlineData(2, 3, false)]
    public void Approval_needs_enough_credits_left(decimal remaining, decimal days, bool expected)
    {
        Assert.Equal(expected, RequestRules.HasCredits(remaining, days));
    }
}
