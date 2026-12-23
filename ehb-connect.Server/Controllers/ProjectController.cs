using ehb_connect.Server.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ehb_connect.Server.Models;
using Microsoft.EntityFrameworkCore;
using ehb_connect.Server.DTO;

namespace ehb_connect.Server.Controllers
{
    [Route("api/[controller]")] // Route will be api/project
    [ApiController] // API-controller
    [Authorize] // User needs to be authorized
    public class ProjectController : ControllerBase
    {
        // Entry to database
        private readonly ApplicationDbContext _context;

        // Entry to User
        private readonly UserManager<User> _userManager;

        public ProjectController(
            ApplicationDbContext context,
            UserManager<User> userManager)
        {

            _context = context; // Save database
            _userManager = userManager; // Save usermanager

        }

        // GET: api/project (Get all projects)
        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> GetProjects()
        {
            // Get all projects from table as a list
            var projects = await _context.Projects
                .Select(p => new ProjectDto
                {
                    ProjectId = p.ProjectId,
                    Title = p.Title,
                    Description = p.Description,
                    Status = p.Status,
                    CreatedAt = p.CreatedAt,
                    OwnerId = p.OwnerId
                })
            .ToListAsync();

            // Return the list
            return Ok(projects);
        }

        // GET: api/project/1 (Get project by ID)
        [HttpGet("{id}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetProject(int id)
        {
            // Search for existing project
            var project = await _context.Projects.FindAsync(id);

            // If project == null, return a not found
            if (project == null)
                return NotFound();

            var dto = new ProjectDto
            {
                ProjectId = project.ProjectId,
                Title = project.Title,
                Description = project.Description,
                Status = project.Status,
                CreatedAt = project.CreatedAt,
                OwnerId = project.OwnerId
            };

            // Return the projects
            return Ok(dto);
        }

        // POST: api/project (Create a new project)
        [HttpPost]
        [AllowAnonymous]
        public async Task<IActionResult> CreateProject(CreateProjectDto dto)
        {
            // Get the user who is logged in
            var user = await _userManager.GetUserAsync(User);

            // If no user is logged in, return unauthorized
            if (user == null)
                return Unauthorized();

            // Convert DTO to Project
            var project = new Project
            {
                Title = dto.Title,
                Description = dto.Description,
                OwnerId = user.Id,
                CreatedAt = DateTime.UtcNow,
                Status = ProjectStatus.Open
            };

            // Add project to database
            _context.Projects.Add(project);

            // Save changed in DBC
            await _context.SaveChangesAsync();

            // Convert saved project to ProjectDto
            var result = new ProjectDto
            {
                ProjectId = project.ProjectId,
                Title = project.Title,
                Description = project.Description,
                Status = project.Status,
                CreatedAt = project.CreatedAt,
                OwnerId = project.OwnerId
            };

            return CreatedAtAction(
                nameof(GetProject),
                new { id = project.ProjectId },
                result);

        }

        // PUT: api/project/1
        [HttpPut("{id}")]
        [AllowAnonymous]
        public async Task<IActionResult> UpdateProject(int id, UpdateProjectDto dto)
        {
            // Search existing projects
            var project = await _context.Projects.FindAsync(id);

            if (project == null)
                return NotFound();

            // Get the logged in User
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            // Only the owner could make changes to the existing project
            if (project.OwnerId != user.Id)
                return Forbid();

            // Only relevant information could be changed
            project.Title = dto.Title;
            project.Description = dto.Description;

            // Save changes
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // PATCH: api/project/1/status
        [HttpPatch("{id}/status")]
        [AllowAnonymous]
        public async Task<IActionResult> UpdateProjectStatus(
            int id,
            [FromBody] UpdateProjectStatusDto dto)
        {
            // Search for existing project
            var project = await _context.Projects.FindAsync(id);

            if (project == null)
                return NotFound();

            // Get logged-in user
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            // Only the owner can change the status
            if (project.OwnerId != user.Id)
                return Forbid();

            // Validate the new status
            if (!Enum.IsDefined(typeof(ProjectStatus), dto.Status))
                return BadRequest("Invalid project status.");

            // Update status
            project.Status = dto.Status;

            await _context.SaveChangesAsync();

            return NoContent();
        }

        // DELETE: api/project/1
        [HttpDelete("{id}")]
        [AllowAnonymous]
        public async Task<IActionResult> DeleteProject(int id)
        {
            // Search for existing project
            var project = await _context.Projects.FindAsync(id);

            if (project == null)
                return NotFound();

            // Get logged in user
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            // Only an owner can remove the project
            if (project.OwnerId != user.Id)
                return Forbid();

            // Remove the project
            _context.Projects.Remove(project);

            await _context.SaveChangesAsync();

            return NoContent();

        }

    }
}
