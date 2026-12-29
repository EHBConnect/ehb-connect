namespace ehb_connect.Esco
{
    // The catalogue in the importer's own types, keyed by ESCO URI. Server maps these onto its EF
    // entities, so this library knows nothing about the database (same idea as ehb-connect.Matching).

    public enum CatalogueKind
    {
        Skill = 1,
        Group = 2,
    }

    public enum CatalogueSkillType
    {
        Skill = 1,
        Knowledge = 2,
    }

    public enum CatalogueReuseLevel
    {
        Transversal = 1,
        CrossSector = 2,
        SectorSpecific = 3,
        OccupationSpecific = 4,
    }

    public enum CatalogueHierarchyType
    {
        /// <summary>The parent is a broader skill.</summary>
        BroaderSkill = 1,

        /// <summary>The parent is a skill group.</summary>
        BroaderGroup = 2,
    }

    /// <summary>A skill or skill group. <see cref="SkillType"/> and <see cref="ReuseLevel"/> are null for groups.</summary>
    public sealed record CatalogueSkill(
        string Uri,
        string Name,
        string? NameNl,
        string? Description,
        CatalogueKind Kind,
        CatalogueSkillType? SkillType,
        CatalogueReuseLevel? ReuseLevel);

    /// <summary>Parent/child link. The type follows from the parent's kind.</summary>
    public sealed record CatalogueHierarchyLink(string ParentUri, string ChildUri, CatalogueHierarchyType Type);

    /// <summary><see cref="FromUri"/> is essential (or optional) for <see cref="ToUri"/>.</summary>
    public sealed record CatalogueRelation(string FromUri, string ToUri, bool IsEssential);

    /// <summary>A preferred or alternative label in English or Dutch.</summary>
    public sealed record CatalogueLabel(string SkillUri, string Language, string Label, bool IsPreferred);

    /// <summary>Membership of an ESCO collection such as Digital or Green, by the collection's ESCO title.</summary>
    public sealed record CatalogueCollection(string SkillUri, string Collection);

    public sealed record CatalogueOccupation(string Uri, string Name, string? NameNl);

    public sealed record CatalogueOccupationSkill(string OccupationUri, string SkillUri, bool IsEssential);

    /// <summary>A skill, group or occupation the builder skipped, and why.</summary>
    public sealed record CatalogueSkippedItem(string Uri, string Reason);

    /// <summary>What the builder merged, shortened or dropped, so a run can be checked at a glance.</summary>
    public sealed class EscoCatalogueReport
    {
        /// <summary>Items without a valid ESCO URI or an English name.</summary>
        public int SkippedItems { get; internal set; }

        /// <summary>The same URI twice in one listing (kept once).</summary>
        public int DuplicateItems { get; internal set; }

        /// <summary>A URI in both the skill and the group listing (kept as a skill).</summary>
        public int GroupSkillConflicts { get; internal set; }

        /// <summary>Names, descriptions or collection names shortened to fit their column.</summary>
        public int TruncatedTexts { get; internal set; }

        /// <summary>Empty labels, or labels longer than the column.</summary>
        public int SkippedLabels { get; internal set; }

        /// <summary>Labels that repeat another label of the same skill and language (case ignored).</summary>
        public int MergedLabels { get; internal set; }

        /// <summary>Links seen more than once, usually from both ends (A broader than B, B narrower than A).</summary>
        public int MergedLinks { get; internal set; }

        /// <summary>Links marked both essential and optional for the same pair; essential wins.</summary>
        public int EssentialOverOptional { get; internal set; }

        /// <summary>Links to items that aren't in the catalogue.</summary>
        public int DanglingLinks { get; internal set; }

        /// <summary>Links from an item to itself.</summary>
        public int SelfLinks { get; internal set; }

        /// <summary>Items per collection.</summary>
        public IReadOnlyDictionary<string, int> Collections { get; internal set; } = new Dictionary<string, int>();
    }

    /// <summary>The whole ESCO catalogue, deduplicated and ready to be compared with the database.</summary>
    public sealed class EscoCatalogue
    {
        public required IReadOnlyList<CatalogueSkill> Skills { get; init; }
        public required IReadOnlyList<CatalogueHierarchyLink> Hierarchy { get; init; }
        public required IReadOnlyList<CatalogueRelation> Relations { get; init; }
        public required IReadOnlyList<CatalogueLabel> Labels { get; init; }
        public required IReadOnlyList<CatalogueCollection> Collections { get; init; }
        public required IReadOnlyList<CatalogueOccupation> Occupations { get; init; }
        public required IReadOnlyList<CatalogueOccupationSkill> OccupationSkills { get; init; }

        /// <summary>
        /// Items that were in ESCO's response but can't be used, so they are in none of the lists above
        /// (and neither are their links). They are not absent from ESCO: the planner leaves what we
        /// already have of them alone, and the run lists them as warnings.
        /// </summary>
        public required IReadOnlyList<CatalogueSkippedItem> Skipped { get; init; }

        public required EscoCatalogueReport Report { get; init; }
    }
}
