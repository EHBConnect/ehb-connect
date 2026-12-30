using System.Text.Json;

namespace ehb_connect.Esco
{
    /// <summary>A link from one ESCO item to another (an entry under <c>_links</c>).</summary>
    public sealed record EscoLink(string Uri, string? Title);

    /// <summary>
    /// One ESCO item (skill, group or occupation) as parsed from a listing page: English and Dutch
    /// only, and only the links the importer uses.
    /// </summary>
    public sealed record EscoConcept(
        string Uri,
        string? ClassName,
        IReadOnlyDictionary<string, string> PreferredLabels,
        IReadOnlyDictionary<string, IReadOnlyList<string>> AlternativeLabels,
        string? Description,
        IReadOnlyDictionary<string, IReadOnlyList<EscoLink>> Links)
    {
        public IReadOnlyList<EscoLink> LinksFor(string rel) =>
            Links.TryGetValue(rel, out var links) ? links : [];

        public string? PreferredLabel(string language) =>
            PreferredLabels.TryGetValue(language, out var label) ? label : null;

        public IReadOnlyList<string> AlternativeLabelsFor(string language) =>
            AlternativeLabels.TryGetValue(language, out var labels) ? labels : [];
    }

    /// <summary>One listing page: the total ESCO reports, and the items embedded in the page.</summary>
    public sealed record EscoPage(int Total, IReadOnlyList<EscoConcept> Concepts);

    /// <summary>ESCO link names (<c>_links</c> keys) the importer reads.</summary>
    public static class EscoRel
    {
        public const string BroaderSkill = "broaderSkill";
        public const string NarrowerSkill = "narrowerSkill";
        public const string BroaderHierarchyConcept = "broaderHierarchyConcept";
        public const string BroaderConcept = "broaderConcept";
        public const string NarrowerConcept = "narrowerConcept";
        public const string HasEssentialSkill = "hasEssentialSkill";
        public const string HasOptionalSkill = "hasOptionalSkill";
        public const string IsEssentialForSkill = "isEssentialForSkill";
        public const string IsOptionalForSkill = "isOptionalForSkill";
        public const string IsEssentialForOccupation = "isEssentialForOccupation";
        public const string IsOptionalForOccupation = "isOptionalForOccupation";
        public const string IsInScheme = "isInScheme";
        public const string HasSkillType = "hasSkillType";
        public const string HasReuseLevel = "hasReuseLevel";

        internal static readonly HashSet<string> Used =
        [
            BroaderSkill, NarrowerSkill, BroaderHierarchyConcept, BroaderConcept, NarrowerConcept,
            HasEssentialSkill, HasOptionalSkill, IsEssentialForSkill, IsOptionalForSkill,
            IsEssentialForOccupation, IsOptionalForOccupation, IsInScheme, HasSkillType, HasReuseLevel,
        ];
    }

    /// <summary>
    /// Parses ESCO listing pages. Each page is parsed into small records right away, so the raw
    /// JSON (1–4 MB per page, 28 languages) never has to stay in memory.
    /// </summary>
    public static class EscoPageParser
    {
        /// <summary>The languages we keep: English (Name) and Dutch (NameNl).</summary>
        public static readonly IReadOnlyList<string> Languages = ["en", "nl"];

        /// <summary>Throws <see cref="EscoFormatException"/> when the JSON isn't an ESCO listing page.</summary>
        public static EscoPage Parse(string json)
        {
            ArgumentNullException.ThrowIfNull(json);

            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(json);
            }
            catch (JsonException ex)
            {
                throw new EscoFormatException("ESCO page is not valid JSON.", ex);
            }

            using (doc)
            {
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object
                    || !root.TryGetProperty("total", out var totalElement)
                    || totalElement.ValueKind != JsonValueKind.Number // TryGetInt32 throws on non-numbers
                    || !totalElement.TryGetInt32(out var total)
                    || total < 0)
                {
                    throw new EscoFormatException("ESCO page has no valid 'total'.");
                }

