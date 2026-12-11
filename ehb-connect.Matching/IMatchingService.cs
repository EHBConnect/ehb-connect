namespace ehb_connect.Matching
{
    /// <summary>
    /// Scores how well a student fits a project. Implementations never touch a database:
    /// the caller loads the skill graph and the skills and passes them in.
    /// </summary>
    public interface IMatchingService
    {
        /// <param name="graph">The skill graph (cache it; it's read-only).</param>
        /// <param name="studentSkills">The student's Offered skills. Unconfirmed ones are ignored.</param>
        /// <param name="projectSkills">What the project needs. Each skill at most once.</param>
        MatchResult Match(
            SkillGraph graph,
            IEnumerable<StudentSkill> studentSkills,
            IEnumerable<ProjectSkillRequirement> projectSkills);
    }
}
