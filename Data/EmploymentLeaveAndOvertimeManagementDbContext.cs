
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

        // Normalized history and lookup tables
        public DbSet<RequestHistory> RequestHistories { get; set; }
        public DbSet<DecisionReason> DecisionReasons { get; set; }
        public DbSet<AccountStatus> AccountStatuses { get; set; }
        public DbSet<Position> Positions { get; set; }

        // Philippine leave rules
        public DbSet<CivilStatus> CivilStatuses { get; set; }
        public DbSet<Holiday> Holidays { get; set; }
        public DbSet<LeaveDocument> LeaveDocuments { get; set; }

        // About & Contact messages and their replies
        public DbSet<ContactMessage> ContactMessages { get; set; }
        public DbSet<ContactReply> ContactReplies { get; set; }

        // Every save: (1) positions typed for employees are added to Positions
        // first (Employees.Position is a FK to it), and (2) request events written
        // to the Activity Log ("Leave Approved ... [leave#5]") are also saved as
        // RequestHistory rows, so no controller has to remember to do both.
        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            AddMissingPositions();
            var logs = NewRequestLogs();
            var saved = base.SaveChanges(acceptAllChangesOnSuccess);

            if (logs.Count > 0)
            {
                RequestHistories.AddRange(Employee_Leave_and_Overtime_Management_System.Services.RequestHistoryWriter.Build(this, logs));
                saved += base.SaveChanges(acceptAllChangesOnSuccess);
            }

            return saved;
        }

        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            AddMissingPositions();
            var logs = NewRequestLogs();
            var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

            if (logs.Count > 0)
            {
                RequestHistories.AddRange(Employee_Leave_and_Overtime_Management_System.Services.RequestHistoryWriter.Build(this, logs));
                saved += await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }

            return saved;
        }

        private List<ActivityLog> NewRequestLogs() =>
            ChangeTracker.Entries<ActivityLog>()
                .Where(e => e.State == EntityState.Added &&
                            Employee_Leave_and_Overtime_Management_System.Services.RequestHistoryWriter.IsRequestEvent(e.Entity))
                .Select(e => e.Entity)
                .ToList();

        private void AddMissingPositions()
        {
            var names = ChangeTracker.Entries<Employee>()
                .Where(e => e.State is EntityState.Added or EntityState.Modified)
                .Select(e => e.Entity.Position?.Trim())
                .Where(p => !string.IsNullOrEmpty(p))
                .Select(p => p!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (names.Count == 0) return;

            var pending = ChangeTracker.Entries<Position>()
                .Where(e => e.State == EntityState.Added)
                .Select(e => e.Entity.Name)
                .ToList();

            var existing = Positions.AsNoTracking()
                .Where(p => names.Contains(p.Name))
                .Select(p => p.Name)
                .ToList();

            foreach (var name in names.Where(n =>
                         !existing.Contains(n, StringComparer.OrdinalIgnoreCase) &&
                         !pending.Contains(n, StringComparer.OrdinalIgnoreCase)))
            {
                Positions.Add(new Position { Name = name });
            }
        }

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

            // ---------- Account statuses (lookup table) ----------
            modelBuilder.Entity<AccountStatus>()
                .HasIndex(s => s.Name)
                .IsUnique();

            modelBuilder.Entity<AccountStatus>().HasData(
                new AccountStatus { Id = AccountStatusIds.Pending, Name = "Pending" },
                new AccountStatus { Id = AccountStatusIds.Approved, Name = "Approved" },
                new AccountStatus { Id = AccountStatusIds.Rejected, Name = "Rejected" });

            modelBuilder.Entity<ApplicationUser>()
                .HasOne(u => u.AccountStatusRef)
                .WithMany()
                .HasForeignKey(u => u.AccountStatusId)
                .OnDelete(DeleteBehavior.Restrict);

            // ---------- Positions (lookup table; Employees.Position → Positions.Name) ----------
            // (Name is the key the FK points to, so it is unique.)
            modelBuilder.Entity<Employee>()
                .HasOne<Position>()
                .WithMany()
                .HasForeignKey(e => e.Position)
                .HasPrincipalKey(p => p.Name)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            // ---------- Civil statuses (lookup table) ----------
            modelBuilder.Entity<CivilStatus>()
                .HasIndex(c => c.Name)
                .IsUnique();

            modelBuilder.Entity<CivilStatus>().HasData(
                CivilStatusIds.All.Select(c => new CivilStatus { Id = c.Id, Name = c.Name }).ToArray());

            modelBuilder.Entity<Employee>()
                .HasOne(e => e.CivilStatus)
                .WithMany()
                .HasForeignKey(e => e.CivilStatusId)
                .OnDelete(DeleteBehavior.SetNull);

            // ---------- Holidays (HR manages them; leave days skip them) ----------
            modelBuilder.Entity<Holiday>()
                .Property(h => h.Date)
                .HasColumnType("date");

            modelBuilder.Entity<Holiday>()
                .HasIndex(h => h.Date)
                .IsUnique();

            // ---------- Supporting documents (one per leave) ----------
            modelBuilder.Entity<LeaveDocument>()
                .HasIndex(d => d.LeaveRequestId)
                .IsUnique();

            modelBuilder.Entity<LeaveDocument>()
                .HasOne(d => d.LeaveRequest)
                .WithMany()
                .HasForeignKey(d => d.LeaveRequestId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<LeaveDocument>()
                .HasOne(d => d.ReceivedBy)
                .WithMany()
                .HasForeignKey(d => d.ReceivedById)
                .OnDelete(DeleteBehavior.SetNull);

            // ---------- Contact messages and replies ----------
            modelBuilder.Entity<ContactMessage>()
                .HasOne(m => m.SenderUser)
                .WithMany()
                .HasForeignKey(m => m.SenderUserId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<ContactMessage>()
                .HasIndex(m => m.SentToRole);

            modelBuilder.Entity<ContactReply>()
                .HasOne(r => r.ContactMessage)
                .WithMany(m => m.Replies)
                .HasForeignKey(r => r.ContactMessageId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ContactReply>()
                .HasOne(r => r.RepliedBy)
                .WithMany()
                .HasForeignKey(r => r.RepliedById)
                .OnDelete(DeleteBehavior.SetNull);

            // ---------- Decision reasons (lookup table) ----------
            modelBuilder.Entity<DecisionReason>()
                .HasIndex(r => r.Name)
                .IsUnique();

            modelBuilder.Entity<DecisionReason>().HasData(
                Employee_Leave_and_Overtime_Management_System.Services.Rules.RequestRules.DecisionReasons
                    .Select((name, i) => new DecisionReason { Id = i + 1, Name = name })
                    .ToArray());

            // ---------- Request history ----------
            modelBuilder.Entity<RequestHistory>()
                .HasIndex(h => new { h.RequestType, h.RequestId });

            modelBuilder.Entity<RequestHistory>()
                .HasOne(h => h.Status)
                .WithMany()
                .HasForeignKey(h => h.StatusId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RequestHistory>()
                .HasOne(h => h.ActedBy)
                .WithMany()
                .HasForeignKey(h => h.ActedById)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<RequestHistory>()
                .HasOne(h => h.Reason)
                .WithMany()
                .HasForeignKey(h => h.ReasonId)
                .OnDelete(DeleteBehavior.SetNull);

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

            // Login columns Shyft doesn't use (no email confirmation, no text
            // verification, no two-factor). Ignored here, so user_account has no columns for them.
            modelBuilder.Entity<ApplicationUser>(b =>
            {
                b.Ignore(u => u.EmailConfirmed);
                b.Ignore(u => u.PhoneNumberConfirmed);
                b.Ignore(u => u.TwoFactorEnabled);
                // One System Administrator, so no two-editor overwrite check is kept.
                b.Ignore(u => u.ConcurrencyStamp);
            });
            modelBuilder.Entity<IdentityRole>().Ignore(r => r.ConcurrencyStamp);

            // These times keep the date, hour and minute only (seconds are saved as :00).
            // Steps from the same minute are put in order by their id.
            var toMinute = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
                v => new DateTime(v.Year, v.Month, v.Day, v.Hour, v.Minute, 0, v.Kind),
                v => v);
            modelBuilder.Entity<ActivityLog>().Property(l => l.CreatedAt).HasColumnType("datetime").HasConversion(toMinute);   // LOG_DATE
            modelBuilder.Entity<RequestHistory>().Property(h => h.ActedAt).HasColumnType("datetime").HasConversion(toMinute);  // HIST_DATE
            modelBuilder.Entity<ContactMessage>().Property(m => m.SentAt).HasColumnType("datetime").HasConversion(toMinute);   // MSG_SENT_AT
            modelBuilder.Entity<ContactReply>().Property(r => r.RepliedAt).HasColumnType("datetime").HasConversion(toMinute);  // REPLY_DATE
            modelBuilder.Entity<LeaveDocument>(b =>
            {
                b.Property(d => d.SubmittedAt).HasColumnType("datetime").HasConversion(toMinute);   // DOC_SUBMITTED_AT
                b.Property(d => d.ReceivedAt).HasColumnType("datetime").HasConversion(toMinute);    // DOC_RECEIVED_AT (null stays null)
            });

            // Date-only columns (no time part): MySQL "date" instead of "datetime".
            modelBuilder.Entity<ApplicationUser>().Property(u => u.DateRegistered).HasColumnType("date");
            modelBuilder.Entity<Employee>().Property(e => e.HireDate).HasColumnType("date");
            modelBuilder.Entity<LeaveRequest>(b =>
            {
                b.Property(r => r.StartDate).HasColumnType("date");
                b.Property(r => r.EndDate).HasColumnType("date");
                b.Property(r => r.DateFiled).HasColumnType("date");
            });

            // Table and column names follow the ERD (Data/ErdNames.cs).
            // Keep this last so it wins over any ToTable above.
            ErdNames.Apply(modelBuilder);
        }
    }
}
