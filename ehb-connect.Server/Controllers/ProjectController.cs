using ehb_connect.Server.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ehb_connect.Server.Models;
using Microsoft.EntityFrameworkCore;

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
        [Authorize]
        public async Task<IActionResult> GetProjects()
        {
            // Get all projects from table as a list
            var projects = await _context.Projects.ToListAsync();

            // Return the list
            return Ok(projects);
        }

        // GET: api/project/1 (Get project by ID)
        [HttpGet("{id}")]
        [Authorize]
        public async Task<IActionResult> GetProjects(int id)
        {
            // Search for existing project
            var project = await _context.Projects.FindAsync(id);

            // If project == null, return a not found
            if (project == null)
                return NotFound();

            // Return the projects
            return Ok(project);
        }

        // POST: api/project (Create a new project)
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> CreateProject(Project project)
        {
            // Get the user who is logged in
            var user = await _userManager.GetUserAsync(User);

            // If no user is logged in, return unauthorized
            if (user == null)
                return Unauthorized();

            // create a new project
            project.OwnerId = user.Id;
            project.Owner = null;
            project.CreatedAt = DateTime.UtcNow;
            project.Status = ProjectStatus.Open;

            // Add project
            _context.Projects.Add(project);

            // Save changed in DBC
            await _context.SaveChangesAsync();

            return Ok(project);

        }

        // PUT: api/project/1
        [HttpPut("{id}")]
        [Authorize]
        public async Task<IActionResult> UpdateProject(int id, Project updatedProject)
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
            project.Title = updatedProject.Title;
            project.Description = updatedProject.Description;

            // Save changes
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // DELETE: api/project/1
        [HttpDelete("{id}")]
        [Authorize]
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

        // PATCH: api/project/1/status
        [HttpPatch("{id}/status")]
        [Authorize]
        public async Task<IActionResult> UpdateProjectStatus(
            int id,
            [FromBody] ProjectStatus status)
        {
            // Search for existing project
            var project = await _context.Projects.FindAsync(id);

            if (project == null)
                return NotFound();

            // Get logged in user
            var user = await _userManager.GetUserAsync(User);

            if (user == null)
                return Unauthorized();

            // Only the owner can change the status
            if (project.OwnerId != user.Id)
                return Forbid();

            // Check if the status is valid
            if (!Enum.IsDefined(typeof(ProjectStatus), status))
                return BadRequest("Invalid project status.");

            // Update project status
            project.Status = status;

            // Save changes in database
            await _context.SaveChangesAsync();

            return NoContent();
        }



    }
}
