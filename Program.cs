
using Employee_Leave_and_Overtime_Management_System.Models;
using EmploymentLeaveAndOvertimeManagement.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ADD MVC SERVICES
builder.Services.AddControllersWithViews();

// MYSQL DATABASE CONNECTION
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "The DefaultConnection connection string is missing.");
}

// FRONT-END PREVIEW: when true (see appsettings.Development.json) the app
// never connects to MySQL. Pages are shown with sample data at /Preview.
var frontEndPreview = builder.Configuration.GetValue<bool>("FrontEndPreview");

builder.Services.AddDbContext<EmploymentLeaveAndOvertimeManagementDbContext>(
    options =>
        options.UseMySql(
            connectionString,
            // AutoDetect opens a connection, so preview mode names a version instead.
            frontEndPreview
                ? new MySqlServerVersion(new Version(8, 0, 36))
                : ServerVersion.AutoDetect(connectionString)
        )
);

// ASP.NET CORE IDENTITY AND ROLE CONFIGURATION
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    // PASSWORD REQUIREMENTS
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = false;

    // ACCOUNT LOCKOUT
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan =
        TimeSpan.FromMinutes(15);
})
.AddEntityFrameworkStores<EmploymentLeaveAndOvertimeManagementDbContext>()
.AddDefaultTokenProviders();

// SESSION (SRS AUTH-11): signed out after 30 minutes without activity.
// Every page opened restarts the 30 minutes (sliding expiration), and the
// user is sent back to the login page when it runs out.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.SlidingExpiration = true;
    options.LoginPath = "/Account/Login";
});

// Sign-in identity without the claims tables (Shyft doesn't have them).
builder.Services.AddScoped<
    IUserClaimsPrincipalFactory<ApplicationUser>,
    Employee_Leave_and_Overtime_Management_System.Services.ShyftClaimsPrincipalFactory>();

var app = builder.Build();

// INITIALIZE SYSTEM ROLES AND FIRST ADMINISTRATOR (skipped in preview mode)
if (!frontEndPreview)
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;

    var dbContext = services.GetRequiredService<
        EmploymentLeaveAndOvertimeManagementDbContext>();

    Console.WriteLine(
        $"CONNECTED DATABASE: {dbContext.Database.GetDbConnection().Database}");

    // APPLY NEW MIGRATIONS AUTOMATICALLY
    // After a "git pull" that adds a migration, the tables are updated here,
    // so there's no need to run "dotnet ef database update" by hand.
    var pending = (await dbContext.Database.GetPendingMigrationsAsync()).ToList();
    if (pending.Count > 0)
    {
        Console.WriteLine($"UPDATING DATABASE: {string.Join(", ", pending)}");
        await dbContext.Database.MigrateAsync();
    }

    var roleManager =
        services.GetRequiredService<RoleManager<IdentityRole>>();

    var userManager =
        services.GetRequiredService<UserManager<ApplicationUser>>();

    // CREATE THE FOUR SYSTEM ROLES IF THEY DO NOT EXIST
    string[] roles =
    {
        "Admin",
        "HR",
        "DepartmentHead",
        "Employee"
    };

    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
        {
            var roleResult = await roleManager.CreateAsync(
                new IdentityRole(role));

            if (!roleResult.Succeeded)
            {
                throw new Exception(
                    $"Failed to create role {role}: " +
                    string.Join(
                        ", ",
                        roleResult.Errors.Select(e => e.Description)));
            }
        }
    }

    // ADD THE DEFAULT LEAVE TYPES THAT ARE MISSING
    var defaultLeaveTypes = new[]
    {
        new LeaveType { LeaveName = "Vacation Leave", Description = "Planned time off.", DefaultDays = 15 },
        new LeaveType { LeaveName = "Sick Leave", Description = "Illness or medical appointments.", DefaultDays = 15, DocumentAfterDays = 3, DocumentName = "Medical certificate" },
        new LeaveType { LeaveName = "Emergency Leave", Description = "Urgent personal or family matters.", DefaultDays = 3 },
        new LeaveType { LeaveName = "Maternity Leave", Description = "Childbirth or pregnancy (RA 11210: 105 days).", DefaultDays = 105, EligibleSex = Sexes.Female, DocumentAfterDays = 1, DocumentName = "Medical certificate" },
        new LeaveType { LeaveName = "Paternity Leave", Description = "For married fathers when their wife gives birth (RA 8187: 7 days).", DefaultDays = 7, EligibleSex = Sexes.Male, MarriedOnly = true, DocumentAfterDays = 1, DocumentName = "Child's birth certificate" },
        new LeaveType { LeaveName = "Solo Parent Leave", Description = "Parental leave for solo parents (RA 8972 as amended: 7 days).", DefaultDays = 7, SoloParentOnly = true },
        new LeaveType { LeaveName = "Service Incentive Leave", Description = "Yearly leave after one year of service (Labor Code: 5 days).", DefaultDays = 5 }
    };

    foreach (var type in defaultLeaveTypes)
    {
        if (!await dbContext.LeaveTypes.AnyAsync(t => t.LeaveName == type.LeaveName))
            dbContext.LeaveTypes.Add(type);
    }
    await dbContext.SaveChangesAsync();

    // FIND THE INITIAL ADMINISTRATOR
    var adminEmail = "ma.ninachristinebentor06@gmail.com";

    var adminUser =
        await userManager.FindByEmailAsync(adminEmail);

    if (adminUser != null)
    {
        // ASSIGN INITIAL ADMIN ID IF EMPTY
        if (string.IsNullOrWhiteSpace(adminUser.EmployeeNumber))
        {
            var idAlreadyUsed = await userManager.Users.AnyAsync(
                u => u.EmployeeNumber == "ADM-0001"
                     && u.Id != adminUser.Id);

            if (idAlreadyUsed)
            {
                throw new Exception(
                    "ADM-0001 is already assigned to another account.");
            }

            adminUser.EmployeeNumber = "ADM-0001";
        }

        adminUser.IsActive = true;
        adminUser.AccountStatus = "Approved";

        var updateResult =
            await userManager.UpdateAsync(adminUser);

        if (!updateResult.Succeeded)
        {
            throw new Exception(
                "Failed to update administrator: " +
                string.Join(
                    ", ",
                    updateResult.Errors.Select(e => e.Description)));
        }

        // ASSIGN ADMIN ROLE IF NOT ALREADY ASSIGNED
        if (!await userManager.IsInRoleAsync(adminUser, "Admin"))
        {
            var roleResult =
                await userManager.AddToRoleAsync(adminUser, "Admin");

            if (!roleResult.Succeeded)
            {
                throw new Exception(
                    "Failed to assign Admin role: " +
                    string.Join(
                        ", ",
                        roleResult.Errors.Select(e => e.Description)));
            }
        }
    }
    else
    {
        app.Logger.LogWarning(
            "Initial administrator account was not found: {Email}",
            adminEmail);
    }
}

