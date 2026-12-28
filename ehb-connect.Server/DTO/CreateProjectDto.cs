using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.DTO
{
    public class CreateProjectDto
    {
        [Required]
        [StringLength(100)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength (2000)]
        public string Description { get; set; } = string.Empty;
    }

}
