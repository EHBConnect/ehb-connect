namespace ehb_connect.Esco
{
    /// <summary>
    /// One paged ESCO listing. The listing pages embed full records, so the whole catalogue
    /// takes about 180 requests instead of one request per skill.
    /// </summary>
    /// <param name="Name">Folder name in the cache.</param>
    /// <param name="ResourcePath">API path, relative to the base URL.</param>
    /// <param name="SchemeUri">The ESCO concept scheme that holds the items.</param>
    public sealed record EscoListing(string Name, string ResourcePath, string SchemeUri)
    {
        /// <summary>All skills and knowledge items (13,939 in v1.2.0).</summary>
        public static readonly EscoListing Skills = new(
            "skills", "resource/skill", "http://data.europa.eu/esco/concept-scheme/member-skills");

        /// <summary>The skill groups of the hierarchy (640 in v1.2.0), including the ISCED-F knowledge fields.</summary>
        public static readonly EscoListing Groups = new(
            "groups", "resource/concept", "http://data.europa.eu/esco/concept-scheme/skills-hierarchy");

        /// <summary>All occupations (3,039 in v1.2.0).</summary>
        public static readonly EscoListing Occupations = new(
            "occupations", "resource/occupation", "http://data.europa.eu/esco/concept-scheme/member-occupations");

        public static IReadOnlyList<EscoListing> All { get; } = [Skills, Groups, Occupations];

        /// <summary>
        /// Relative URL of one page. ESCO's <c>offset</c> is a page index, not an item offset:
        /// offset=2&amp;limit=100 returns items 200–299. (The API's own "next" link gets this wrong.)
        /// </summary>
        public string PageUrl(string version, int pageIndex, int pageSize) =>
            $"{ResourcePath}?isInScheme={Uri.EscapeDataString(SchemeUri)}&language=en" +
            $"&selectedVersion={Uri.EscapeDataString(version)}&offset={pageIndex}&limit={pageSize}";

        /// <summary>A cheap request that fails fast when ESCO doesn't know the version.</summary>
        public static string VersionCheckUrl(string version) =>
            $"resource/taxonomy?uri={Uri.EscapeDataString("http://data.europa.eu/esco/concept-scheme/skills")}" +
            $"&language=en&selectedVersion={Uri.EscapeDataString(version)}";
    }
}
