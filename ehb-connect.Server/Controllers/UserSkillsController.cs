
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
    // nagaan of gebruiker is ingelogd
    public class UserSkillsController : ControllerBase
    //Deze controller zorgt ervoor dat gebruikers hun eigen competenties kunnen beheren.
    {
        private readonly ApplicationDbContext _context;

        public UserSkillsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Helper voor ophalen authenticated user's ID
        // nagaan of gebruiker is ingelogd
        private string? GetCurrentUserId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier);

        // GET: api/userskills
        // Ophalen van alle skills van de huidige gebruiker 
        [HttpGet]
        public async Task<IActionResult> GetMySkills()
        {
            var currentUserId = GetCurrentUserId();

            if (currentUserId == null)
                return Unauthorized();

            var skills = await _context.UserSkills
                .Where(us => us.UserId == currentUserId)
                .OrderBy(us => us.Skill.Name)
                .Select(us => new UserSkillResponseDto
                {
                    SkillId = us.SkillId,
                    Name = us.Skill.Name,
                    Level = us.Level
                })
                .ToListAsync();

            return Ok(skills);
        }

        // POST: api/userskills
        // Voegt skill toe aan user profile 
        [HttpPost]
        public async Task<IActionResult> AddSkill(
            [FromBody] CreateUserSkillDto dto)
        {
            var currentUserId = GetCurrentUserId();

            if (currentUserId == null)
                return Unauthorized();

            // Nagaan of skill al bestaat 
            var skill = await _context.Skills
                .FindAsync(dto.SkillId);

            if (skill == null)
            {
                return NotFound(new
                {
                    message = "Skill not found."
                });
            }

            // Nagaan of user skill al heeft  
            var alreadyExists = await _context.UserSkills
                .AnyAsync(us =>
                    us.UserId == currentUserId &&
                    us.SkillId == dto.SkillId);

            if (alreadyExists)
            {
                return Conflict(new
                {
                    message = "You already have this skill."
                });
            }

            // Creeert persoonlijke skill
            var userSkill = new UserSkill
            {
                UserId = currentUserId,
                SkillId = dto.SkillId,
                Level = dto.Level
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
                    message = "You already have this skill."
                });
            }

            return Ok(new UserSkillResponseDto
            {
                SkillId = skill.SkillId,
                Name = skill.Name,
                Level = userSkill.Level
            });
        }

        // PUT: api/userskills/5
        // updaten van niveau van skill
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
                    us.SkillId == skillId);

            if (userSkill == null)
                return NotFound();

            // Updaten skill level
            userSkill.Level = dto.Level;

            await _context.SaveChangesAsync();

            return NoContent();
        }

        // DELETE: api/userskills/5
        // Verwijderen persoonlijke skill
        [HttpDelete("{skillId:int}")]
        public async Task<IActionResult> DeleteSkill(int skillId)
        {
            var currentUserId = GetCurrentUserId();

            if (currentUserId == null)
                return Unauthorized();

            var userSkill = await _context.UserSkills
                .FirstOrDefaultAsync(us =>
                    us.UserId == currentUserId &&
                    us.SkillId == skillId);

            if (userSkill == null)
                return NotFound();

            _context.UserSkills.Remove(userSkill);

            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}

