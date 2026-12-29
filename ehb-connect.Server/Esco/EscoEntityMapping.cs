using ehb_connect.Esco;
using ehb_connect.Server.Models;

namespace ehb_connect.Server.Esco
{
    /// <summary>
    /// Maps the importer's own types onto the Server's model enums. Explicit switches instead of
    /// casts, so renumbering an enum on either side can't silently map to the wrong value.
    /// </summary>
    public static class EscoEntityMapping
    {
        public static SkillKind ToModel(CatalogueKind kind) => kind switch
        {
            CatalogueKind.Skill => SkillKind.Skill,
            CatalogueKind.Group => SkillKind.Group,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        public static CatalogueKind ToCatalogue(SkillKind kind) => kind switch
        {
            SkillKind.Skill => CatalogueKind.Skill,
            SkillKind.Group => CatalogueKind.Group,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        public static EscoSkillType? ToModel(CatalogueSkillType? type) => type switch
        {
            null => null,
            CatalogueSkillType.Skill => EscoSkillType.Skill,
            CatalogueSkillType.Knowledge => EscoSkillType.Knowledge,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

        public static CatalogueSkillType? ToCatalogue(EscoSkillType? type) => type switch
        {
            null => null,
            EscoSkillType.Skill => CatalogueSkillType.Skill,
            EscoSkillType.Knowledge => CatalogueSkillType.Knowledge,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

        public static SkillReuseLevel? ToModel(CatalogueReuseLevel? level) => level switch
        {
            null => null,
            CatalogueReuseLevel.Transversal => SkillReuseLevel.Transversal,
            CatalogueReuseLevel.CrossSector => SkillReuseLevel.CrossSector,
            CatalogueReuseLevel.SectorSpecific => SkillReuseLevel.SectorSpecific,
            CatalogueReuseLevel.OccupationSpecific => SkillReuseLevel.OccupationSpecific,
            _ => throw new ArgumentOutOfRangeException(nameof(level), level, null),
        };

        public static CatalogueReuseLevel? ToCatalogue(SkillReuseLevel? level) => level switch
        {
            null => null,
            SkillReuseLevel.Transversal => CatalogueReuseLevel.Transversal,
            SkillReuseLevel.CrossSector => CatalogueReuseLevel.CrossSector,
            SkillReuseLevel.SectorSpecific => CatalogueReuseLevel.SectorSpecific,
            SkillReuseLevel.OccupationSpecific => CatalogueReuseLevel.OccupationSpecific,
            _ => throw new ArgumentOutOfRangeException(nameof(level), level, null),
        };

        public static SkillHierarchyType ToModel(CatalogueHierarchyType type) => type switch
        {
            CatalogueHierarchyType.BroaderSkill => SkillHierarchyType.BroaderSkill,
            CatalogueHierarchyType.BroaderGroup => SkillHierarchyType.BroaderGroup,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

        public static CatalogueHierarchyType ToCatalogue(SkillHierarchyType type) => type switch
        {
            SkillHierarchyType.BroaderSkill => CatalogueHierarchyType.BroaderSkill,
            SkillHierarchyType.BroaderGroup => CatalogueHierarchyType.BroaderGroup,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };

        public static SkillRelationType ToModel(bool isEssential) =>
            isEssential ? SkillRelationType.Essential : SkillRelationType.Optional;

        public static bool IsEssential(SkillRelationType type) => type switch
        {
            SkillRelationType.Essential => true,
            SkillRelationType.Optional => false,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
        };
    }
}
