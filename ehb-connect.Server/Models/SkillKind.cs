namespace ehb_connect.Server.Models
{
    /// <summary>
    /// Skills and ESCO skill groups share one table, so the hierarchy is one tree.
    /// Only rows of kind <see cref="Skill"/> can be picked by users and projects.
    /// </summary>
    public enum SkillKind
    {
        Skill = 1,
        Group = 2
    }
}
