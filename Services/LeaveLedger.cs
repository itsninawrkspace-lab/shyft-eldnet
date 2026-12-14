using Employee_Leave_and_Overtime_Management_System.Models;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.EntityFrameworkCore;

namespace Employee_Leave_and_Overtime_Management_System.Services
{
    // Leave credits (LeaveCredits: days given for the year) and balances
    // (LeaveBalances: remaining days) in one place.
    //
    // An employee who has no credits yet for a leave type this year gets the
    // leave type's DefaultDays (created the first time they're needed).
    public class LeaveLedger
    {
        private readonly EmploymentLeaveAndOvertimeManagementDbContext _db;

        public LeaveLedger(EmploymentLeaveAndOvertimeManagementDbContext db)
        {
            _db = db;
        }

        public static int ThisYear => DateTime.Today.Year;

        // A year's credits (with their balances), for some employees or everyone.
        // Year defaults to this year.
        public async Task<List<LeaveCredit>> CreditsAsync(ICollection<int>? employeeIds = null, int? forYear = null)
        {
            var year = forYear ?? ThisYear;
            var query = _db.LeaveCredits
                .Include(c => c.Balance)
                .Where(c => c.Year == year);

            if (employeeIds != null)
                query = query.Where(c => employeeIds.Contains(c.EmployeeId));

            return await query.ToListAsync();
        }

        // Days given and days remaining for one employee and leave type,
        // from credits already loaded (the type's default when there are none yet).
        public static (int Credited, int Remaining) Of(IEnumerable<LeaveCredit> credits, int employeeId, LeaveType type)
        {
            var credit = credits.FirstOrDefault(c => c.EmployeeId == employeeId && c.LeaveTypeId == type.Id);

            return credit == null
                ? (type.DefaultDays, type.DefaultDays)
                : (credit.Days, credit.Balance?.RemainingDays ?? credit.Days);
        }

        // This year's credit (and balance) for changing it; created from the
        // type's default days if missing. The caller saves.
        public async Task<LeaveCredit> GetOrCreateAsync(int employeeId, LeaveType type)
        {
            var year = ThisYear;
            var credit = await _db.LeaveCredits
                .Include(c => c.Balance)
                .FirstOrDefaultAsync(c => c.EmployeeId == employeeId && c.LeaveTypeId == type.Id && c.Year == year);

            if (credit == null)
            {
                credit = new LeaveCredit
                {
                    EmployeeId = employeeId,
                    LeaveTypeId = type.Id,
                    Year = year,
                    Days = type.DefaultDays,
                    Balance = new LeaveBalance { RemainingDays = type.DefaultDays }
                };
                _db.LeaveCredits.Add(credit);
            }
            else if (credit.Balance == null)
            {
                credit.Balance = new LeaveBalance { RemainingDays = credit.Days };
            }

            return credit;
        }
    }
}
