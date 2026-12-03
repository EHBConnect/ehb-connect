using ehb_connect.Server.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ehb_connect.Server.Models;

namespace ehb_connect.Server.Controllers
{
    [Route("api/[controller]")] // Route will be api/project
    [ApiController] // API-controller
    [Authorize] // User needs to be authorized
    public class ProjectController : ControllerBase
    {
        // Entry to database
        private readonly ApplicationDbContext _context;

        //Entry to User
        private readonly UserManager<User> _userManager;

        public ProjectController(
            ApplicationDbContext context, 
            UserManager<User> userManager ) {

            _context = context; // Save database
            _userManager = userManager; // Save usermanager

    }


}
