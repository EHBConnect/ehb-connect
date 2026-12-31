using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.Models
{
    /// <summary>A skill a project needs.</summary>
    public class ProjectSkill
    {
        public int ProjectId { get; set; }

        [Required]
        public Project Project { get; set; } = null!;

        public int SkillId { get; set; }

        [Required]
        public Skill Skill { get; set; } = null!;

        public bool IsRequired { get; set; } = true;

        public SkillLevel? MinLevel { get; set; }

        /// <summary>
        /// Relative importance for matching. Not settable by users (skills design, decision 16), so normally null:
        /// the matcher's default weight. The database only accepts positive values.
        /// </summary>
        public double? Weight { get; set; }
    }
}
