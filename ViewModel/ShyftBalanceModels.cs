namespace Employee_Leave_and_Overtime_Management_System.ViewModel
{
    // The "Leave Balance" page. Same columns as the prototype:
    // yearly credits, used, held by pending requests, remaining.
    public class BalancePageModel
    {
        public int Year { get; set; }
        public decimal TotalCredits { get; set; }
        public decimal TotalUsed { get; set; }
        public decimal TotalPending { get; set; }
        public decimal TotalRemaining => TotalCredits - TotalUsed;
        // What you can still file once pending requests are decided.
        public decimal TotalAvailable => TotalRemaining - TotalPending;

        public List<BalanceRowModel> Rows { get; set; } = new();
        public List<BalanceTakenModel> Taken { get; set; } = new();
        // Days in "Used" that have no request in Shyft (e.g. recorded by HR before the system).
        public decimal TakenDays { get; set; }
        public decimal UsedOutsideRequests => Math.Max(0, TotalUsed - TakenDays);
    }

    public class BalanceRowModel
    {
        public string Name { get; set; } = "";
        public decimal Credits { get; set; }
        public decimal Used { get; set; }
        public decimal Pending { get; set; }
        public decimal Remaining => Credits - Used;
        public decimal Available => Remaining - Pending;
        public int PercentLeft => Credits <= 0 ? 0 : (int)Math.Round(Remaining / Credits * 100);
    }

    // One approved leave that was deducted from the balance.
    public class BalanceTakenModel
    {
        public int Id { get; set; }
        public string Type { get; set; } = "";
        public string When { get; set; } = "";
        public string Length { get; set; } = "";
        public string ApprovedBy { get; set; } = "";
    }
}
