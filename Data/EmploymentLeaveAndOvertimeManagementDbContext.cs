
using Employee_Leave_and_Overtime_Management_System.Models;
using Employee_Leave_and_Overtime_Management_System.Models.Request;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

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
        public DbSet<LeaveBalance> LeaveBalances { get; set; }
        public DbSet<LeaveType> LeaveTypes { get; set; }
        public DbSet<LeaveRequest> LeaveRequests { get; set; }
        public DbSet<OvertimeRequest> OvertimeRequests { get; set; }
        public DbSet<UnderTimeRequest> UnderTimeRequest { get; set; }

        // Admin tools
        public DbSet<ActivityLog> ActivityLogs { get; set; }
        public DbSet<SystemSetting> SystemSettings { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<ApplicationUser>()
                .Property(u => u.AccountStatus)
                .HasMaxLength(20)
                .HasDefaultValue("Approved");

            modelBuilder.Entity<Department>()
                .HasKey(e => e.Id);

            modelBuilder.Entity<Employee>()
                .HasKey(e => e.Id);

            modelBuilder.Entity<LeaveBalance>()
                .HasKey(e => e.Id);

            modelBuilder.Entity<LeaveType>()
                .HasKey(e => e.Id);

            modelBuilder.Entity<LeaveRequest>()
                .HasKey(e => e.Id);

            modelBuilder.Entity<OvertimeRequest>()
                .HasKey(e => e.Id);

            modelBuilder.Entity<UnderTimeRequest>()
                .HasKey(e => e.Id);

            // Each system setting must have a unique key.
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
