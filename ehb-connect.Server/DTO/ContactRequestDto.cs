using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.DTO
{
    public class ContactRequestDto
    {
        public class CreateContactRequestDto
        {
            [Required]
            public string ReceiverId { get; set; } = string.Empty;

            public int? ProjectId { get; set; }

            [Required]
            [StringLength(500)]
            public string Message { get; set; } = string.Empty;
        }
        public class RespondContactRequestDto
        {
            [Required]
            public bool Accept { get; set; }
        }
        public class CreateAgreementDto
        {
            [Required]
            [StringLength(500)]
            public string What { get; set; } = string.Empty;

            [Required]
            public DateTime AgreedDate { get; set; }

            [Required]
            [StringLength(100)]
            public string ContactMethod { get; set; } = string.Empty;
        }
        public class ContactRequestResponseDto
        {
            public int ContactRequestId { get; set; }
            public string SenderId { get; set; } = string.Empty;
            public string SenderName { get; set; } = string.Empty;
            public string ReceiverId { get; set; } = string.Empty;
            public string ReceiverName { get; set; } = string.Empty;
            public int? ProjectId { get; set; }
            public string? ProjectName { get; set; }
            public string Message { get; set; } = string.Empty;
            public string Status { get; set; } = string.Empty;
            public DateTime CreatedAt { get; set; }
            public DateTime? RespondedAt { get; set; }
        }
    }
}
