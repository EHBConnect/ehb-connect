using System.Security.Claims;
using ehb_connect.Server.Data;
using ehb_connect.Server.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static ehb_connect.Server.DTO.ContactRequestDto;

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

        // Helper to retrieve the authenticated user's ID from the JWT token
        private string? GetCurrentUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier);

        // Get all RECEIVED contact requests 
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
                    ProjectName = cr.Project != null ? cr.Project.Name : null,
                    Message = cr.Message,
                    Status = cr.Status.ToString(),
                    CreatedAt = cr.CreatedAt,
                    RespondedAt = cr.RespondedAt
                })
                .ToListAsync();

            return Ok(requests);
        }

        // Get all SENT contact requests 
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
                    ProjectName = cr.Project != null ? cr.Project.Name : null,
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
                Status = ContactRequestStatus.Pending,
                CreatedAt = DateTime.UtcNow
            };

            _context.ContactRequests.Add(contactRequest);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Contact request sent successfully.", contactRequestId = contactRequest.ContactRequestId });
        }

        // Accept or decline a received request 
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

            // Only the recipient is allowed to accept or decline the request
            if (request.ReceiverId != currentUserId)
            {
                return Forbid();
            }

            if (request.Status != ContactRequestStatus.Pending)
            {
                return BadRequest(new { message = "This request has already been processed." });
            }

            request.Status = dto.Accept ? ContactRequestStatus.Accepted : ContactRequestStatus.Declined;
            request.RespondedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return Ok(new { message = dto.Accept ? "Request accepted." : "Request declined." });
        }

        // 5. Create a collaboration agreement 
        [HttpPost("{id}/agreement")]
        public async Task<IActionResult> CreateAgreement(int id, [FromBody] CreateAgreementDto dto)
        {
            var currentUserId = GetCurrentUserId();
            if (currentUserId == null) return Unauthorized();

            var request = await _context.ContactRequests.FindAsync(id);
            if (request == null) return NotFound(new { message = "Contact request not found." });

            // Verify that the current user is part of the contact request
            if (request.SenderId != currentUserId && request.ReceiverId != currentUserId)
            {
                return Forbid();
            }

            if (request.Status != ContactRequestStatus.Accepted)
            {
                return BadRequest(new { message = "An agreement can only be created for an accepted request." });
            }

            var agreement = new CollaborationAgreement
            {
                RequestId = id,
                What = dto.What,
                AgreedDate = dto.AgreedDate,
                ContactMethod = dto.ContactMethod,
                // Automatically confirm on behalf of the user creating the agreement
                ConfirmedBySender = (request.SenderId == currentUserId),
                ConfirmedByReceiver = (request.ReceiverId == currentUserId)
            };

            _context.CollaborationAgreements.Add(agreement);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Collaboration agreement created.", agreementId = agreement.AgreementId });
        }

        // Confirm the agreement by the other participant 
        [HttpPatch("agreement/{agreementId}/confirm")]
        public async Task<IActionResult> ConfirmAgreement(int agreementId)
        {
            var currentUserId = GetCurrentUserId();
            if (currentUserId == null) return Unauthorized();

            var agreement = await _context.CollaborationAgreements
                .Include(a => a.ContactRequest)
                .FirstOrDefaultAsync(a => a.AgreementId == agreementId);

            if (agreement == null) return NotFound(new { message = "Agreement not found." });

            if (agreement.ContactRequest.SenderId == currentUserId)
            {
                agreement.ConfirmedBySender = true;
            }
            else if (agreement.ContactRequest.ReceiverId == currentUserId)
            {
                agreement.ConfirmedByReceiver = true;
            }
            else
            {
                return Forbid();
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Agreement confirmed.",
                isFullyConfirmed = agreement.ConfirmedBySender && agreement.ConfirmedByReceiver
            });
        }
    }
}