                var concepts = new List<EscoConcept>();
                if (root.TryGetProperty("_embedded", out var embedded) && embedded.ValueKind == JsonValueKind.Object)
                {
                    foreach (var property in embedded.EnumerateObject())
                    {
                        // Items without a URI are skipped here; the completeness check then notices
                        // that the page is short and stops the import.
                        if (ParseConcept(property.Value) is { } concept)
                        {
                            concepts.Add(concept);
                        }
                    }
                }

                return new EscoPage(total, concepts);
            }
        }

        private static EscoConcept? ParseConcept(JsonElement item)
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var uri = GetString(item, "uri");
            if (string.IsNullOrWhiteSpace(uri))
            {
                return null;
            }

            return new EscoConcept(
                uri,
                GetString(item, "className"),
                ParsePreferredLabels(item),
                ParseAlternativeLabels(item),
                ParseDescription(item),
                ParseLinks(item));
        }

        // "preferredLabel": { "en": "SQL", "nl": "SQL", "de": ... }
        private static Dictionary<string, string> ParsePreferredLabels(JsonElement item)
        {
            var labels = new Dictionary<string, string>(StringComparer.Ordinal);
            if (item.TryGetProperty("preferredLabel", out var map) && map.ValueKind == JsonValueKind.Object)
            {
                foreach (var language in Languages)
                {
                    if (map.TryGetProperty(language, out var value) && value.ValueKind == JsonValueKind.String
                        && value.GetString() is { } label)
                    {
                        labels[language] = label;
                    }
                }
            }
            return labels;
        }

        // "alternativeLabel": { "en": ["SEQUEL", ...], "nl": [...] }
        private static Dictionary<string, IReadOnlyList<string>> ParseAlternativeLabels(JsonElement item)
        {
            var labels = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            if (item.TryGetProperty("alternativeLabel", out var map) && map.ValueKind == JsonValueKind.Object)
            {
                foreach (var language in Languages)
                {
                    if (map.TryGetProperty(language, out var values) && values.ValueKind == JsonValueKind.Array)
                    {
                        labels[language] = values.EnumerateArray()
                            .Where(v => v.ValueKind == JsonValueKind.String)
                            .Select(v => v.GetString()!)
                            .ToList();
                    }
                }
            }
            return labels;
        }

        // "description": { "en": { "literal": "...", "mimetype": "plain/text" } }
        private static string? ParseDescription(JsonElement item) =>
            item.TryGetProperty("description", out var map) && map.ValueKind == JsonValueKind.Object
            && map.TryGetProperty("en", out var en) && en.ValueKind == JsonValueKind.Object
                ? GetString(en, "literal")
                : null;

        // "_links": { "broaderSkill": [ { "uri": ..., "title": ... } ], "self": { ... } }
        // ESCO uses an array for most links and a single object for some: both are accepted.
        private static Dictionary<string, IReadOnlyList<EscoLink>> ParseLinks(JsonElement item)
        {
            var links = new Dictionary<string, IReadOnlyList<EscoLink>>(StringComparer.Ordinal);
            if (!item.TryGetProperty("_links", out var map) || map.ValueKind != JsonValueKind.Object)
            {
                return links;
            }

            foreach (var rel in map.EnumerateObject())
            {
                if (!EscoRel.Used.Contains(rel.Name))
                {
                    continue;
                }

                var parsed = new List<EscoLink>();
                if (rel.Value.ValueKind == JsonValueKind.Array)
                {
                    foreach (var entry in rel.Value.EnumerateArray())
                    {
                        AddLink(entry, parsed);
                    }
                }
                else
                {
                    AddLink(rel.Value, parsed);
                }
                links[rel.Name] = parsed;
            }
            return links;
        }

        private static void AddLink(JsonElement entry, List<EscoLink> target)
        {
            if (entry.ValueKind == JsonValueKind.Object && GetString(entry, "uri") is { Length: > 0 } uri)
            {
                target.Add(new EscoLink(uri, GetString(entry, "title")));
            }
        }

        private static string? GetString(JsonElement element, string property) =>
            element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
    }
}
