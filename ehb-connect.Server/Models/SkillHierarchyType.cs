namespace ehb_connect.Server.Models
{
    /// <summary>The ESCO property a hierarchy link was imported from.</summary>
    public enum SkillHierarchyType
    {
        /// <summary>ESCO broaderSkill: the parent is a broader skill.</summary>
        BroaderSkill = 1,

        /// <summary>ESCO broaderHierarchyConcept: the parent is a skill group.</summary>
        BroaderGroup = 2
    }
}
