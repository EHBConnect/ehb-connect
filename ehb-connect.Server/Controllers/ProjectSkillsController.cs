
using ehb_connect.Server.Data;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Models;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace ehb_connect.Server.Controllers
{
    [Route("api/projects/{projectId:int}/skills")]
    [ApiController]
    [Authorize]
    public class ProjectSkillsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
     

        public ProjectSkillsController(
            ApplicationDbContext context)
        {
            _context = context;
        }
        // ID van de ingelogde gebruiker ophalen. Hiermee halen we het ID van de ingelogde gebruiker op uit de sessie, zonder dat de frontend zelf een gebruikers-ID moet doorgeven.
        private string? GetCurrentUserId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier);


        // Controleren of de ingelogde gebruiker eigenaar is van het project
        private async Task<IActionResult?> CheckProjectEditAccess(
            int projectId)
        {
            var currentUserId = GetCurrentUserId();

            if (currentUserId == null)
                return Unauthorized();

            var project = await _context.Projects
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.ProjectId == projectId);

            if (project == null)
                return NotFound(new
                {
                    message = "Project not found."
                });

            if (project.OwnerId != currentUserId)
                return Forbid();

            return null;
        }

        // GET: api/projects/1/skills
        // Alle gekoppelde skills van een project ophalen
        [HttpGet]
        public async Task<IActionResult> GetProjectSkills(int projectId)
        {
            var projectExists = await _context.Projects
                .AnyAsync(p => p.ProjectId == projectId);

            if (!projectExists)
                return NotFound(new
                {
                    message = "Project not found."
                });

            var skills = await _context.ProjectSkills
                .AsNoTracking()
                .Where(ps => ps.ProjectId == projectId)
                .OrderBy(ps => ps.Skill.Name)
                .Select(ps => new ProjectSkillResponseDto
                {
                    ProjectId = ps.ProjectId,
                    SkillId = ps.SkillId,
                    Name = ps.Skill.Name,
                    NameNl = ps.Skill.NameNl,
                    IsRequired = ps.IsRequired,
                    MinLevel = ps.MinLevel,
                    Weight = ps.Weight
                })
                .ToListAsync();

            return Ok(skills);
        }

        // POST: api/projects/1/skills
        // Een skill aan een project koppelen
        [HttpPost]
        public async Task<IActionResult> AddSkill(
            int projectId,
            [FromBody] CreateProjectSkillDto dto)
        {
            var accessDenied = await CheckProjectEditAccess(projectId);

            if (accessDenied != null)
                return accessDenied;

            // Controleren of de skill selecteerbaar is
            var skill = await _context.Skills
                .AsNoTracking()
                .FirstOrDefaultAsync(s =>
                    s.SkillId == dto.SkillId &&
                    s.IsActive &&
                    s.IsEnabled &&
                    s.Kind == SkillKind.Skill);

            if (skill == null)
                return NotFound(new
                {
                    message = "Selectable skill not found."
                });

            // Controleren of de skill al gekoppeld is
            var alreadyExists = await _context.ProjectSkills
                .AnyAsync(ps =>
                    ps.ProjectId == projectId &&
                    ps.SkillId == dto.SkillId);

            if (alreadyExists)
                return Conflict(new
                {
                    message = "This skill already exists on this project."
                });

            var projectSkill = new ProjectSkill
            {
                ProjectId = projectId,
                SkillId = dto.SkillId,
                IsRequired = dto.IsRequired,
                MinLevel = dto.MinLevel,
                Weight = dto.Weight
            };

            _context.ProjectSkills.Add(projectSkill);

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
                    message = "This skill already exists on this project."
                });
            }

            return Ok(new ProjectSkillResponseDto
            {
                ProjectId = projectId,
                SkillId = skill.SkillId,
                Name = skill.Name,
                NameNl = skill.NameNl,
                IsRequired = projectSkill.IsRequired,
                MinLevel = projectSkill.MinLevel,
                Weight = projectSkill.Weight
            });
        }

        // PUT: api/projects/1/skills/5
        // De vereisten van een gekoppelde skill aanpassen
        [HttpPut("{skillId:int}")]
        public async Task<IActionResult> UpdateSkill(
            int projectId,
            int skillId,
            [FromBody] UpdateProjectSkillDto dto)
        {
            var accessDenied = await CheckProjectEditAccess(projectId);

            if (accessDenied != null)
                return accessDenied;

            var projectSkill = await _context.ProjectSkills
                .FirstOrDefaultAsync(ps =>
                    ps.ProjectId == projectId &&
                    ps.SkillId == skillId);

            if (projectSkill == null)
                return NotFound(new
                {
                    message = "Project skill not found."
                });

            projectSkill.IsRequired = dto.IsRequired;
            projectSkill.MinLevel = dto.MinLevel;
            projectSkill.Weight = dto.Weight;

            await _context.SaveChangesAsync();

            return NoContent();
        }

        // DELETE: api/projects/1/skills/5
        // Een gekoppelde skill verwijderen
        [HttpDelete("{skillId:int}")]
        public async Task<IActionResult> DeleteSkill(
            int projectId,
            int skillId)
        {
            var accessDenied = await CheckProjectEditAccess(projectId);

            if (accessDenied != null)
                return accessDenied;

            var projectSkill = await _context.ProjectSkills
                .FirstOrDefaultAsync(ps =>
                    ps.ProjectId == projectId &&
                    ps.SkillId == skillId);

            if (projectSkill == null)
                return NotFound(new
                {
                    message = "Project skill not found."
                });

            _context.ProjectSkills.Remove(projectSkill);

            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}
