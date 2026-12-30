namespace ehb_connect.Matching
{
    /// <summary>Skill levels as the matcher sees them: 1 (Beginner) to 4 (Expert).</summary>
    public static class SkillLevels
    {
        public const int Min = 1;
        public const int Max = 4;

        /// <summary>The level's name, for explanations and responses. The same names as Server's SkillLevel (tested there).</summary>
        public static string NameOf(int level) => level switch
        {
            1 => "Beginner",
            2 => "Intermediate",
            3 => "Advanced",
            4 => "Expert",
            _ => throw new ArgumentOutOfRangeException(nameof(level), level, $"Level must be between {Min} and {Max}."),
        };

        internal static void Validate(int? level, string paramName)
        {
            if (level is < Min or > Max)
            {
                throw new ArgumentOutOfRangeException(paramName, level, $"Level must be between {Min} and {Max}.");
            }
        }
    }

    /// <summary>
    /// A skill the student offers. Pass only Offered skills; LookingFor skills are not
    /// abilities. Unconfirmed skills (e.g. course suggestions) are ignored by the matcher.
    /// </summary>
    public sealed record StudentSkill(int SkillId, int? Level, bool IsConfirmed = true);

    /// <summary>A skill a project needs.</summary>
    /// <param name="Weight">
    /// Relative importance, above 0 and at most <see cref="MatchingOptions.MaxWeight"/>.
    /// Null or any other value uses <see cref="MatchingOptions.DefaultWeight"/>.
    /// </param>
    public sealed record ProjectSkillRequirement(int SkillId, bool IsRequired = true, int? MinLevel = null, double? Weight = null);

    /// <summary>How a project skill was matched. Ordered from strongest to weakest.</summary>
    public enum MatchKind
    {
        Exact = 1,
        ParentChild = 2,
        Sibling = 3,
        EssentialRelation = 4,
        SameGroup = 5,
        None = 6
    }

    /// <summary>The best match for one project skill, with the reasoning behind it.</summary>
    /// <param name="ProjectSkillId">The project skill this is about.</param>
    /// <param name="Score">Final score for this skill: <see cref="RelationScore"/> × <see cref="LevelFactor"/>.</param>
    /// <param name="Kind">The relationship that produced the match.</param>
    /// <param name="StudentSkillId">The student skill that matched, or null when nothing matched.</param>
    /// <param name="ViaSkillId">The shared parent (Sibling) or shared group (SameGroup); otherwise null.</param>
    /// <param name="RelationScore">The score for the relationship alone (from the options).</param>
    /// <param name="LevelFactor">1 when the level is met; lower when the student's level is short.</param>
    /// <param name="Explanation">Human-readable reason, e.g. "Matched via PostgreSQL → database management systems".</param>
    public sealed record SkillMatch(
        int ProjectSkillId,
        bool IsRequired,
        double Score,
        MatchKind Kind,
        int? StudentSkillId,
        int? ViaSkillId,
        double RelationScore,
        double LevelFactor,
        string Explanation);

    /// <summary>The overall result for one student and one project.</summary>
    /// <param name="Score">0 to 1. Weighted average of the skill scores, reduced for each missing required skill.</param>
    /// <param name="Skills">One entry per project skill, in the order they were given.</param>
    /// <param name="MissingRequiredCount">Required skills scoring at or below <see cref="MatchingOptions.MissingRequiredThreshold"/>.</param>
    public sealed record MatchResult(double Score, IReadOnlyList<SkillMatch> Skills, int MissingRequiredCount);
}
