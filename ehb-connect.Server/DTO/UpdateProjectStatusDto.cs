using System.ComponentModel.DataAnnotations;
using ehb_connect.Server.Models;

namespace ehb_connect.Server.DTO
{
    public class UpdateProjectStatusDto
    {
        [Required]
        public ProjectStatus Status { get; set; }
    }
}
