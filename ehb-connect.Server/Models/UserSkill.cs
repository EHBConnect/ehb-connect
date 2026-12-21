using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.Models
{
    public class UserSkill
    {
        public string UserId { get; set; } = string.Empty;
        [Required]
        public User User { get; set; } = null!;

        public int SkillId { get; set; }
        [Required]
        public Skill Skill { get; set; } = null!;

        public SkillLevel Level { get; set; }
    }
}
