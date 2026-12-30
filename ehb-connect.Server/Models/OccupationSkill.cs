namespace ehb_connect.Server.Models
{
    /// <summary>A skill that belongs to an occupation (ESCO essential or optional skill).</summary>
    public class OccupationSkill
    {
        public int OccupationId { get; set; }
        public Occupation Occupation { get; set; } = null!;

        public int SkillId { get; set; }
        public Skill Skill { get; set; } = null!;

        public bool IsEssential { get; set; }
    }
}
