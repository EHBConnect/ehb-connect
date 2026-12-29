using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.DTO
{
    // GET /api/skills/search?q=...&take=...
    // Validated on the server (dev rule 7, SAT 12). The text is only used as an escaped LIKE
    // parameter through EF Core (ASVS 1.2.4, R06); the controller also rejects a q that is
    // shorter than 2 characters after trimming.
    public class SkillSearchQuery
    {
        [Required]
        [StringLength(100, MinimumLength = 2)]
        public string Q { get; set; } = string.Empty;

        // Max 20 results per call (R10, R15)
        [Range(1, 20)]
        public int Take { get; set; } = 10;
    }

    // One autocomplete result. MatchedLabel is the alternative label that matched
    // (e.g. "MSSQL" for SQL Server), or null when the name itself matched.
    public record SkillSearchResultDto(
        int SkillId,
        string Name,
        string? NameNl,
        string? MatchedLabel);
}
