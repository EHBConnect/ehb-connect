using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.DTO
{
    // PUT /api/admin/skills/enabled (admins only)
    public class SetSkillsEnabledDto
    {
        // At most 1000 ids per call: keeps the UPDATE's parameter list well under SQL Server's limit (R15)
        [Required]
        [MinLength(1)]
        [MaxLength(1000)]
        public List<int> SkillIds { get; set; } = new();

        // Nullable + Required: a body without isEnabled is refused instead of silently
        // meaning false (which would disable everything in the list).
        [Required]
        public bool? IsEnabled { get; set; }
    }

    // PUT /api/admin/skills/collections/enabled (admins only)
    public class SetCollectionEnabledDto
    {
        // An ESCO collection, e.g. "Digital" (SkillCollection.Collection, max 100)
        [Required]
        [StringLength(100, MinimumLength = 1)]
        public string Collection { get; set; } = string.Empty;

        [Required]
        public bool? IsEnabled { get; set; }
    }

    // Requested: distinct ids in the request, or the skills in the collection.
    // GroupsIgnored: skill groups can't be picked, so they're never enabled or disabled.
    public record CurationResultDto(
        int Requested,
        int Updated,
        int Unchanged,
        int NotFound,
        int GroupsIgnored);
}
