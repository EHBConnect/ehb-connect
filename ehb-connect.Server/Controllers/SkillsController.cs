using ehb_connect.Server.Data;
using ehb_connect.Server.DTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]

    // Deze controller dient uitsluitend voor het ophalen en zoeken van beschikbare skills uit de huidige Skills-tabel.
    public class SkillsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public SkillsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: api/skills
        // GET: api/skills/search?q=python
        //Ik gebruik ook bewust de URL /api/skills/search?q=python, omdat de bestaande ESCO-controller dezelfde zoek-URL gebruikt. Daardoor kan een toekomstige aanpassing aan ESCO eenvoudiger verlopen.
        // Voor compatibiliteit met ESCO:  frontend laten zoeken vanaf twee ingevoerde tekens en de koppeling laten afhangen van skillId en name.

        
        [HttpGet]
        [HttpGet("search")]
        public async Task<IActionResult> GetSkills(
            [FromQuery, StringLength(100)] string? q = null,
            [FromQuery, Range(1, 20)] int take = 10)
        {
            var query = _context.Skills.AsQueryable();
            //op die manier kan zoekopdracht verder worden opgebouwd

            // Filter skills op naam
            if (!string.IsNullOrWhiteSpace(q))
            {
                var searchTerm = q.Trim();

                query = query.Where(s =>
                    s.Name.Contains(searchTerm));
            }

            var skills = await query
                .OrderBy(s => s.Name)
                .ThenBy(s => s.SkillId)
                .Take(take)
                // take beperkt het aantal resultaten
                .Select(s => new SkillResponseDto
                {
                    SkillId = s.SkillId,
                    Name = s.Name,
                    Category = s.Category
                })
                .ToListAsync();

            return Ok(skills);
            // resultaten terugsturen naar Angular
        }
    }
}