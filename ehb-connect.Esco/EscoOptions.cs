using System.Text.RegularExpressions;

namespace ehb_connect.Esco
{
    /// <summary>
    /// Settings for the ESCO importer (configuration section <c>Esco</c>). The defaults are the
    /// values agreed in docs/features/skills-model-design.md; normally only <see cref="Version"/>
    /// and <see cref="CacheDirectory"/> are ever set.
    /// </summary>
    public sealed partial class EscoOptions
    {
        public const string SectionName = "Esco";

        /// <summary>Hard upper bound for <see cref="MaxConcurrentRequests"/>: we stay polite to ESCO.</summary>
        public const int ConcurrencyLimit = 4;

        /// <summary>ESCO REST API. Must be https.</summary>
        public string BaseUrl { get; set; } = "https://ec.europa.eu/esco/api/";

        /// <summary>Pinned ESCO version. A released version never changes, so its cache never expires.</summary>
        public string Version { get; set; } = "v1.2.0";

        /// <summary>Items per page. 100 keeps a failed page cheap to retry (1–4 MB).</summary>
        public int PageSize { get; set; } = 100;

        /// <summary>Requests in flight at the same time, at most <see cref="ConcurrencyLimit"/>.</summary>
        public int MaxConcurrentRequests { get; set; } = ConcurrencyLimit;

        /// <summary>Pause after every request before its slot is reused.</summary>
        public TimeSpan DelayBetweenRequests { get; set; } = TimeSpan.FromMilliseconds(250);

        /// <summary>Attempts per request, the first one included.</summary>
        public int MaxAttempts { get; set; } = 5;

        /// <summary>Wait after the first failure; doubles after every next failure.</summary>
        public TimeSpan InitialBackoff { get; set; } = TimeSpan.FromSeconds(2);

        /// <summary>Upper bound for the doubling wait.</summary>
        public TimeSpan MaxBackoff { get; set; } = TimeSpan.FromSeconds(60);

        /// <summary>Per attempt. Generous: a page of 100 occupations takes about 20 seconds.</summary>
        public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromMinutes(3);

        /// <summary>Larger responses are refused. The biggest page we fetch is about 5 MB.</summary>
        public long MaxResponseBytes { get; set; } = 64L * 1024 * 1024;

        /// <summary>Where raw responses are cached. Empty: %LOCALAPPDATA%/ehb-connect/esco-cache (outside the repo).</summary>
        public string? CacheDirectory { get; set; }

        /// <summary>
        /// The importer stops when it would deactivate more than this share of the active ESCO skills
        /// (or occupations), or delete more than this share of one link table (hierarchy, relations,
        /// labels, collections, occupation skills), unless the run explicitly allows it. Protects
        /// against a broken download.
        /// </summary>
        public double MaxDeactivationFraction { get; set; } = 0.05;

        /// <summary>Generic client name; never personal details (privacy).</summary>
        public const string UserAgent = "ehb-connect-esco-importer/1.0";

        public Uri BaseUri => new(BaseUrl.EndsWith('/') ? BaseUrl : BaseUrl + "/");

        public string ResolveCacheDirectory() =>
            string.IsNullOrWhiteSpace(CacheDirectory)
                ? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ehb-connect", "esco-cache")
                : CacheDirectory;

        /// <summary>The version ends up in URLs and in cache paths, so only "v1.2.0"-style values pass.</summary>
        public static bool IsValidVersion(string? version) =>
            version is not null && VersionPattern().IsMatch(version);

        /// <summary>Throws <see cref="ArgumentException"/> with every problem found.</summary>
        public void Validate()
        {
            var errors = new List<string>();

            if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out var baseUri) || baseUri.Scheme != Uri.UriSchemeHttps)
            {
                errors.Add("Esco:BaseUrl must be an absolute https URL.");
            }
            if (!IsValidVersion(Version))
            {
                errors.Add("Esco:Version must look like v1.2.0.");
            }
            if (PageSize is < 1 or > 500)
            {
                errors.Add("Esco:PageSize must be between 1 and 500.");
            }
            if (MaxConcurrentRequests is < 1 or > ConcurrencyLimit)
            {
                errors.Add($"Esco:MaxConcurrentRequests must be between 1 and {ConcurrencyLimit}.");
            }
            if (MaxAttempts is < 1 or > 10)
            {
                errors.Add("Esco:MaxAttempts must be between 1 and 10.");
            }
            if (DelayBetweenRequests < TimeSpan.Zero || InitialBackoff < TimeSpan.Zero || MaxBackoff < InitialBackoff)
            {
                errors.Add("Esco delays must be zero or more, and MaxBackoff at least InitialBackoff.");
            }
            if (RequestTimeout <= TimeSpan.Zero)
            {
                errors.Add("Esco:RequestTimeout must be positive.");
            }
            if (MaxResponseBytes < 1024 * 1024)
            {
                errors.Add("Esco:MaxResponseBytes must be at least 1 MB.");
            }
            if (MaxDeactivationFraction is < 0 or > 1)
            {
                errors.Add("Esco:MaxDeactivationFraction must be between 0 and 1.");
            }

            if (errors.Count > 0)
            {
                throw new ArgumentException(string.Join(" ", errors));
            }
        }

        [GeneratedRegex(@"^v\d{1,3}\.\d{1,3}\.\d{1,3}$")]
        private static partial Regex VersionPattern();
    }
}
