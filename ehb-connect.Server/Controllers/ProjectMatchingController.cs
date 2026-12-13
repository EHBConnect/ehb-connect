using ehb_connect.Server.Authorization;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Models;
using ehb_connect.Server.Skills;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ehb_connect.Server.Controllers
{
    [Route("api/projects/{projectId:int}")]
    [ApiController]
    [Authorize]
    public class ProjectMatchingController : ControllerBase
    {
        private readonly ProjectMatchingService _matching;
        private readonly UserManager<User> _userManager;
        private readonly IAuthorizationService _authorization;

        public ProjectMatchingController(
            ProjectMatchingService matching,
            UserManager<User> userManager,
            IAuthorizationService authorization)
        {
            _matching = matching;
            _userManager = userManager;
            _authorization = authorization;
        }

        // Your own score for a project: any logged-in user, always about themselves.
        // The user id comes from the session, never from the request (ASVS 8.2.2, dev rule 2).

        [HttpGet("match")]
        public async Task<IActionResult> GetMyMatch(int projectId, CancellationToken cancellationToken)
        {
            var userId = _userManager.GetUserId(User);
            if (userId is null)
            {
                return Unauthorized();
            }

            var project = await _matching.GetProjectAsync(projectId, userId, cancellationToken);
            if (project is null)
            {
                return NotFound(new { message = "Project not found" });
            }

            var match = await _matching.MatchSelfAsync(projectId, userId, cancellationToken);
            return match is null ? NotFound(new { message = "User not found" }) : Ok(match);
        }

        // Students ranked for a project: the project's owner(s) and admins only (ASVS 8.2.2, R04, R10).
        // Hidden profiles and deactivated accounts never appear (SAT 3); the owner and members are left out.
        // Public profile fields only, no e-mail (R10, SAT 5); max 50 per call (R15).

        [HttpGet("candidates")]
        public async Task<IActionResult> GetCandidates(
            int projectId, [FromQuery] CandidateQuery query, CancellationToken cancellationToken)
        {
            var (project, denied) = await AuthorizeOwnerOrAdminAsync(projectId, cancellationToken);
            if (project is null)
            {
                return denied!;
            }

            return Ok(await _matching.RankCandidatesAsync(project, query.Take, cancellationToken));
        }

        // One student against one project, for the project's owner(s) and admins.
        // A hidden, deactivated or non-student profile answers exactly like a user that doesn't exist (SAT 3).

        [HttpGet("candidates/{userId}")]
        public async Task<IActionResult> GetCandidate(int projectId, string userId, CancellationToken cancellationToken)
        {
            var (project, denied) = await AuthorizeOwnerOrAdminAsync(projectId, cancellationToken);
            if (project is null)
            {
                return denied!;
            }

            var match = await _matching.MatchCandidateAsync(projectId, userId, cancellationToken);
            return match is null ? NotFound(new { message = "Student not found" }) : Ok(match);
        }

        private async Task<(ProjectAccessInfo? Project, IActionResult? Denied)> AuthorizeOwnerOrAdminAsync(
            int projectId, CancellationToken cancellationToken)
        {
            var userId = _userManager.GetUserId(User);
            if (userId is null)
            {
                return (null, Unauthorized());
            }

            var project = await _matching.GetProjectAsync(projectId, userId, cancellationToken);
            if (project is null)
            {
                return (null, NotFound(new { message = "Project not found" }));
            }

            if (project.CallerIsOwner || (await _authorization.AuthorizeAsync(User, Policies.Admin)).Succeeded)
            {
                return (project, null);
            }

            // SAT 1 pattern: another user's project answers 403
            return (null, Forbid());
        }
    }
}
