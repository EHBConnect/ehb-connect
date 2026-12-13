using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.DTO
{
    public class RegisterDto
    {
        [Required]
        [EmailAddress]
        [StringLength(256)]
        public string Email { get; set; } = string.Empty;

        // R01: at least 12 characters (same as IdentityOptions in Program.cs); max 128
        [Required]
        [StringLength(128, MinimumLength = 12)]
        public string Password { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string LastName { get; set; } = string.Empty;

        [Required]
        [StringLength(50)]
        public string Campus { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string Programme { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Availability { get; set; }
    }
}
