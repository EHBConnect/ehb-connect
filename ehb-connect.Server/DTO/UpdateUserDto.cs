using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.DTO
{
    public class UpdateUserDto
    {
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

        [StringLength(500)]
        public string? Bio { get; set; }

        [StringLength(100)]
        public string? Availability { get; set; }

        public bool IsVisible { get; set; }
    }
}
