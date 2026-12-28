
using System.Security.Claims;
using ehb_connect.Server.Data;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace ehb_connect.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class UserSkillsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public UserSkillsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // ID van de ingelogde gebruiker ophalen
        private string? GetCurrentUserId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier);

        // GET: api/userskills
        // Ophalen van persoonlijke, bevestigde Offered-skills
        [HttpGet]
        public async Task<IActionResult> GetMySkills()
        {
            var currentUserId = GetCurrentUserId();

            if (currentUserId == null)
                return Unauthorized();

            var skills = await _context.UserSkills
                .AsNoTracking()
                .Where(us =>
                    us.UserId == currentUserId &&
                    us.Intent == SkillIntent.Offered &&
                    us.IsConfirmed)
                .OrderBy(us => us.Skill.Name)
                .Select(us => new UserSkillResponseDto
                {
                    SkillId = us.SkillId,
                    Name = us.Skill.Name,
                    NameNl = us.Skill.NameNl,
                    Level = us.Level
                })
                .ToListAsync();

            return Ok(skills);
        }

        // POST: api/userskills
        // Persoonlijke skill toevoegen
        [HttpPost]
        public async Task<IActionResult> AddSkill(
            [FromBody] CreateUserSkillDto dto)
        {
            var currentUserId = GetCurrentUserId();

            if (currentUserId == null)
                return Unauthorized();

            // Controleren of de skill selecteerbaar is
            var skill = await _context.Skills
                .AsNoTracking()
                .FirstOrDefaultAsync(s =>
                    s.SkillId == dto.SkillId &&
                    s.IsActive &&
                    s.IsEnabled &&
                    s.Kind == SkillKind.Skill);

            if (skill == null)
            {
                return NotFound(new
                {
                    message = "Selectable skill not found."
                });
            }

            // Controleren op dubbele persoonlijke skills
            var alreadyExists = await _context.UserSkills
                .AnyAsync(us =>
                    us.UserId == currentUserId &&
                    us.SkillId == dto.SkillId);

            if (alreadyExists)
            {
                return Conflict(new
                {
                    message = "This skill already exists on your profile."
                });
            }

            // Zelf aangegeven en bevestigde skill
            var userSkill = new UserSkill
            {
                UserId = currentUserId,
                SkillId = dto.SkillId,
                Level = dto.Level,
                Intent = SkillIntent.Offered,
                Source = UserSkillSource.SelfDeclared,
                IsConfirmed = true
            };

            _context.UserSkills.Add(userSkill);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when
                (ex.InnerException is SqlException
                { Number: 2601 or 2627 })
            {
                return Conflict(new
                {
                    message = "This skill already exists on your profile."
                });
            }

            return Ok(new UserSkillResponseDto
            {
                SkillId = skill.SkillId,
                Name = skill.Name,
                NameNl = skill.NameNl,
                Level = userSkill.Level
            });
        }

        // PUT: api/userskills/5
        // Niveau van een persoonlijke skill aanpassen
        [HttpPut("{skillId:int}")]
        public async Task<IActionResult> UpdateSkill(
            int skillId,
            [FromBody] UpdateUserSkillDto dto)
        {
            var currentUserId = GetCurrentUserId();

            if (currentUserId == null)
                return Unauthorized();

            var userSkill = await _context.UserSkills
                .FirstOrDefaultAsync(us =>
                    us.UserId == currentUserId &&
                    us.SkillId == skillId &&
                    us.Intent == SkillIntent.Offered &&
                    us.IsConfirmed);

            if (userSkill == null)
                return NotFound();

            userSkill.Level = dto.Level;

            await _context.SaveChangesAsync();

            return NoContent();
        }

        // DELETE: api/userskills/5
        // Persoonlijke skill verwijderen
        [HttpDelete("{skillId:int}")]
        public async Task<IActionResult> DeleteSkill(int skillId)
        {
            var currentUserId = GetCurrentUserId();

            if (currentUserId == null)
                return Unauthorized();

            var userSkill = await _context.UserSkills
                .FirstOrDefaultAsync(us =>
                    us.UserId == currentUserId &&
                    us.SkillId == skillId &&
                    us.Intent == SkillIntent.Offered &&
                    us.IsConfirmed);

            if (userSkill == null)
                return NotFound();

            _context.UserSkills.Remove(userSkill);

            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}
