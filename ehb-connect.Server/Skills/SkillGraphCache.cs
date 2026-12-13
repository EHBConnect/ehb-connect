using ehb_connect.Matching;
using Microsoft.Extensions.Options;

namespace ehb_connect.Server.Skills
{
    public sealed class SkillGraphCacheOptions
    {
        public const string SectionName = "SkillGraph";

        /// <summary>
        /// How often the cache asks the database whether the catalogue changed. An ESCO import runs
        /// in its own process (the import-esco command), so the web app can't be told directly;
        /// it notices the import within this interval.
        /// </summary>
        public TimeSpan CheckInterval { get; set; } = TimeSpan.FromMinutes(1);
    }

    /// <summary>The shared, read-only skill graph for the matcher.</summary>
    public interface ISkillGraphProvider
    {
        ValueTask<SkillGraph> GetGraphAsync(CancellationToken cancellationToken);

        /// <summary>Reload on the next request, whatever the stamp says. For changes made in this process.</summary>
        void Invalidate();
    }

    /// <summary>
    /// Holds one <see cref="SkillGraph"/> in memory for all requests (singleton).
    /// <list type="bullet">
    /// <item>Built on first use. Afterwards, at most once per <see cref="SkillGraphCacheOptions.CheckInterval"/>,
    /// one request compares the database's <see cref="SkillGraphStamp"/> with the cached one and rebuilds
    /// the graph only when it differs.</item>
    /// <item>The graph is read-only, so requests share it without locks. A rebuild makes a new graph and
    /// swaps the reference: readers keep the old graph until the new one is complete.</item>
    /// <item>One check or rebuild at a time; the other requests wait for it instead of starting their own.</item>
    /// <item>If a check or rebuild fails, the old graph stays in use and the next attempt waits for the
    /// interval, so a database hiccup doesn't hit every request.</item>
    /// </list>
    /// Curation (IsEnabled) is not in the graph, so enabling or disabling a skill needs no rebuild.
    /// </summary>
    public sealed class SkillGraphCache : ISkillGraphProvider, IDisposable
    {
        private sealed record Entry(SkillGraph Graph, SkillGraphStamp? Stamp, DateTimeOffset CheckedAt, long Generation);

        private readonly IServiceScopeFactory _scopes;
        private readonly TimeProvider _time;
        private readonly ILogger<SkillGraphCache> _logger;
        private readonly TimeSpan _checkInterval;
        private readonly SemaphoreSlim _refreshLock = new(1, 1);

        private volatile Entry? _entry;
        private long _generation;

        public SkillGraphCache(
            IServiceScopeFactory scopes,
            IOptions<SkillGraphCacheOptions> options,
            TimeProvider time,
            ILogger<SkillGraphCache> logger)
        {
            _scopes = scopes;
            _time = time;
            _logger = logger;
            _checkInterval = options.Value.CheckInterval;
            if (_checkInterval <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(options), _checkInterval, "CheckInterval must be positive.");
            }
        }

        public async ValueTask<SkillGraph> GetGraphAsync(CancellationToken cancellationToken)
        {
            var entry = _entry;
            if (entry is not null && IsFresh(entry))
            {
                return entry.Graph;
            }

            await _refreshLock.WaitAsync(cancellationToken);
            try
            {
                // Another request may have refreshed while this one waited.
                entry = _entry;
                if (entry is not null && IsFresh(entry))
                {
                    return entry.Graph;
                }
                return await RefreshAsync(entry, cancellationToken);
            }
            finally
            {
                _refreshLock.Release();
            }
        }

        public void Invalidate() => Interlocked.Increment(ref _generation);

        public void Dispose() => _refreshLock.Dispose();

        private bool IsFresh(Entry entry) =>
            entry.Generation == Interlocked.Read(ref _generation)
            && _time.GetUtcNow() - entry.CheckedAt < _checkInterval;

        private async Task<SkillGraph> RefreshAsync(Entry? current, CancellationToken cancellationToken)
        {
            // Read the generation before loading: an Invalidate() during the load still forces the next reload.
            var generation = Interlocked.Read(ref _generation);
            var now = _time.GetUtcNow();
            try
            {
                await using var scope = _scopes.CreateAsyncScope();
                var source = scope.ServiceProvider.GetRequiredService<ISkillGraphSource>();

                // The stamp is read BEFORE the data. If an import commits in between, the data is newer
                // than the stamp, so the next check sees a different stamp and reloads: never stale for long.
                var stamp = await source.GetStampAsync(cancellationToken);
                if (current is not null && current.Generation == generation && stamp == current.Stamp)
                {
                    _entry = current with { CheckedAt = now };
                    return current.Graph;
                }

                var data = await source.LoadAsync(cancellationToken);
                var (graph, report) = SkillGraphMapper.Map(data);
                _entry = new Entry(graph, stamp, now, generation);

                _logger.LogInformation(
                    "Skill graph loaded: {Skills} skills, {Groups} groups, {HierarchyLinks} hierarchy links, {Relations} relations",
                    report.Skills, report.Groups, report.HierarchyLinks, report.Relations);
                if (report.DroppedLinks > 0)
                {
                    _logger.LogWarning(
                        "Skill graph: {DroppedLinks} links to unknown skills were left out (catalogue changed during the load); the next check reloads",
                        report.DroppedLinks);
                }
                return graph;
            }
            catch (Exception ex) when (current is not null && ex is not OperationCanceledException)
            {
                // Keep serving the old graph; try again after the interval. After an Invalidate() the
                // stamp is cleared, so that retry reloads even if the stamp hasn't changed.
                _logger.LogWarning(ex, "Skill graph refresh failed; the previous graph stays in use");
                _entry = current with
                {
                    CheckedAt = now,
                    Generation = generation,
                    Stamp = current.Generation == generation ? current.Stamp : null
                };
                return current.Graph;
            }
        }
    }
}
