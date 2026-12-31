namespace ehb_connect.Server.Models
{
    /// <summary>
    /// One parent/child link in the skill tree. A skill can have more than one parent.
    /// </summary>
    public class SkillHierarchy
    {
        public int ParentSkillId { get; set; }
        public Skill ParentSkill { get; set; } = null!;

        public int ChildSkillId { get; set; }
        public Skill ChildSkill { get; set; } = null!;

        public SkillHierarchyType Type { get; set; }
    }
}
