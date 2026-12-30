using ehb_connect.Server.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace ehb_connect.Server.Authorization
{
    /// <summary>The signed-in user must be an admin.</summary>
    public sealed class AdminRequirement : IAuthorizationRequirement
    {
    }

    /// <summary>
    /// Checks <see cref="AdminRequirement"/> against the database, the same source of truth as
    /// UserController: <see cref="User.Role"/> is a column, not a claim in the cookie, so an admin
    /// whose role is taken away loses access on their next request (R05). A lockout isn't checked: it only
    /// means failed logins, so anyone could block an admin by guessing passwords (design decision 15).
    /// </summary>
    public sealed class AdminRequirementHandler : AuthorizationHandler<AdminRequirement>
    {
        private readonly UserManager<User> _userManager;

        public AdminRequirementHandler(UserManager<User> userManager)
        {
            _userManager = userManager;
        }

        protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRequirement requirement)
        {
            // User id from the validated cookie (dev rule 2); null for an anonymous or unknown user.
            var user = await _userManager.GetUserAsync(context.User);
            if (user is null || user.Role != Roles.Admin)
            {
                return;
            }

            context.Succeed(requirement);
        }
    }
}
