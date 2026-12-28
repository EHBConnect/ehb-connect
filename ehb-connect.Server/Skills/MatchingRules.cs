using ehb_connect.Matching;
using ehb_connect.Server.DTO;

namespace ehb_connect.Server.Skills
{
    /// <summary>A student with their match result, before ranking.</summary>
    public sealed record ScoredCandidate(PublicProfileDto Student, MatchResult Result);

    /// <summary>The rules for who appears in a ranking and in which order. Pure, so it's unit tested.</summary>
    public static class CandidateRanking
    {
        /// <summary>
        /// Highest score first; on a tie, fewest missing required skills; then the user id, so the
        /// order is stable between calls. Students who match nothing (score 0) are left out.
        /// </summary>
        public static IReadOnlyList<ScoredCandidate> Rank(IEnumerable<ScoredCandidate> candidates, int take)
        {
            ArgumentNullException.ThrowIfNull(candidates);
            ArgumentOutOfRangeException.ThrowIfNegative(take);

            return candidates
                .Where(c => c.Result.Score > 0)
                .OrderByDescending(c => c.Result.Score)
                .ThenBy(c => c.Result.MissingRequiredCount)
                .ThenBy(c => c.Student.Id, StringComparer.Ordinal)
                .Take(take)
                .ToList();
        }

        /// <summary>
        /// Same rule as Identity's UserManager.IsLockedOutAsync. A locked-out account (failed
        /// logins, or locked by an admin in the database) must not show up in matching.
        /// </summary>
        public static bool IsLockedOut(bool lockoutEnabled, DateTimeOffset? lockoutEnd, DateTimeOffset now) =>
            lockoutEnabled && lockoutEnd is { } end && end >= now;
    }

    /// <summary>Turns a matcher result into the response DTO. Pure, so it's unit tested.</summary>
    public static class MatchDtoMapper
    {
        public static MatchDto ToDto(
            int projectId,
            PublicProfileDto student,
            MatchResult result,
            SkillGraph graph,
            IReadOnlyList<ProjectSkillRequirement> requirements)
        {
            ArgumentNullException.ThrowIfNull(student);
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(graph);
            ArgumentNullException.ThrowIfNull(requirements);

            var minLevels = requirements.ToDictionary(r => r.SkillId, r => r.MinLevel);

            var skills = result.Skills
                .Select(m => new SkillMatchDto(
                    Ref(graph, m.ProjectSkillId),
                    m.IsRequired,
                    minLevels.GetValueOrDefault(m.ProjectSkillId),
                    m.Kind.ToString(),
                    Round(m.Score),
                    Round(m.RelationScore),
                    Round(m.LevelFactor),
                    m.StudentSkillId is { } studentSkillId ? Ref(graph, studentSkillId) : null,
                    m.ViaSkillId is { } viaSkillId ? Ref(graph, viaSkillId) : null,
                    m.Explanation))
                .ToList();

            return new MatchDto(projectId, student, Round(result.Score), result.MissingRequiredCount, skills);
        }

        // Names come from the cached graph, so a response needs no extra queries.
        private static SkillRefDto Ref(SkillGraph graph, int skillId) => new(skillId, graph.NameOf(skillId));

        // Three decimals are plenty for display; ranking uses the unrounded scores.
        private static double Round(double value) => Math.Round(value, 3, MidpointRounding.AwayFromZero);
    }
}
