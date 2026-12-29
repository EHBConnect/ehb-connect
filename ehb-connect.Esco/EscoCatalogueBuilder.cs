using System.Text;

namespace ehb_connect.Esco
{
    /// <summary>
    /// Turns the three downloaded listings into one deduplicated <see cref="EscoCatalogue"/>.
    ///
    /// ESCO stores every relationship on both ends (A broaderSkill B and B narrowerSkill A;
    /// A hasEssentialSkill B and B isEssentialForSkill A; an occupation's skills and a skill's
    /// occupations), so links are merged into one set per table. URIs and labels are compared
    /// case-insensitively, like SQL Server's default collation, so the database's unique indexes
    /// never see two values the builder thought were different.
    /// </summary>
    public static class EscoCatalogueBuilder
    {
        public const string EscoUriPrefix = "http://data.europa.eu/esco/";

        // Column sizes of the Server entities.
        public const int MaxUriLength = 512;
        public const int MaxNameLength = 256;
        public const int MaxLabelLength = 256;
        public const int MaxCollectionLength = 100;
        public const int MaxDescriptionLength = 4000;

        /// <summary>
        /// Schemes that describe ESCO's structure rather than a curated collection, so they are not
        /// stored as collections. Everything else (Digital, Green, Research, Language, ...) is.
        /// </summary>
        public static readonly IReadOnlySet<string> StructuralSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "http://data.europa.eu/esco/concept-scheme/member-skills",
            "http://data.europa.eu/esco/concept-scheme/skills",
            "http://data.europa.eu/esco/concept-scheme/skills-hierarchy",
            "http://data.europa.eu/esco/concept-scheme/isced-f",
        };

        public static EscoCatalogue Build(
            IEnumerable<EscoConcept> skills,
            IEnumerable<EscoConcept> groups,
            IEnumerable<EscoConcept> occupations)
        {
            ArgumentNullException.ThrowIfNull(skills);
            ArgumentNullException.ThrowIfNull(groups);
            ArgumentNullException.ThrowIfNull(occupations);

            var builder = new Builder();

            // Skills before groups: a URI in both listings is kept as a skill.
            builder.AddItems(skills, CatalogueKind.Skill);
            builder.AddItems(groups, CatalogueKind.Group);
            builder.AddOccupations(occupations);

            builder.AddHierarchy();
            builder.AddRelations();
            builder.AddLabels();
            builder.AddCollections();
            builder.AddOccupationSkills();

            return builder.ToCatalogue();
        }

        /// <summary>Trimmed, Unicode-normalised text, or null when nothing is left.</summary>
        internal static string? Clean(string? text)
        {
            if (text is null)
            {
                return null;
            }
            var cleaned = text.Normalize(NormalizationForm.FormC).Trim();
            return cleaned.Length == 0 ? null : cleaned;
        }

        internal static bool IsValidUri(string uri) =>
            uri.Length <= MaxUriLength
            && uri.StartsWith(EscoUriPrefix, StringComparison.Ordinal)
            && Uri.TryCreate(uri, UriKind.Absolute, out _);

        /// <summary>Why an item can't be imported, or null when it can.</summary>
        internal static string? SkipReason(EscoConcept concept) =>
            !IsValidUri(concept.Uri) ? "not a valid ESCO URI"
            : Clean(concept.PreferredLabel("en")) is null ? "no English name"
            : null;

        /// <summary>One string key for a tuple, compared case-insensitively.</summary>
        internal static string Key(params string[] parts) => string.Join('\u001F', parts);

        private sealed class Builder
        {
            private readonly EscoCatalogueReport _report = new();

            private readonly Dictionary<string, CatalogueSkill> _skillsByUri = new(StringComparer.OrdinalIgnoreCase);
            private readonly List<CatalogueSkill> _skills = [];
            private readonly List<EscoConcept> _skillConcepts = [];

            private readonly Dictionary<string, CatalogueOccupation> _occupationsByUri = new(StringComparer.OrdinalIgnoreCase);
            private readonly List<CatalogueOccupation> _occupations = [];
            private readonly List<EscoConcept> _occupationConcepts = [];

            private readonly List<CatalogueSkippedItem> _skipped = [];

