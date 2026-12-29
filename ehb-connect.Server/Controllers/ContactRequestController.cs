using System.Security.Claims;
using ehb_connect.Server.Data;
using ehb_connect.Server.DTOs; 
using ehb_connect.Server.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ehb_connect.Server.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ContactRequestController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public ContactRequestController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Helper to retrieve the authenticated user's ID from the cookie/token
        private string? GetCurrentUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier);

        // Get all RECEIVED contact requests (GET: api/contactrequest/received)
        [HttpGet("received")]
        public async Task<IActionResult> GetReceivedRequests()
        {
            var currentUserId = GetCurrentUserId();
            if (currentUserId == null) return Unauthorized();

            var requests = await _context.ContactRequests
                .Include(cr => cr.Sender)
                .Include(cr => cr.Receiver)
                .Include(cr => cr.Project)
                .Where(cr => cr.ReceiverId == currentUserId)
                .OrderByDescending(cr => cr.CreatedAt)
                .Select(cr => new ContactRequestResponseDto
                {
                    ContactRequestId = cr.ContactRequestId,
                    SenderId = cr.SenderId,
                    SenderName = $"{cr.Sender.FirstName} {cr.Sender.LastName}",
                    ReceiverId = cr.ReceiverId,
                    ReceiverName = $"{cr.Receiver.FirstName} {cr.Receiver.LastName}",
                    ProjectId = cr.ProjectId,
                    ProjectTitle = cr.Project != null ? cr.Project.Title : null,
                    Message = cr.Message,
                    Status = cr.Status.ToString(),
                    CreatedAt = cr.CreatedAt,
                    RespondedAt = cr.RespondedAt
                })
                .ToListAsync();

            return Ok(requests);
        }

        // Get all SENT contact requests (GET: api/contactrequest/sent)
        [HttpGet("sent")]
        public async Task<IActionResult> GetSentRequests()
        {
            var currentUserId = GetCurrentUserId();
            if (currentUserId == null) return Unauthorized();

            var requests = await _context.ContactRequests
                .Include(cr => cr.Sender)
                .Include(cr => cr.Receiver)
                .Include(cr => cr.Project)
                .Where(cr => cr.SenderId == currentUserId)
                .OrderByDescending(cr => cr.CreatedAt)
                .Select(cr => new ContactRequestResponseDto
                {
                    ContactRequestId = cr.ContactRequestId,
                    SenderId = cr.SenderId,
                    SenderName = $"{cr.Sender.FirstName} {cr.Sender.LastName}",
                    ReceiverId = cr.ReceiverId,
                    ReceiverName = $"{cr.Receiver.FirstName} {cr.Receiver.LastName}",
                    ProjectId = cr.ProjectId,
                    ProjectTitle = cr.Project != null ? cr.Project.Title : null,
                    Message = cr.Message,
                    Status = cr.Status.ToString(),
                    CreatedAt = cr.CreatedAt,
                    RespondedAt = cr.RespondedAt
                })
                .ToListAsync();

            return Ok(requests);
        }

        // Send a new contact request 
        [HttpPost]
        public async Task<IActionResult> SendContactRequest([FromBody] CreateContactRequestDto dto)
        {
            var currentUserId = GetCurrentUserId();
            if (currentUserId == null) return Unauthorized();

            if (currentUserId == dto.ReceiverId)
            {
                return BadRequest(new { message = "You cannot send a contact request to yourself." });
            }

            // Verify that the recipient exists and is active
            var receiverExists = await _context.Users.AnyAsync(u => u.Id == dto.ReceiverId && u.IsVisible);
            if (!receiverExists)
            {
                return NotFound(new { message = "Recipient user not found." });
            }

            // Verify that the linked project exists (if provided)
            if (dto.ProjectId.HasValue)
            {
                var projectExists = await _context.Projects.AnyAsync(p => p.ProjectId == dto.ProjectId.Value);
                if (!projectExists)
                {
                    return NotFound(new { message = "Project not found." });
                }
            }

            var contactRequest = new ContactRequest
            {
                SenderId = currentUserId,
                ReceiverId = dto.ReceiverId,
                ProjectId = dto.ProjectId,
                Message = dto.Message,
                Status = RequestStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            _context.ContactRequests.Add(contactRequest);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Contact request sent successfully.", contactRequestId = contactRequest.ContactRequestId });
        }

        //  Accept or refuse a received request (PATCH: api/contactrequest/{id}/respond)
        [HttpPatch("{id}/respond")]
        public async Task<IActionResult> RespondToRequest(int id, [FromBody] RespondContactRequestDto dto)
        {
            var currentUserId = GetCurrentUserId();
            if (currentUserId == null) return Unauthorized();

            var request = await _context.ContactRequests.FindAsync(id);
            if (request == null)
            {
                return NotFound(new { message = "Contact request not found." });
            }

            // Only the recipient is allowed to accept or refuse the request
            if (request.ReceiverId != currentUserId)
            {
                return Forbid();
            }

            if (request.Status != RequestStatus.Pending)
            {
                return BadRequest(new { message = "This request has already been processed." });
            }

            request.Status = dto.Accept ? RequestStatus.Accepted : RequestStatus.Refused;
            request.RespondedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return Ok(new { message = dto.Accept ? "Request accepted." : "Request declined." });
        }
    }
}
