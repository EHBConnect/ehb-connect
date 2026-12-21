using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.Models
{
    public class ContactRequest
    {
        public int ContactRequestId { get; set; }

        [Required]
        public string SenderId { get; set; } = string.Empty;
        public User Sender { get; set; } = null!;

        [Required]
        public string ReceiverId { get; set; } = string.Empty;
        public User Receiver { get; set; } = null!;

        public int? ProjectId { get; set; }
        public Project? Project { get; set; }

        [Required]
        [StringLength(500)]
        public string Message { get; set; } = string.Empty;

        public RequestStatus Status { get; set; } = RequestStatus.Pending;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? RespondedAt { get; set; }
    }
}
