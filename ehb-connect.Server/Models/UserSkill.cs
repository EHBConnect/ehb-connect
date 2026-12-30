using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.Models
{
    /// <summary>A skill on a student's profile: one they offer, or one they want to learn.</summary>
    public class UserSkill
    {
        public string UserId { get; set; } = string.Empty;

        [Required]
        public User User { get; set; } = null!;

        public int SkillId { get; set; }

        [Required]
        public Skill Skill { get; set; } = null!;

        public SkillIntent Intent { get; set; } = SkillIntent.Offered;

        /// <summary>Required when <see cref="Intent"/> is Offered, optional for LookingFor (database check).</summary>
        public SkillLevel? Level { get; set; }

        public UserSkillSource Source { get; set; } = UserSkillSource.SelfDeclared;

        /// <summary>Only confirmed skills count for matching. Course suggestions start unconfirmed.</summary>
        public bool IsConfirmed { get; set; } = true;
    }
}
