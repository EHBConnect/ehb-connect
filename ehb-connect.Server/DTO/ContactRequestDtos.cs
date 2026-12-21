using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.DTOs 
{
    //  DTO for sending a new contact request
    public class CreateContactRequestDto
    {
        [Required]
        public string ReceiverId { get; set; } = string.Empty;

        public int? ProjectId { get; set; }

        [Required]
        [StringLength(500)]
        public string Message { get; set; } = string.Empty;
    }

    // DTO for accepting or refusing a received request
    public class RespondContactRequestDto
    {
        [Required]
        public bool Accept { get; set; }
    }

    // Clean response DTO returned to Angular
    public class ContactRequestResponseDto
    {
        public int ContactRequestId { get; set; }
        public string SenderId { get; set; } = string.Empty;
        public string SenderName { get; set; } = string.Empty;
        public string ReceiverId { get; set; } = string.Empty;
        public string ReceiverName { get; set; } = string.Empty;
        public int? ProjectId { get; set; }
        public string? ProjectTitle { get; set; } // Updated from ProjectName to ProjectTitle
        public string Message { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? RespondedAt { get; set; }
    }
}
