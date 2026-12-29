namespace ehb_connect.Esco
{
    // What is in the database now: ESCO rows only, keyed by URI. EhB skills and links that involve
    // them are never part of the snapshot, so the importer cannot touch them. IsEnabled (curation)
    // isn't part of it either, so the importer cannot change it.

    public sealed record ExistingSkill(
        int SkillId,
        string Uri,
        string Name,
        string? NameNl,
        string? Description,
        CatalogueKind Kind,
        CatalogueSkillType? SkillType,
        CatalogueReuseLevel? ReuseLevel,
        bool IsActive);

    public sealed record ExistingOccupation(int OccupationId, string Uri, string Name, string? NameNl, bool IsActive);

    public sealed record ExistingLabel(int SkillLabelId, string SkillUri, string Language, string Label, bool IsPreferred);

    public sealed class CatalogueSnapshot
    {
        public static CatalogueSnapshot Empty { get; } = new();

        public IReadOnlyList<ExistingSkill> Skills { get; init; } = [];
        public IReadOnlyList<CatalogueHierarchyLink> Hierarchy { get; init; } = [];
        public IReadOnlyList<CatalogueRelation> Relations { get; init; } = [];
        public IReadOnlyList<ExistingLabel> Labels { get; init; } = [];
        public IReadOnlyList<CatalogueCollection> Collections { get; init; } = [];
        public IReadOnlyList<ExistingOccupation> Occupations { get; init; } = [];
        public IReadOnlyList<CatalogueOccupationSkill> OccupationSkills { get; init; } = [];
    }

    /// <summary>An existing row whose ESCO data changed.</summary>
    public sealed record RowChange<TExisting, TDesired>(TExisting Existing, TDesired Desired);

    /// <summary>Changes to one link table: rows to add, rows ESCO dropped, rows whose details changed.</summary>
    public sealed record LinkChanges<TDesired, TExisting>(
        IReadOnlyList<TDesired> Added,
        IReadOnlyList<TExisting> Removed,
        IReadOnlyList<RowChange<TExisting, TDesired>> Changed);

    /// <summary>
    /// Inserts, updates and deactivations for skills or occupations. Kept: active rows whose item was
    /// in the response but had to be skipped, so they are neither updated nor deactivated.
    /// </summary>
    public sealed record ItemChanges<TDesired, TExisting>(
        IReadOnlyList<TDesired> Inserted,
        IReadOnlyList<RowChange<TExisting, TDesired>> Updated,
        IReadOnlyList<TExisting> Deactivated,
        IReadOnlyList<TExisting> Kept,
        int Unchanged);

    public sealed class EscoSyncPlan
    {
        public required ItemChanges<CatalogueSkill, ExistingSkill> Skills { get; init; }
        public required LinkChanges<CatalogueHierarchyLink, CatalogueHierarchyLink> Hierarchy { get; init; }
        public required LinkChanges<CatalogueRelation, CatalogueRelation> Relations { get; init; }
        public required LinkChanges<CatalogueLabel, ExistingLabel> Labels { get; init; }
        public required LinkChanges<CatalogueCollection, CatalogueCollection> Collections { get; init; }
        public required ItemChanges<CatalogueOccupation, ExistingOccupation> Occupations { get; init; }
        public required LinkChanges<CatalogueOccupationSkill, CatalogueOccupationSkill> OccupationSkills { get; init; }

        /// <summary>Set when the plan must not be applied (a guard tripped). Names every table over the limit.</summary>
        public string? BlockedReason { get; init; }

        public bool IsBlocked => BlockedReason is not null;

        /// <summary>One line per item that was in the response but had to be skipped.</summary>
        public required IReadOnlyList<string> Warnings { get; init; }
    }

    /// <summary>
    /// Compares the ESCO catalogue with the database and decides what to change. Pure: no database,
    /// so every rule is unit-tested. Rules:
    /// <list type="bullet">
    /// <item>New URI → insert (the applier sets IsActive = true, IsEnabled = false).</item>
    /// <item>Known URI → update when the ESCO data changed, reactivate when it was inactive.</item>
    /// <item>Active URI that isn't in the response at all → deactivate. Skills and occupations are never deleted.</item>
    /// <item>URI in the response, but skipped as invalid → keeps its current state, links included, with a warning.</item>
    /// <item>Link tables mirror ESCO: new links are added, links ESCO dropped are removed.</item>
    /// <item>Deactivating more than the allowed share of the skills or occupations, or deleting more
    /// than that share of one link table, blocks the plan (a broken download must not switch off or
    /// empty the catalogue), unless the run explicitly allows it.</item>
    /// </list>
    /// </summary>
    public static class EscoSyncPlanner
    {
        public static EscoSyncPlan Plan(
            EscoCatalogue catalogue,
            CatalogueSnapshot snapshot,
            double maxLossFraction,
            bool allowMassDeactivation = false,
            bool allowMassDeletion = false)
        {
            ArgumentNullException.ThrowIfNull(catalogue);
            ArgumentNullException.ThrowIfNull(snapshot);
            ArgumentOutOfRangeException.ThrowIfLessThan(maxLossFraction, 0);

            // The builder left out skipped items and all their links; that must not look like ESCO dropped them.
            var skippedUris = catalogue.Skipped.Select(s => s.Uri).ToHashSet(StringComparer.OrdinalIgnoreCase);
            bool Skipped(string uri) => skippedUris.Contains(uri);

            var skills = DiffItems(
                catalogue.Skills, snapshot.Skills, s => s.Uri, s => s.Uri, s => s.IsActive, SameSkill, Skipped);
            var occupations = DiffItems(
                catalogue.Occupations, snapshot.Occupations, o => o.Uri, o => o.Uri, o => o.IsActive, SameOccupation, Skipped);

            var hierarchy = DiffLinks(
                catalogue.Hierarchy, snapshot.Hierarchy,
                h => Key(h.ParentUri, h.ChildUri), h => Key(h.ParentUri, h.ChildUri),
                (existing, desired) => existing.Type == desired.Type,
                keep: h => Skipped(h.ParentUri) || Skipped(h.ChildUri));

            var relations = DiffLinks(
                catalogue.Relations, snapshot.Relations,
                r => Key(r.FromUri, r.ToUri), r => Key(r.FromUri, r.ToUri),
                (existing, desired) => existing.IsEssential == desired.IsEssential,
                keep: r => Skipped(r.FromUri) || Skipped(r.ToUri));

            // Same key, ignoring case; a change in case or in preferred/alternative updates the row.
            var labels = DiffLinks(
                catalogue.Labels, snapshot.Labels,
                l => Key(l.SkillUri, l.Language, l.Label), l => Key(l.SkillUri, l.Language, l.Label),
                (existing, desired) => existing.Label == desired.Label && existing.IsPreferred == desired.IsPreferred,
                keep: l => Skipped(l.SkillUri));

            // The collection name is part of the key, so there is nothing to update in place.
            var collections = DiffLinks(
                catalogue.Collections, snapshot.Collections,
                c => Key(c.SkillUri, c.Collection), c => Key(c.SkillUri, c.Collection),
                (_, _) => true,
                keep: c => Skipped(c.SkillUri));

            var occupationSkills = DiffLinks(
                catalogue.OccupationSkills, snapshot.OccupationSkills,
                os => Key(os.OccupationUri, os.SkillUri), os => Key(os.OccupationUri, os.SkillUri),
                (existing, desired) => existing.IsEssential == desired.IsEssential,
                keep: os => Skipped(os.OccupationUri) || Skipped(os.SkillUri));

            // Every table over the limit is named, so nobody overrides a guard after seeing only the first one.
            var problems = new List<string>();
            void Guard(string action, string what, int lost, int current, string overrideOption)
            {
                if (lost > current * maxLossFraction)
                {
                    problems.Add(
                        $"The import would {action} {lost} of {current} {what} (more than {maxLossFraction:P0}). " +
                        $"Download everything again with --refresh; if ESCO really dropped them, add {overrideOption}.");
                }
            }

            if (!allowMassDeactivation)
            {
                const string option = "--allow-mass-deactivation";
                Guard("deactivate", "active ESCO skills", skills.Deactivated.Count, snapshot.Skills.Count(s => s.IsActive), option);
                Guard("deactivate", "active ESCO occupations", occupations.Deactivated.Count, snapshot.Occupations.Count(o => o.IsActive), option);
            }
            if (!allowMassDeletion)
            {
                const string option = "--allow-mass-deletion";
                Guard("delete", "ESCO hierarchy links", hierarchy.Removed.Count, snapshot.Hierarchy.Count, option);
                Guard("delete", "ESCO skill relations", relations.Removed.Count, snapshot.Relations.Count, option);
                Guard("delete", "ESCO labels", labels.Removed.Count, snapshot.Labels.Count, option);
                Guard("delete", "ESCO collection memberships", collections.Removed.Count, snapshot.Collections.Count, option);
                Guard("delete", "ESCO occupation skills", occupationSkills.Removed.Count, snapshot.OccupationSkills.Count, option);
            }

            return new EscoSyncPlan
            {
                Skills = skills,
                Hierarchy = hierarchy,
                Relations = relations,
                Labels = labels,
                Collections = collections,
                Occupations = occupations,
                OccupationSkills = occupationSkills,
                BlockedReason = problems.Count == 0 ? null : string.Join(Environment.NewLine, problems),
                Warnings = Warnings(catalogue, snapshot),
            };
        }

        private static List<string> Warnings(EscoCatalogue catalogue, CatalogueSnapshot snapshot)
        {
            if (catalogue.Skipped.Count == 0)
            {
                return [];
            }

            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (uri, name) in snapshot.Skills.Select(s => (s.Uri, s.Name))
                         .Concat(snapshot.Occupations.Select(o => (o.Uri, o.Name))))
            {
                names.TryAdd(uri, name);
            }

            return catalogue.Skipped
                .Select(s => $"Skipped {Printable(s.Uri)}: {s.Reason}. " +
                             (names.TryGetValue(s.Uri, out var name) ? $"\"{name}\" keeps its current state." : "Not in the database, so not imported."))
                .ToList();
        }

        /// <summary>A skipped URI can be anything, so no control characters or endless text on the console.</summary>
        private static string Printable(string uri)
        {
            var clean = string.Concat(uri.Where(c => !char.IsControl(c)));
            return clean.Length <= 200 ? clean : clean[..200] + "…";
        }

        private static bool SameSkill(ExistingSkill existing, CatalogueSkill desired) =>
            existing.Name == desired.Name
            && existing.NameNl == desired.NameNl
            && existing.Description == desired.Description
            && existing.Kind == desired.Kind
            && existing.SkillType == desired.SkillType
            && existing.ReuseLevel == desired.ReuseLevel;

        private static bool SameOccupation(ExistingOccupation existing, CatalogueOccupation desired) =>
            existing.Name == desired.Name && existing.NameNl == desired.NameNl;

        private static string Key(params string[] parts) => EscoCatalogueBuilder.Key(parts);

        private static ItemChanges<TDesired, TExisting> DiffItems<TDesired, TExisting>(
            IEnumerable<TDesired> desired,
            IEnumerable<TExisting> existing,
            Func<TDesired, string> desiredUri,
            Func<TExisting, string> existingUri,
            Func<TExisting, bool> isActive,
            Func<TExisting, TDesired, bool> same,
            Func<string, bool> skipped)
        {
            var byUri = new Dictionary<string, TExisting>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in existing)
            {
                byUri.TryAdd(existingUri(row), row);
            }

            var inserted = new List<TDesired>();
            var updated = new List<RowChange<TExisting, TDesired>>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var unchanged = 0;

            foreach (var item in desired)
            {
                var uri = desiredUri(item);
                if (!seen.Add(uri))
                {
                    continue; // the builder already deduplicated; a repeat changes nothing
                }

                if (!byUri.TryGetValue(uri, out var row))
                {
                    inserted.Add(item);
                }
                else if (!isActive(row) || !same(row, item))
                {
                    updated.Add(new RowChange<TExisting, TDesired>(row, item)); // changed, or back in ESCO
                }
                else
                {
                    unchanged++;
                }
            }

            var deactivated = new List<TExisting>();
            var kept = new List<TExisting>();
            foreach (var (uri, row) in byUri)
            {
                if (!seen.Contains(uri) && isActive(row))
                {
                    (skipped(uri) ? kept : deactivated).Add(row);
                }
            }

            return new ItemChanges<TDesired, TExisting>(inserted, updated, deactivated, kept, unchanged);
        }

        private static LinkChanges<TDesired, TExisting> DiffLinks<TDesired, TExisting>(
            IEnumerable<TDesired> desired,
            IEnumerable<TExisting> existing,
            Func<TDesired, string> desiredKey,
            Func<TExisting, string> existingKey,
            Func<TExisting, TDesired, bool> same,
            Func<TExisting, bool> keep)
        {
            var existingByKey = new Dictionary<string, TExisting>(StringComparer.OrdinalIgnoreCase);
            var duplicates = new List<TExisting>();
            foreach (var row in existing)
            {
                if (!existingByKey.TryAdd(existingKey(row), row))
                {
                    duplicates.Add(row); // can't happen with the unique keys, but never keep two
                }
            }

            var added = new List<TDesired>();
            var changed = new List<RowChange<TExisting, TDesired>>();
            var matched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in desired)
            {
                var key = desiredKey(item);
                if (!matched.Add(key))
                {
                    continue;
                }

                if (existingByKey.TryGetValue(key, out var row))
                {
                    if (!same(row, item))
                    {
                        changed.Add(new RowChange<TExisting, TDesired>(row, item));
                    }
                }
                else
                {
                    added.Add(item);
                }
            }

            var removed = existingByKey
                .Where(pair => !matched.Contains(pair.Key) && !keep(pair.Value))
                .Select(pair => pair.Value)
                .Concat(duplicates)
                .ToList();

            return new LinkChanges<TDesired, TExisting>(added, removed, changed);
        }
    }
}
