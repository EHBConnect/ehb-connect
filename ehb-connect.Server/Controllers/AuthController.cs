using ehb_connect.Server.DTO;
using ehb_connect.Server.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ehb_connect.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<User> _userManager;
        private readonly SignInManager<User> _signInManager;

        public AuthController(UserManager<User> userManager, SignInManager<User> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        // Anonymous on purpose: you can't be logged in before you have an account (dev rule 1)
        [AllowAnonymous]
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDto model)
        {
            var user = new User
            {
                UserName = model.Email,
                Email = model.Email,
                FirstName = model.FirstName,
                LastName = model.LastName,
                Campus = model.Campus,
                Programme = model.Programme,
                Availability = model.Availability,
                Role = "Student",
                IsVisible = true,
                ProfileUpdatedAt = DateTime.UtcNow
            };
            var result = await _userManager.CreateAsync(user, model.Password);

            if (!result.Succeeded)
            {
                // R02 / SAT 11: never say that an e-mail address is already registered.
                // Password rule errors reveal nothing about other accounts, so those may be shown.
                var passwordErrors = result.Errors
                    .Where(e => e.Code.StartsWith("Password", StringComparison.Ordinal))
                    .Select(e => e.Description)
                    .ToArray();

                return Problem(
                    title: "Registration failed",
                    detail: passwordErrors.Length > 0
                        ? string.Join(" ", passwordErrors)
                        : "Registration failed. Check your input or try another e-mail address.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            // No user ID in the response: the client doesn't need it (R10)
            return Ok(new { message = "Account created successfully." });
        }

        // The SPA can verify the HttpOnly Identity session without receiving user data.
        [HttpGet("session")]
        [Authorize]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult Session()
        {
            return NoContent();
        }

        [HttpPost("logout")]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            // R03 / SAT 8 / ASVS 7.4.1: a new security stamp makes every copy of the old cookie invalid.
            // SignOutAsync() alone only tells this browser to delete its cookie.
            var user = await _userManager.GetUserAsync(User);
            if (user is not null)
            {
                await _userManager.UpdateSecurityStampAsync(user);
            }

            await _signInManager.SignOutAsync();
            return Ok(new { message = "Logged out successfully." });
        }
    }
}
