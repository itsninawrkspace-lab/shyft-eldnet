
using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Models.Request;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EmploymentLeaveAndOvertimeManagement.Data
{
    public class EmploymentLeaveAndOvertimeManagementDbContext
        : IdentityDbContext<ApplicationUser>
    {
        public EmploymentLeaveAndOvertimeManagementDbContext(
            DbContextOptions<EmploymentLeaveAndOvertimeManagementDbContext> options)
            : base(options)
        {
        }

        public DbSet<Department> Departments { get; set; }
        public DbSet<Employee> Employees { get; set; }
        public DbSet<LeaveType> LeaveTypes { get; set; }
        public DbSet<LeaveCredit> LeaveCredits { get; set; }      // yearly days given
        public DbSet<LeaveBalance> LeaveBalances { get; set; }    // remaining days
        public DbSet<RequestStatus> RequestStatuses { get; set; }
        public DbSet<LeaveRequest> LeaveRequests { get; set; }
        public DbSet<OvertimeRequest> OvertimeRequests { get; set; }
        public DbSet<UnderTimeRequest> UnderTimeRequest { get; set; }

        // Admin tools
        public DbSet<ActivityLog> ActivityLogs { get; set; }

        // App-wide settings. The table is called "AppSettings" (it used to be SystemSettings).
        public DbSet<SystemSetting> SystemSettings { get; set; }

        public DbSet<UserPreference> UserPreferences { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            // The NormalizeDatabase migration was written by hand; don't stop
            // "database update" over small differences in the model snapshot.
            optionsBuilder.ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning));
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Shyft doesn't use claims, external logins (Google, Facebook) or
            // tokens, so these Identity tables are not created.
            // (Program.cs uses ShyftClaimsPrincipalFactory, which reads no claims.)
            modelBuilder.Ignore<IdentityUserClaim<string>>();
            modelBuilder.Ignore<IdentityRoleClaim<string>>();
            modelBuilder.Ignore<IdentityUserLogin<string>>();
            modelBuilder.Ignore<IdentityUserToken<string>>();

            modelBuilder.Entity<ApplicationUser>()
                .Property(u => u.AccountStatus)
                .HasMaxLength(20)
                .HasDefaultValue("Approved");

            modelBuilder.Entity<Department>()
                .HasKey(e => e.Id);

            modelBuilder.Entity<Employee>()
                .HasKey(e => e.Id);

            // ---------- Leave credits (yearly) and balances (remaining) ----------
            modelBuilder.Entity<LeaveCredit>()
                .HasIndex(c => new { c.EmployeeId, c.LeaveTypeId, c.Year })
                .IsUnique();

            modelBuilder.Entity<LeaveCredit>()
                .HasOne(c => c.Employee)
                .WithMany(e => e.LeaveCredits)
                .HasForeignKey(c => c.EmployeeId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<LeaveCredit>()
                .HasOne(c => c.LeaveType)
                .WithMany(t => t.LeaveCredits)
                .HasForeignKey(c => c.LeaveTypeId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<LeaveBalance>()
                .HasOne(b => b.LeaveCredit)
                .WithOne(c => c.Balance)
                .HasForeignKey<LeaveBalance>(b => b.LeaveCreditId)
                .OnDelete(DeleteBehavior.Cascade);

            // ---------- Request statuses (lookup table) ----------
            modelBuilder.Entity<RequestStatus>()
                .HasIndex(s => s.Name)
                .IsUnique();

            modelBuilder.Entity<RequestStatus>().HasData(
                new RequestStatus { Id = StatusIds.PendingHead, Name = "Pending" },
                new RequestStatus { Id = StatusIds.PendingHR, Name = "Pending HR Review" },
                new RequestStatus { Id = StatusIds.Approved, Name = "Approved" },
                new RequestStatus { Id = StatusIds.Rejected, Name = "Rejected" },
                new RequestStatus { Id = StatusIds.Returned, Name = "Returned" },
                new RequestStatus { Id = StatusIds.Cancelled, Name = "Cancelled" });

            modelBuilder.Entity<LeaveRequest>()
                .HasOne(r => r.RequestStatus)
                .WithMany()
                .HasForeignKey(r => r.StatusId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<OvertimeRequest>()
                .HasOne(r => r.RequestStatus)
                .WithMany()
                .HasForeignKey(r => r.StatusId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UnderTimeRequest>()
                .HasOne(r => r.RequestStatus)
                .WithMany()
                .HasForeignKey(r => r.StatusId)
                .OnDelete(DeleteBehavior.Restrict);

            // ---------- Per-user preferences ----------
            modelBuilder.Entity<UserPreference>()
                .HasIndex(p => new { p.UserId, p.Name })
                .IsUnique();

            modelBuilder.Entity<UserPreference>()
                .HasOne(p => p.User)
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<LeaveType>()
                .HasKey(e => e.Id);

            modelBuilder.Entity<LeaveRequest>()
                .HasKey(e => e.Id);

            modelBuilder.Entity<OvertimeRequest>()
                .HasKey(e => e.Id);

            modelBuilder.Entity<UnderTimeRequest>()
                .HasKey(e => e.Id);

            // App-wide settings: table "AppSettings", each key unique.
            modelBuilder.Entity<SystemSetting>()
                .ToTable("AppSettings");

            modelBuilder.Entity<SystemSetting>()
                .HasIndex(s => s.SettingKey)
                .IsUnique();

            modelBuilder.Entity<SystemSetting>()
                .Property(s => s.SettingKey)
                .HasMaxLength(100)
                .IsRequired();

            modelBuilder.Entity<ActivityLog>()
                .Property(a => a.Action)
                .HasMaxLength(100)
                .IsRequired();

            modelBuilder.Entity<ActivityLog>()
                .Property(a => a.Description)
                .HasMaxLength(500)
                .IsRequired();
        }
    }
}
