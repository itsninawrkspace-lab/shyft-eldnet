using System.Security.Claims;
using Employee_Leave_and_Overtime_Management_System.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Employee_Leave_and_Overtime_Management_System.Services
{
    // Builds the signed-in user's identity (id, name, email, security stamp,
    // roles) WITHOUT reading the AspNetUserClaims / AspNetRoleClaims tables,
    // which Shyft doesn't have. Registered in Program.cs.
    public class ShyftClaimsPrincipalFactory : UserClaimsPrincipalFactory<ApplicationUser>
    {
        public ShyftClaimsPrincipalFactory(
            UserManager<ApplicationUser> userManager,
            IOptions<IdentityOptions> options)
            : base(userManager, options)
        {
        }

        protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
        {
            var types = Options.ClaimsIdentity;
            var id = new ClaimsIdentity(IdentityConstants.ApplicationScheme, types.UserNameClaimType, types.RoleClaimType);

            id.AddClaim(new Claim(types.UserIdClaimType, await UserManager.GetUserIdAsync(user)));
            id.AddClaim(new Claim(types.UserNameClaimType, await UserManager.GetUserNameAsync(user) ?? ""));

            var email = await UserManager.GetEmailAsync(user);
            if (!string.IsNullOrEmpty(email))
                id.AddClaim(new Claim(types.EmailClaimType, email));

            if (UserManager.SupportsUserSecurityStamp)
                id.AddClaim(new Claim(types.SecurityStampClaimType, await UserManager.GetSecurityStampAsync(user)));

            foreach (var role in await UserManager.GetRolesAsync(user))
                id.AddClaim(new Claim(types.RoleClaimType, role));

            return id;
        }
    }
}