// CONFIGURE HTTP REQUEST PIPELINE
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// PREVIEW MODE: links to the real pages (which need a login and the
// database) are sent to the same pages in the preview instead.
if (frontEndPreview)
{
    app.Use(async (context, next) =>
    {
        var path = (context.Request.Path.Value ?? "").TrimEnd('/').ToLowerInvariant();
        string? target = path switch
        {
            "/dashboard" or "/dashboard/index" => "/Preview/Dashboard",
            "/leaverequest" or "/leaverequest/index" => "/Preview/Index",
            "/leaverequest/create" => "/Preview/Create",
            "/account/login" => "/Preview/Login",
            "/account/register" => "/Preview/Register",
            _ => null
        };

        if (target != null && HttpMethods.IsGet(context.Request.Method))
        {
            context.Response.Redirect(target);
            return;
        }

        await next();
    });
}

app.UseRouting();

app.UseAuthentication();

// FIRST LOGIN: until a new account replaces the default password, every page
// (except the set-password page, logging out and files like CSS) goes to
// /Account/FirstPassword. The flag is the "DefaultPassword" row in UserPreferences.
if (!frontEndPreview)
{
    app.Use(async (context, next) =>
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var path = (context.Request.Path.Value ?? "").ToLowerInvariant();
            var allowed = path.StartsWith("/account/firstpassword") ||
                          path.StartsWith("/account/logout") ||
                          path.StartsWith("/account/login") ||
                          path.StartsWith("/me/about") ||
                          Path.HasExtension(path);

            var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

            if (!allowed && userId != null)
            {
                var db = context.RequestServices.GetRequiredService<EmploymentLeaveAndOvertimeManagementDbContext>();

                if (await db.UserPreferences.AnyAsync(p =>
                        p.UserId == userId && p.Name == UserPreference.DefaultPassword))
                {
                    context.Response.Redirect("/Account/FirstPassword");
                    return;
                }
            }
        }

        await next();
    });
}

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: frontEndPreview
        ? "{controller=Preview}/{action=Dashboard}/{id?}"
        : "{controller=Account}/{action=Login}/{id?}")
    .WithStaticAssets();

app.Run();
