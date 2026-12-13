using ehb_connect.Server.Data;
using ehb_connect.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace ehb_connect.Server.Skills
{
    /// <summary>One catalogue row as the graph needs it: id, English name, skill or group.</summary>
    public sealed record SkillGraphRow(int SkillId, string Name, SkillKind Kind);

    public sealed record SkillGraphHierarchyRow(int ParentSkillId, int ChildSkillId);

    public sealed record SkillGraphRelationRow(int FromSkillId, int ToSkillId, SkillRelationType Type);

    /// <summary>Everything the skill graph is built from.</summary>
    public sealed record SkillGraphData(
        IReadOnlyList<SkillGraphRow> Skills,
        IReadOnlyList<SkillGraphHierarchyRow> Hierarchy,
        IReadOnlyList<SkillGraphRelationRow> Relations);

    /// <summary>
    /// A cheap fingerprint of the catalogue, so the cache can tell whether it changed without
    /// loading it. Every real ESCO import sets <see cref="Skill.LastSyncedAt"/> on all active ESCO
    /// skills in its transaction (EscoDatabaseSync), so <see cref="LastSyncedAt"/> changes with every
    /// import. The counts and the highest id catch rows added or removed in any other way.
    /// </summary>
    public sealed record SkillGraphStamp(
        int SkillCount,
        int MaxSkillId,
        DateTime? LastSyncedAt,
        int HierarchyCount,
        int RelationCount);

    /// <summary>Reads the skill graph from the database. Scoped: it uses the request's DbContext.</summary>
    public interface ISkillGraphSource
    {
        Task<SkillGraphStamp> GetStampAsync(CancellationToken cancellationToken);

        Task<SkillGraphData> LoadAsync(CancellationToken cancellationToken);
    }

    public sealed class EfSkillGraphSource : ISkillGraphSource
    {
        private readonly ApplicationDbContext _db;

        public EfSkillGraphSource(ApplicationDbContext db)
        {
            _db = db;
        }

        // Five small aggregate queries, about once a minute (SkillGraphCacheOptions.CheckInterval).
        public async Task<SkillGraphStamp> GetStampAsync(CancellationToken cancellationToken)
        {
            var skillCount = await _db.Skills.CountAsync(cancellationToken);
            var maxSkillId = await _db.Skills.MaxAsync(s => (int?)s.SkillId, cancellationToken) ?? 0;
            var lastSyncedAt = await _db.Skills.MaxAsync(s => s.LastSyncedAt, cancellationToken);
            var hierarchyCount = await _db.SkillHierarchy.CountAsync(cancellationToken);
            var relationCount = await _db.SkillRelations.CountAsync(cancellationToken);
            return new SkillGraphStamp(skillCount, maxSkillId, lastSyncedAt, hierarchyCount, relationCount);
        }

        // ALL skills: groups, disabled and inactive ones too. Groups and disabled skills carry the
        // hierarchy (a sibling match runs through a parent that may itself be disabled), and existing
        // user and project skills keep matching after they're disabled (design doc, PR 3 decision 1).
        // Only id, name and kind are read: a few MB for the full ESCO catalogue.
        public async Task<SkillGraphData> LoadAsync(CancellationToken cancellationToken)
        {
            var skills = await _db.Skills.AsNoTracking()
                .Select(s => new SkillGraphRow(s.SkillId, s.Name, s.Kind))
                .ToListAsync(cancellationToken);

            var hierarchy = await _db.SkillHierarchy.AsNoTracking()
                .Select(h => new SkillGraphHierarchyRow(h.ParentSkillId, h.ChildSkillId))
                .ToListAsync(cancellationToken);

            var relations = await _db.SkillRelations.AsNoTracking()
                .Select(r => new SkillGraphRelationRow(r.FromSkillId, r.ToSkillId, r.Type))
                .ToListAsync(cancellationToken);

            return new SkillGraphData(skills, hierarchy, relations);
        }
    }
}
