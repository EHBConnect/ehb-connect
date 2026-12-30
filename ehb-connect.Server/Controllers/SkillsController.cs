using ehb_connect.Server.DTO;
using ehb_connect.Server.Skills;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ehb_connect.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class SkillsController : ControllerBase
    {
        private readonly SkillSearchService _search;

        public SkillsController(SkillSearchService search)
        {
            _search = search;
        }

        // Skill autocomplete: any logged-in user.
        // Only skills users may pick: enabled AND active, never groups. Max 20 results (R10, R15).
        // Input validated on the server and used only as an escaped, parameterized LIKE (ASVS 1.2.4, R06, SAT 12).

        [HttpGet("search")]
        public async Task<IActionResult> Search([FromQuery] SkillSearchQuery query, CancellationToken cancellationToken)
        {
            var term = query.Q.Trim();
            if (term.Length < SkillSearchService.MinTermLength)
            {
                ModelState.AddModelError(nameof(SkillSearchQuery.Q),
                    $"The search text must be at least {SkillSearchService.MinTermLength} characters.");
                return ValidationProblem(ModelState);
            }

            return Ok(await _search.SearchAsync(term, query.Take, cancellationToken));
        }
    }
}