            private readonly Dictionary<string, CatalogueHierarchyLink> _hierarchy = new(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, CatalogueRelation> _relations = new(StringComparer.OrdinalIgnoreCase);
            private readonly List<CatalogueLabel> _labels = [];
            private readonly Dictionary<string, CatalogueCollection> _collections = new(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, int> _collectionCounts = new(StringComparer.OrdinalIgnoreCase);
            private readonly Dictionary<string, CatalogueOccupationSkill> _occupationSkills = new(StringComparer.OrdinalIgnoreCase);

            public void AddItems(IEnumerable<EscoConcept> concepts, CatalogueKind kind)
            {
                foreach (var concept in concepts)
                {
                    if (SkipUnusable(concept))
                    {
                        continue;
                    }

                    if (_skillsByUri.TryGetValue(concept.Uri, out var existing))
                    {
                        if (existing.Kind != kind)
                        {
                            _report.GroupSkillConflicts++;
                        }
                        else
                        {
                            _report.DuplicateItems++;
                        }
                        continue;
                    }

                    var skill = new CatalogueSkill(
                        concept.Uri,
                        Fit(Clean(concept.PreferredLabel("en"))!, MaxNameLength),
                        FitOrNull(Clean(concept.PreferredLabel("nl")), MaxNameLength),
                        FitOrNull(Clean(concept.Description), MaxDescriptionLength),
                        kind,
                        kind == CatalogueKind.Skill ? SkillTypeOf(concept) : null,
                        kind == CatalogueKind.Skill ? ReuseLevelOf(concept) : null);

                    _skillsByUri.Add(skill.Uri, skill);
                    _skills.Add(skill);
                    _skillConcepts.Add(concept);
                }
            }

            public void AddOccupations(IEnumerable<EscoConcept> concepts)
            {
                foreach (var concept in concepts)
                {
                    if (SkipUnusable(concept))
                    {
                        continue;
                    }
                    if (_occupationsByUri.ContainsKey(concept.Uri))
                    {
                        _report.DuplicateItems++;
                        continue;
                    }

                    var occupation = new CatalogueOccupation(
                        concept.Uri,
                        Fit(Clean(concept.PreferredLabel("en"))!, MaxNameLength),
                        FitOrNull(Clean(concept.PreferredLabel("nl")), MaxNameLength));

                    _occupationsByUri.Add(occupation.Uri, occupation);
                    _occupations.Add(occupation);
                    _occupationConcepts.Add(concept);
                }
            }

            // Remembered, so the planner knows the item was in the response and doesn't take it for absent.
            private bool SkipUnusable(EscoConcept concept)
            {
                if (SkipReason(concept) is not { } reason)
                {
                    return false;
                }
                _report.SkippedItems++;
                _skipped.Add(new CatalogueSkippedItem(concept.Uri, reason));
                return true;
            }

            // Both directions of every hierarchy link end up as one (parent, child) pair.
            public void AddHierarchy()
            {
                foreach (var concept in _skillConcepts)
                {
                    foreach (var link in concept.LinksFor(EscoRel.BroaderSkill))
                    {
                        AddHierarchyLink(link.Uri, concept.Uri);
                    }
                    foreach (var link in concept.LinksFor(EscoRel.BroaderHierarchyConcept))
                    {
                        AddHierarchyLink(link.Uri, concept.Uri);
                    }
                    foreach (var link in concept.LinksFor(EscoRel.BroaderConcept))
                    {
                        AddHierarchyLink(link.Uri, concept.Uri);
                    }
                    foreach (var link in concept.LinksFor(EscoRel.NarrowerSkill))
                    {
                        AddHierarchyLink(concept.Uri, link.Uri);
                    }
                    foreach (var link in concept.LinksFor(EscoRel.NarrowerConcept))
                    {
                        AddHierarchyLink(concept.Uri, link.Uri);
                    }
                }
            }

            private void AddHierarchyLink(string parentUri, string childUri)
            {
                if (!TryResolvePair(parentUri, childUri, _skillsByUri, _skillsByUri, out var parent, out var child))
                {
                    return;
                }

                var key = Key(parent.Uri, child.Uri);
                if (_hierarchy.ContainsKey(key))
                {
                    _report.MergedLinks++;
                    return;
                }

                var type = parent.Kind == CatalogueKind.Group
                    ? CatalogueHierarchyType.BroaderGroup
                    : CatalogueHierarchyType.BroaderSkill;
                _hierarchy.Add(key, new CatalogueHierarchyLink(parent.Uri, child.Uri, type));
            }

            // "B hasEssentialSkill A" and "A isEssentialForSkill B" are the same relation: A is essential for B.
            public void AddRelations()
            {
                foreach (var concept in _skillConcepts)
                {
                    foreach (var link in concept.LinksFor(EscoRel.HasEssentialSkill))
                    {
                        AddRelation(link.Uri, concept.Uri, isEssential: true);
                    }
                    foreach (var link in concept.LinksFor(EscoRel.HasOptionalSkill))
                    {
                        AddRelation(link.Uri, concept.Uri, isEssential: false);
                    }
                    foreach (var link in concept.LinksFor(EscoRel.IsEssentialForSkill))
                    {
                        AddRelation(concept.Uri, link.Uri, isEssential: true);
                    }
                    foreach (var link in concept.LinksFor(EscoRel.IsOptionalForSkill))
                    {
                        AddRelation(concept.Uri, link.Uri, isEssential: false);
                    }
                }
            }

            private void AddRelation(string fromUri, string toUri, bool isEssential)
            {
                if (!TryResolvePair(fromUri, toUri, _skillsByUri, _skillsByUri, out var from, out var to))
                {
                    return;
                }

                var key = Key(from.Uri, to.Uri);
                if (_relations.TryGetValue(key, out var existing))
                {
                    if (existing.IsEssential == isEssential)
                    {
                        _report.MergedLinks++;
                    }
                    else
                    {
                        _report.EssentialOverOptional++;
                        _relations[key] = existing with { IsEssential = true };
                    }
                    return;
                }
                _relations.Add(key, new CatalogueRelation(from.Uri, to.Uri, isEssential));
            }

            // Preferred labels first, so a preferred label wins over an identical alternative one.
            public void AddLabels()
            {
                foreach (var concept in _skillConcepts)
                {
                    var uri = _skillsByUri[concept.Uri].Uri;
                    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    foreach (var language in EscoPageParser.Languages)
                    {
                        AddLabel(uri, language, concept.PreferredLabel(language), isPreferred: true, seen);
                    }
                    foreach (var language in EscoPageParser.Languages)
                    {
                        foreach (var label in concept.AlternativeLabelsFor(language))
                        {
                            AddLabel(uri, language, label, isPreferred: false, seen);
                        }
                    }
                }
            }

            private void AddLabel(string skillUri, string language, string? raw, bool isPreferred, HashSet<string> seen)
            {
                if (raw is null)
                {
                    return; // no label in this language: nothing to report
                }

                var label = Clean(raw);
                if (label is null || label.Length > MaxLabelLength)
                {
                    _report.SkippedLabels++;
                    return;
                }
                if (!seen.Add(Key(language, label)))
                {
                    _report.MergedLabels++;
                    return;
                }
                _labels.Add(new CatalogueLabel(skillUri, language, label, isPreferred));
            }

            public void AddCollections()
            {
                foreach (var concept in _skillConcepts)
                {
                    var uri = _skillsByUri[concept.Uri].Uri;
                    foreach (var scheme in concept.LinksFor(EscoRel.IsInScheme))
                    {
                        if (StructuralSchemes.Contains(scheme.Uri))
                        {
                            continue;
                        }

                        // By title: the Digital collection's URI is a bare UUID, and a new ESCO
                        // collection then needs no code change.
                        var name = Fit(Clean(scheme.Title) ?? LastSegment(scheme.Uri), MaxCollectionLength);
                        if (_collections.TryAdd(Key(uri, name), new CatalogueCollection(uri, name)))
                        {
                            _collectionCounts[name] = _collectionCounts.GetValueOrDefault(name) + 1;
                        }
                    }
                }
            }

            public void AddOccupationSkills()
            {
                foreach (var concept in _occupationConcepts)
                {
                    foreach (var link in concept.LinksFor(EscoRel.HasEssentialSkill))
                    {
                        AddOccupationSkill(concept.Uri, link.Uri, isEssential: true);
                    }
                    foreach (var link in concept.LinksFor(EscoRel.HasOptionalSkill))
                    {
                        AddOccupationSkill(concept.Uri, link.Uri, isEssential: false);
                    }
                }
                foreach (var concept in _skillConcepts)
                {
                    foreach (var link in concept.LinksFor(EscoRel.IsEssentialForOccupation))
                    {
                        AddOccupationSkill(link.Uri, concept.Uri, isEssential: true);
                    }
                    foreach (var link in concept.LinksFor(EscoRel.IsOptionalForOccupation))
                    {
                        AddOccupationSkill(link.Uri, concept.Uri, isEssential: false);
                    }
                }
            }

            private void AddOccupationSkill(string occupationUri, string skillUri, bool isEssential)
            {
                if (!TryResolvePair(occupationUri, skillUri, _occupationsByUri, _skillsByUri, out var occupation, out var skill))
                {
                    return;
                }

                var key = Key(occupation.Uri, skill.Uri);
                if (_occupationSkills.TryGetValue(key, out var existing))
                {
                    if (existing.IsEssential == isEssential)
                    {
                        _report.MergedLinks++;
                    }
                    else
                    {
                        _report.EssentialOverOptional++;
                        _occupationSkills[key] = existing with { IsEssential = true };
                    }
                    return;
                }
                _occupationSkills.Add(key, new CatalogueOccupationSkill(occupation.Uri, skill.Uri, isEssential));
            }

            /// <summary>Both ends must exist and differ; otherwise the link is counted and dropped.</summary>
            private bool TryResolvePair<TFrom, TTo>(
                string fromUri,
                string toUri,
                Dictionary<string, TFrom> fromItems,
                Dictionary<string, TTo> toItems,
                out TFrom from,
                out TTo to)
            {
                from = default!;
                to = default!;

                if (string.Equals(fromUri, toUri, StringComparison.OrdinalIgnoreCase))
                {
                    _report.SelfLinks++;
                    return false;
                }
                if (!fromItems.TryGetValue(fromUri, out var foundFrom) || !toItems.TryGetValue(toUri, out var foundTo))
                {
                    _report.DanglingLinks++;
                    return false;
                }

                from = foundFrom;
                to = foundTo;
                return true;
            }

            public EscoCatalogue ToCatalogue()
            {
                _report.Collections = new Dictionary<string, int>(_collectionCounts, StringComparer.OrdinalIgnoreCase);

                return new EscoCatalogue
                {
                    Skills = _skills,
                    Hierarchy = [.. _hierarchy.Values],
                    Relations = [.. _relations.Values],
                    Labels = _labels,
                    Collections = [.. _collections.Values],
                    Occupations = _occupations,
                    OccupationSkills = [.. _occupationSkills.Values],
                    // Unusable in one listing but fine in another: the good one counts.
                    Skipped = [.. _skipped.Where(s => !_skillsByUri.ContainsKey(s.Uri) && !_occupationsByUri.ContainsKey(s.Uri))],
                    Report = _report,
                };
            }

            private string Fit(string text, int maxLength)
            {
                if (text.Length <= maxLength)
                {
                    return text;
                }
                _report.TruncatedTexts++;
                var cut = char.IsHighSurrogate(text[maxLength - 1]) ? maxLength - 1 : maxLength;
                return text[..cut].TrimEnd();
            }

            private string? FitOrNull(string? text, int maxLength) => text is null ? null : Fit(text, maxLength);

            private static CatalogueSkillType? SkillTypeOf(EscoConcept concept)
            {
                var uri = concept.LinksFor(EscoRel.HasSkillType).FirstOrDefault()?.Uri;
                return uri switch
                {
                    _ when uri is null => null,
                    _ when uri.EndsWith("/skill-type/knowledge", StringComparison.Ordinal) => CatalogueSkillType.Knowledge,
                    _ when uri.EndsWith("/skill-type/skill", StringComparison.Ordinal) => CatalogueSkillType.Skill,
                    _ => null,
                };
            }

            private static CatalogueReuseLevel? ReuseLevelOf(EscoConcept concept)
            {
                var uri = concept.LinksFor(EscoRel.HasReuseLevel).FirstOrDefault()?.Uri;
                var level = uri is null ? null : LastSegment(uri);
                return level switch
                {
                    "transversal" => CatalogueReuseLevel.Transversal,
                    "cross-sector" => CatalogueReuseLevel.CrossSector,
                    "sector-specific" => CatalogueReuseLevel.SectorSpecific,
                    "occupation-specific" => CatalogueReuseLevel.OccupationSpecific,
                    _ => null,
                };
            }

            private static string LastSegment(string uri) => uri[(uri.TrimEnd('/').LastIndexOf('/') + 1)..].TrimEnd('/');
        }
    }
}
