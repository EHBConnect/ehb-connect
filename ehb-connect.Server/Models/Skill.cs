using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.Models
{
    /// <summary>
    /// A skill or an ESCO skill group from the catalogue (see docs/features/skills-model-design.md).
    /// Filled by the ESCO importer; EhB-specific skills have no <see cref="EscoUri"/>.
    /// </summary>
    public class Skill
    {
        public int SkillId { get; set; }

        /// <summary>The ESCO identity. Null for EhB skills; unique when set.</summary>
        [StringLength(512)]
        public string? EscoUri { get; set; }

        /// <summary>English preferred label. Not unique: ESCO doesn't guarantee unique labels.</summary>
        [Required]
        [StringLength(256)]
        public string Name { get; set; } = string.Empty;

        /// <summary>Dutch preferred label.</summary>
        [StringLength(256)]
        public string? NameNl { get; set; }

        public string? Description { get; set; }

        public SkillKind Kind { get; set; } = SkillKind.Skill;

        /// <summary>ESCO skill type. Null for groups and EhB skills.</summary>
        public EscoSkillType? EscoSkillType { get; set; }

        public SkillReuseLevel? ReuseLevel { get; set; }

        public SkillSource Source { get; set; }

        /// <summary>Sync state, set by the importer: the skill still exists in ESCO.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>Curation, set by devs: the skill is visible in the app (autocomplete).</summary>
        public bool IsEnabled { get; set; }

        public DateTime? LastSyncedAt { get; set; }

        public ICollection<SkillLabel> Labels { get; set; } = new List<SkillLabel>();

        /// <summary>Links where this skill is the child (its broader skills and groups).</summary>
        public ICollection<SkillHierarchy> Parents { get; set; } = new List<SkillHierarchy>();

        /// <summary>Links where this skill is the parent (its narrower skills, or a group's members).</summary>
        public ICollection<SkillHierarchy> Children { get; set; } = new List<SkillHierarchy>();

        public ICollection<SkillRelation> RelationsFrom { get; set; } = new List<SkillRelation>();
        public ICollection<SkillRelation> RelationsTo { get; set; } = new List<SkillRelation>();

        public ICollection<SkillCollection> Collections { get; set; } = new List<SkillCollection>();
        public ICollection<OccupationSkill> OccupationSkills { get; set; } = new List<OccupationSkill>();

        public ICollection<UserSkill> UserSkills { get; set; } = new List<UserSkill>();
        public ICollection<ProjectSkill> ProjectSkills { get; set; } = new List<ProjectSkill>();
    }
}
