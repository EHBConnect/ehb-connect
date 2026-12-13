using ehb_connect.Server.Authorization;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Models;
using ehb_connect.Server.Skills;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ehb_connect.Server.Controllers
{
    // Skill curation: admins only, for every action (Admin policy, ASVS 8.2.1, R05).
    // Changes only via PUT (ASVS 3.5.3, dev rule 11). Not yet protected by an antiforgery token:
    // that's the antiforgery card from decision 0001 (R08), which covers every state-changing endpoint.

    [Route("api/admin/skills")]
    [ApiController]
    [Authorize(Policy = Policies.Admin)]
    public class AdminSkillsController : ControllerBase
    {
        private readonly SkillCurationService _curation;
        private readonly UserManager<User> _userManager;
        private readonly ILogger<AdminSkillsController> _logger;

        public AdminSkillsController(
            SkillCurationService curation,
            UserManager<User> userManager,
            ILogger<AdminSkillsController> logger)
        {
            _curation = curation;
            _userManager = userManager;
            _logger = logger;
        }

        // Enable or disable skills by id. Groups are ignored; unknown ids are counted, not an error.

        [HttpPut("enabled")]
        public async Task<IActionResult> SetEnabled([FromBody] SetSkillsEnabledDto request, CancellationToken cancellationToken)
        {
            var isEnabled = request.IsEnabled!.Value;
            var result = await _curation.SetEnabledAsync(request.SkillIds, isEnabled, cancellationToken);

            // R17: who changed what. User id only, no e-mail.
            _logger.LogInformation(
                "Skill curation by user {UserId}: IsEnabled={IsEnabled}, {Updated} updated of {Requested} requested",
                _userManager.GetUserId(User), isEnabled, result.Updated, result.Requested);

            return Ok(result);
        }

        // Enable or disable every skill in an ESCO collection, e.g. "Digital".

        [HttpPut("collections/enabled")]
        public async Task<IActionResult> SetCollectionEnabled(
            [FromBody] SetCollectionEnabledDto request, CancellationToken cancellationToken)
        {
            var isEnabled = request.IsEnabled!.Value;
            var result = await _curation.SetCollectionEnabledAsync(request.Collection, isEnabled, cancellationToken);
            if (result is null)
            {
                return NotFound(new { message = "Collection not found" });
            }

            // The collection name is logged only after it matched an existing collection.
            _logger.LogInformation(
                "Skill curation by user {UserId}: collection {Collection} IsEnabled={IsEnabled}, {Updated} updated of {Requested}",
                _userManager.GetUserId(User), request.Collection, isEnabled, result.Updated, result.Requested);

            return Ok(result);
        }
    }
}
