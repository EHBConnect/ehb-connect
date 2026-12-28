namespace ehb_connect.Server.Models
{
    /// <summary>
    /// Skill-to-skill dependency from ESCO: <see cref="FromSkill"/> is essential or optional
    /// for <see cref="ToSkill"/> (ESCO isEssentialForSkill / isOptionalForSkill).
    /// </summary>
    public class SkillRelation
    {
        public int FromSkillId { get; set; }
        public Skill FromSkill { get; set; } = null!;

        public int ToSkillId { get; set; }
        public Skill ToSkill { get; set; } = null!;

        public SkillRelationType Type { get; set; }
    }
}
