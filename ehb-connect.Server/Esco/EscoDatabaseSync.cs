using System.Linq.Expressions;
using ehb_connect.Esco;
using ehb_connect.Server.Data;
using ehb_connect.Server.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ehb_connect.Server.Esco
{
    /// <summary>
    /// The database side of the ESCO import: reads the ESCO part of the catalogue as a
    /// <see cref="CatalogueSnapshot"/>, and applies an <see cref="EscoSyncPlan"/> to it.
    /// All decisions are made by <see cref="EscoSyncPlanner"/>; this class only translates them to EF.
    /// </summary>
    public sealed class EscoDatabaseSync
    {
        /// <summary>Rows per SaveChanges; the change tracker is cleared after each chunk.</summary>
        private const int ChunkSize = 2000;

        /// <summary>IDs per IN (...) list, well below SQL Server's 2,100 parameter limit.</summary>
        private const int MaxIdsPerQuery = 1000;

        private readonly ApplicationDbContext _db;
        private readonly Action<string>? _log;

        public EscoDatabaseSync(ApplicationDbContext db, Action<string>? log = null)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _log = log;
        }

        /// <summary>
        /// ESCO rows only. Links that involve an EhB skill are left out, so the import never touches
        /// them. IsEnabled isn't read: the importer has no say over curation.
        /// </summary>
        public async Task<CatalogueSnapshot> LoadSnapshotAsync(CancellationToken cancellationToken)
        {
            var skillRows = await _db.Skills.AsNoTracking()
                .Where(s => s.Source == SkillSource.Esco && s.EscoUri != null)
                .Select(s => new { s.SkillId, s.EscoUri, s.Name, s.NameNl, s.Description, s.Kind, s.EscoSkillType, s.ReuseLevel, s.IsActive })
                .ToListAsync(cancellationToken);

            var skills = skillRows
                .Select(s => new ExistingSkill(
                    s.SkillId, s.EscoUri!, s.Name, s.NameNl, s.Description,
                    EscoEntityMapping.ToCatalogue(s.Kind),
                    EscoEntityMapping.ToCatalogue(s.EscoSkillType),
                    EscoEntityMapping.ToCatalogue(s.ReuseLevel),
                    s.IsActive))
                .ToList();
            var skillUri = skills.ToDictionary(s => s.SkillId, s => s.Uri);

            var hierarchy = (await _db.SkillHierarchy.AsNoTracking()
                    .Select(h => new { h.ParentSkillId, h.ChildSkillId, h.Type })
                    .ToListAsync(cancellationToken))
                .Where(h => skillUri.ContainsKey(h.ParentSkillId) && skillUri.ContainsKey(h.ChildSkillId))
                .Select(h => new CatalogueHierarchyLink(
                    skillUri[h.ParentSkillId], skillUri[h.ChildSkillId], EscoEntityMapping.ToCatalogue(h.Type)))
                .ToList();

            var relations = (await _db.SkillRelations.AsNoTracking()
                    .Select(r => new { r.FromSkillId, r.ToSkillId, r.Type })
                    .ToListAsync(cancellationToken))
                .Where(r => skillUri.ContainsKey(r.FromSkillId) && skillUri.ContainsKey(r.ToSkillId))
                .Select(r => new CatalogueRelation(
                    skillUri[r.FromSkillId], skillUri[r.ToSkillId], EscoEntityMapping.IsEssential(r.Type)))
                .ToList();

            var labels = (await _db.SkillLabels.AsNoTracking()
                    .Select(l => new { l.SkillLabelId, l.SkillId, l.Language, l.Label, l.IsPreferred })
                    .ToListAsync(cancellationToken))
                .Where(l => skillUri.ContainsKey(l.SkillId))
                .Select(l => new ExistingLabel(l.SkillLabelId, skillUri[l.SkillId], l.Language, l.Label, l.IsPreferred))
                .ToList();

            var collections = (await _db.SkillCollections.AsNoTracking()
                    .Select(c => new { c.SkillId, c.Collection })
                    .ToListAsync(cancellationToken))
                .Where(c => skillUri.ContainsKey(c.SkillId))
                .Select(c => new CatalogueCollection(skillUri[c.SkillId], c.Collection))
                .ToList();

            var occupations = await _db.Occupations.AsNoTracking()
                .Select(o => new ExistingOccupation(o.OccupationId, o.EscoUri, o.Name, o.NameNl, o.IsActive))
                .ToListAsync(cancellationToken);
            var occupationUri = occupations.ToDictionary(o => o.OccupationId, o => o.Uri);

            var occupationSkills = (await _db.OccupationSkills.AsNoTracking()
                    .Select(os => new { os.OccupationId, os.SkillId, os.IsEssential })
                    .ToListAsync(cancellationToken))
                .Where(os => occupationUri.ContainsKey(os.OccupationId) && skillUri.ContainsKey(os.SkillId))
                .Select(os => new CatalogueOccupationSkill(occupationUri[os.OccupationId], skillUri[os.SkillId], os.IsEssential))
                .ToList();

            return new CatalogueSnapshot
            {
                Skills = skills,
                Hierarchy = hierarchy,
                Relations = relations,
                Labels = labels,
                Collections = collections,
                Occupations = occupations,
                OccupationSkills = occupationSkills,
            };
        }

        /// <summary>
        /// Applies the plan in one transaction, in the agreed order: skills/groups → hierarchy →
        /// relations → labels → collections → occupations → occupation skills. If anything fails,
        /// the transaction rolls back and the old catalogue stays as it was.
        /// </summary>
        public async Task ApplyAsync(
            EscoSyncPlan plan, CatalogueSnapshot snapshot, DateTime syncedAtUtc, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(plan);
            ArgumentNullException.ThrowIfNull(snapshot);
            if (plan.IsBlocked)
            {
                throw new InvalidOperationException(plan.BlockedReason);
            }

            // We mark every change ourselves, so automatic change detection (slow with 100k+
            // tracked rows) is switched off for the run.
            var autoDetect = _db.ChangeTracker.AutoDetectChangesEnabled;
            _db.ChangeTracker.AutoDetectChangesEnabled = false;
            try
            {
                await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

                var skillIds = await ApplySkillsAsync(plan.Skills, snapshot, syncedAtUtc, cancellationToken);
                int SkillId(string uri) => Lookup(skillIds, uri, "skill");

                await ApplyLinksAsync("hierarchy", plan.Hierarchy,
                    add: link => _db.SkillHierarchy.Add(new SkillHierarchy
                    {
                        ParentSkillId = SkillId(link.ParentUri),
                        ChildSkillId = SkillId(link.ChildUri),
                        Type = EscoEntityMapping.ToModel(link.Type),
                    }),
                    remove: link => _db.SkillHierarchy.Remove(new SkillHierarchy
                    {
                        ParentSkillId = SkillId(link.ParentUri),
                        ChildSkillId = SkillId(link.ChildUri),
                    }),
                    change: c => SetModified(
                        _db.SkillHierarchy.Attach(new SkillHierarchy
                        {
                            ParentSkillId = SkillId(c.Existing.ParentUri),
                            ChildSkillId = SkillId(c.Existing.ChildUri),
                        }),
                        h => h.Type, EscoEntityMapping.ToModel(c.Desired.Type)),
                    cancellationToken);

                await ApplyLinksAsync("relations", plan.Relations,
                    add: r => _db.SkillRelations.Add(new SkillRelation
                    {
                        FromSkillId = SkillId(r.FromUri),
                        ToSkillId = SkillId(r.ToUri),
                        Type = EscoEntityMapping.ToModel(r.IsEssential),
                    }),
                    remove: r => _db.SkillRelations.Remove(new SkillRelation
                    {
                        FromSkillId = SkillId(r.FromUri),
                        ToSkillId = SkillId(r.ToUri),
                    }),
                    change: c => SetModified(
                        _db.SkillRelations.Attach(new SkillRelation
                        {
                            FromSkillId = SkillId(c.Existing.FromUri),
                            ToSkillId = SkillId(c.Existing.ToUri),
                        }),
                        r => r.Type, EscoEntityMapping.ToModel(c.Desired.IsEssential)),
                    cancellationToken);

                await ApplyLinksAsync("labels", plan.Labels,
                    add: l => _db.SkillLabels.Add(new SkillLabel
                    {
                        SkillId = SkillId(l.SkillUri),
                        Language = l.Language,
                        Label = l.Label,
                        IsPreferred = l.IsPreferred,
                    }),
                    remove: l => _db.SkillLabels.Remove(new SkillLabel { SkillLabelId = l.SkillLabelId }),
                    change: c =>
                    {
                        var entry = _db.SkillLabels.Attach(new SkillLabel { SkillLabelId = c.Existing.SkillLabelId });
                        SetModified(entry, l => l.Label, c.Desired.Label);
                        SetModified(entry, l => l.IsPreferred, c.Desired.IsPreferred);
                    },
                    cancellationToken);

                await ApplyLinksAsync("collections", plan.Collections,
                    add: c => _db.SkillCollections.Add(new SkillCollection
                    {
                        SkillId = SkillId(c.SkillUri),
                        Collection = c.Collection,
                    }),
                    remove: c => _db.SkillCollections.Remove(new SkillCollection
                    {
                        SkillId = SkillId(c.SkillUri),
                        Collection = c.Collection,
                    }),
                    change: _ => { },
                    cancellationToken);

                var occupationIds = await ApplyOccupationsAsync(plan.Occupations, snapshot, syncedAtUtc, cancellationToken);
                int OccupationId(string uri) => Lookup(occupationIds, uri, "occupation");

                await ApplyLinksAsync("occupation skills", plan.OccupationSkills,
                    add: os => _db.OccupationSkills.Add(new OccupationSkill
                    {
                        OccupationId = OccupationId(os.OccupationUri),
                        SkillId = SkillId(os.SkillUri),
                        IsEssential = os.IsEssential,
                    }),
                    remove: os => _db.OccupationSkills.Remove(new OccupationSkill
                    {
                        OccupationId = OccupationId(os.OccupationUri),
                        SkillId = SkillId(os.SkillUri),
                    }),
                    change: c => SetModified(
                        _db.OccupationSkills.Attach(new OccupationSkill
                        {
                            OccupationId = OccupationId(c.Existing.OccupationUri),
                            SkillId = SkillId(c.Existing.SkillUri),
                        }),
                        os => os.IsEssential, c.Desired.IsEssential),
                    cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            finally
            {
                _db.ChangeTracker.Clear();
                _db.ChangeTracker.AutoDetectChangesEnabled = autoDetect;
            }
        }

        /// <returns>The SkillId of every ESCO skill, by URI (existing and new).</returns>
        private async Task<Dictionary<string, int>> ApplySkillsAsync(
            ItemChanges<CatalogueSkill, ExistingSkill> changes,
            CatalogueSnapshot snapshot,
            DateTime syncedAtUtc,
            CancellationToken cancellationToken)
        {
            var ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var existing in snapshot.Skills)
            {
                ids.TryAdd(existing.Uri, existing.SkillId);
            }

            var inserted = new List<Skill>(changes.Inserted.Count);
            await SaveInChunksAsync(changes.Inserted, skill =>
            {
                var entity = new Skill
                {
                    EscoUri = skill.Uri,
                    Name = skill.Name,
                    NameNl = skill.NameNl,
                    Description = skill.Description,
                    Kind = EscoEntityMapping.ToModel(skill.Kind),
                    EscoSkillType = EscoEntityMapping.ToModel(skill.SkillType),
                    ReuseLevel = EscoEntityMapping.ToModel(skill.ReuseLevel),
                    Source = SkillSource.Esco,
                    IsActive = true,
                    IsEnabled = false, // curation is a dev decision, never the importer's
                    LastSyncedAt = syncedAtUtc,
                };
                _db.Skills.Add(entity);
                inserted.Add(entity);
            }, cancellationToken);
            foreach (var entity in inserted)
            {
                ids[entity.EscoUri!] = entity.SkillId;
            }

            // Only the synced columns are written; IsEnabled and Source are never part of the UPDATE.
            await SaveInChunksAsync(changes.Updated, change =>
            {
                var entry = _db.Skills.Attach(new Skill { SkillId = change.Existing.SkillId });
                SetModified(entry, s => s.Name, change.Desired.Name);
                SetModified(entry, s => s.NameNl, change.Desired.NameNl);
                SetModified(entry, s => s.Description, change.Desired.Description);
                SetModified(entry, s => s.Kind, EscoEntityMapping.ToModel(change.Desired.Kind));
                SetModified(entry, s => s.EscoSkillType, EscoEntityMapping.ToModel(change.Desired.SkillType));
                SetModified(entry, s => s.ReuseLevel, EscoEntityMapping.ToModel(change.Desired.ReuseLevel));
                SetModified(entry, s => s.IsActive, true);
            }, cancellationToken);

            // Gone from ESCO: deactivated, never deleted (UserSkill and ProjectSkill rows keep working).
            foreach (var chunk in changes.Deactivated.Select(s => s.SkillId).Chunk(MaxIdsPerQuery))
            {
                await _db.Skills
                    .Where(s => chunk.Contains(s.SkillId))
                    .ExecuteUpdateAsync(set => set.SetProperty(s => s.IsActive, false), cancellationToken);
            }

            // Every skill ESCO still has was seen in this run.
            await _db.Skills
                .Where(s => s.Source == SkillSource.Esco && s.IsActive)
                .ExecuteUpdateAsync(set => set.SetProperty(s => s.LastSyncedAt, syncedAtUtc), cancellationToken);

            _log?.Invoke(
                $"skills/groups: {changes.Inserted.Count} inserted, {changes.Updated.Count} updated, {changes.Deactivated.Count} deactivated");
            return ids;
        }

        /// <returns>The OccupationId of every occupation, by URI (existing and new).</returns>
        private async Task<Dictionary<string, int>> ApplyOccupationsAsync(
            ItemChanges<CatalogueOccupation, ExistingOccupation> changes,
            CatalogueSnapshot snapshot,
            DateTime syncedAtUtc,
            CancellationToken cancellationToken)
        {
            var ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var existing in snapshot.Occupations)
            {
                ids.TryAdd(existing.Uri, existing.OccupationId);
            }

            var inserted = new List<Occupation>(changes.Inserted.Count);
            await SaveInChunksAsync(changes.Inserted, occupation =>
            {
                var entity = new Occupation
                {
                    EscoUri = occupation.Uri,
                    Name = occupation.Name,
                    NameNl = occupation.NameNl,
                    IsActive = true,
                    LastSyncedAt = syncedAtUtc,
                };
                _db.Occupations.Add(entity);
                inserted.Add(entity);
            }, cancellationToken);
            foreach (var entity in inserted)
            {
                ids[entity.EscoUri] = entity.OccupationId;
            }

            await SaveInChunksAsync(changes.Updated, change =>
            {
                var entry = _db.Occupations.Attach(new Occupation { OccupationId = change.Existing.OccupationId });
                SetModified(entry, o => o.Name, change.Desired.Name);
                SetModified(entry, o => o.NameNl, change.Desired.NameNl);
                SetModified(entry, o => o.IsActive, true);
            }, cancellationToken);

            foreach (var chunk in changes.Deactivated.Select(o => o.OccupationId).Chunk(MaxIdsPerQuery))
            {
                await _db.Occupations
                    .Where(o => chunk.Contains(o.OccupationId))
                    .ExecuteUpdateAsync(set => set.SetProperty(o => o.IsActive, false), cancellationToken);
            }

            await _db.Occupations
                .Where(o => o.IsActive)
                .ExecuteUpdateAsync(set => set.SetProperty(o => o.LastSyncedAt, syncedAtUtc), cancellationToken);

            _log?.Invoke(
                $"occupations: {changes.Inserted.Count} inserted, {changes.Updated.Count} updated, {changes.Deactivated.Count} deactivated");
            return ids;
        }

        /// <summary>Removed rows first, then changed, then added.</summary>
        private async Task ApplyLinksAsync<TDesired, TExisting>(
            string name,
            LinkChanges<TDesired, TExisting> changes,
            Action<TDesired> add,
            Action<TExisting> remove,
            Action<RowChange<TExisting, TDesired>> change,
            CancellationToken cancellationToken)
        {
            await SaveInChunksAsync(changes.Removed, remove, cancellationToken);
            await SaveInChunksAsync(changes.Changed, change, cancellationToken);
            await SaveInChunksAsync(changes.Added, add, cancellationToken);
            _log?.Invoke($"{name}: {changes.Added.Count} added, {changes.Changed.Count} changed, {changes.Removed.Count} removed");
        }

        private async Task SaveInChunksAsync<T>(IReadOnlyList<T> items, Action<T> stage, CancellationToken cancellationToken)
        {
            for (var start = 0; start < items.Count; start += ChunkSize)
            {
                var end = Math.Min(start + ChunkSize, items.Count);
                for (var i = start; i < end; i++)
                {
                    stage(items[i]);
                }
                await _db.SaveChangesAsync(cancellationToken);
                _db.ChangeTracker.Clear();
            }
        }

        private static void SetModified<TEntity, TProperty>(
            EntityEntry<TEntity> entry, Expression<Func<TEntity, TProperty>> property, TProperty value)
            where TEntity : class
        {
            var propertyEntry = entry.Property(property);
            propertyEntry.CurrentValue = value;
            propertyEntry.IsModified = true;
        }

        private static int Lookup(Dictionary<string, int> ids, string uri, string what) =>
            ids.TryGetValue(uri, out var id)
                ? id
                : throw new InvalidOperationException($"No {what} row for {uri}; the plan and the database disagree.");
    }
}
