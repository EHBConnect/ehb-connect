using ehb_connect.Server.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace ehb_connect.Server.Authorization
{
    /// <summary>The signed-in user must be an admin with an active account.</summary>
    public sealed class AdminRequirement : IAuthorizationRequirement
    {
    }

    /// <summary>
    /// Checks <see cref="AdminRequirement"/> against the database, the same source of truth as
    /// UserController: <see cref="User.Role"/> is a column, not a claim in the cookie, so an admin
    /// whose role is taken away loses access on their next request (R05).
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

            // Deactivating an account locks it out (UserController.DeactivateUser), but its cookie keeps
            // working until it expires (ASVS 7.4.2 is not met yet). So a locked-out admin is refused here.
            if (await _userManager.IsLockedOutAsync(user))
            {
                return;
            }

            context.Succeed(requirement);
        }
    }
}
