using ehb_connect.Server.Data;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ehb_connect.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ProjectController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<User> _userManager;

        public ProjectController(ApplicationDbContext context, UserManager<User> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: api/project (Get all projects)
        [HttpGet]
        public async Task<IActionResult> GetProjects()
        {
            var projects = await _context.Projects
                .Include(p => p.Owner)
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new ProjectDto
                {
                    ProjectId = p.ProjectId,
                    Title = p.Title,
                    Description = p.Description,
                    Status = p.Status,
                    CreatedAt = p.CreatedAt,
                    OwnerId = p.OwnerId,
                    OwnerName = p.Owner != null ? $"{p.Owner.FirstName} {p.Owner.LastName}" : "Unknown"
                })
                .ToListAsync();

            return Ok(projects);
        }

        // GET: api/project/1 (Get project by ID)
        [HttpGet("{id}")]
        public async Task<IActionResult> GetProjectById(int id)
        {
            var project = await _context.Projects
                .Include(p => p.Owner)
                .FirstOrDefaultAsync(p => p.ProjectId == id);

            if (project == null)
                return NotFound(new { message = "Project not found." });

            return Ok(new ProjectDto
            {
                ProjectId = project.ProjectId,
                Title = project.Title,
                Description = project.Description,
                Status = project.Status,
                CreatedAt = project.CreatedAt,
                OwnerId = project.OwnerId,
                OwnerName = project.Owner != null ? $"{project.Owner.FirstName} {project.Owner.LastName}" : "Unknown"
            });
        }

        // POST: api/project (Create a new project)
        [HttpPost]
        public async Task<IActionResult> CreateProject([FromBody] CreateProjectDto dto)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Unauthorized();

            var project = new Project
            {
                Title = dto.Title,
                Description = dto.Description,
                OwnerId = user.Id,
                CreatedAt = DateTime.UtcNow,
                Status = ProjectStatus.Open
            };

            _context.Projects.Add(project);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Project created successfully.", projectId = project.ProjectId });
        }

        // PUT: api/project/1 (Update a project)
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateProject(int id, [FromBody] UpdateProjectDto dto)
        {
            var project = await _context.Projects.FindAsync(id);
            if (project == null)
                return NotFound(new { message = "Project not found." });

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Unauthorized();

            if (project.OwnerId != user.Id && user.Role != "Admin")
                return Forbid();

            project.Title = dto.Title;
            project.Description = dto.Description;

            await _context.SaveChangesAsync();

            return NoContent();
        }

        // DELETE: api/project/1 (Delete a project and its linked contact requests)
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteProject(int id)
        {
            var project = await _context.Projects.FindAsync(id);
            if (project == null)
                return NotFound(new { message = "Project not found." });

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Unauthorized();

            if (project.OwnerId != user.Id && user.Role != "Admin")
                return Forbid();

            // Clean up any contact requests linked to this project before deleting it
            var relatedRequests = await _context.ContactRequests
                .Where(cr => cr.ProjectId == id)
                .ToListAsync();
            _context.ContactRequests.RemoveRange(relatedRequests);

            _context.Projects.Remove(project);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // PATCH: api/project/1/status (Update project status)
        [HttpPatch("{id}/status")]
        public async Task<IActionResult> UpdateProjectStatus(int id, [FromBody] UpdateProjectStatusDto dto)
        {
            var project = await _context.Projects.FindAsync(id);
            if (project == null)
                return NotFound(new { message = "Project not found." });

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
                return Unauthorized();

            if (project.OwnerId != user.Id && user.Role != "Admin")
                return Forbid();

            if (!Enum.IsDefined(typeof(ProjectStatus), dto.Status))
                return BadRequest(new { message = "Invalid project status." });

            project.Status = dto.Status;
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}
