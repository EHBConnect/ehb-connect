using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.DTO
{
    // GET /api/projects/{projectId}/candidates?take=...
    public class CandidateQuery
    {
        // At most 50 students per call (R10, R15)
        [Range(1, 50)]
        public int Take { get; set; } = 20;
    }

    public record SkillRefDto(int SkillId, string Name);

    // How one project skill was matched, with the matcher's explanation.
    // Kind: Exact, ParentChild, Sibling, EssentialRelation, SameGroup or None.
    // MatchedBy: the student's skill that matched (null for None). Via: the shared parent (Sibling)
    // or skill group (SameGroup), otherwise null.
    public record SkillMatchDto(
        SkillRefDto ProjectSkill,
        bool IsRequired,
        int? MinLevel,
        string Kind,
        double Score,
        double RelationScore,
        double LevelFactor,
        SkillRefDto? MatchedBy,
        SkillRefDto? Via,
        string Explanation);

    // One student scored against one project. Student holds public profile fields only:
    // no e-mail (R10, SAT 5).
    public record MatchDto(
        int ProjectId,
        PublicProfileDto Student,
        double Score,
        int MissingRequiredCount,
        IReadOnlyList<SkillMatchDto> Skills);

    public record CandidateRankingDto(
        int ProjectId,
        IReadOnlyList<MatchDto> Candidates);
}
