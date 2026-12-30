namespace ehb_connect.Esco
{
    public enum EscoDownloadMode
    {
        /// <summary>Use cached pages, download the missing ones (the default).</summary>
        CacheFirst = 1,

        /// <summary>Cached pages only; a missing page is an error. No network at all.</summary>
        Offline = 2,

        /// <summary>Download every page again and overwrite the cache.</summary>
        Refresh = 3,
    }

    /// <summary>All items of one listing, checked for completeness.</summary>
    public sealed record EscoDownloadedListing(
        EscoListing Listing,
        int Total,
        IReadOnlyList<EscoConcept> Concepts,
        int PagesFromCache,
        int PagesDownloaded);

    /// <summary>
    /// Fetches every page of a listing (from the cache or from ESCO) and checks that the result
    /// is complete before anything is written.
    /// </summary>
    public sealed class EscoDownloader
    {
        private readonly IEscoPageSource _source;
        private readonly EscoPageCache _cache;
        private readonly EscoOptions _options;
        private readonly EscoDownloadMode _mode;
        private readonly Action<string>? _log;
        private readonly SemaphoreSlim _versionCheckLock = new(1, 1);
        private bool _versionChecked;

        public EscoDownloader(
            IEscoPageSource source,
            EscoPageCache cache,
            EscoOptions options,
            EscoDownloadMode mode = EscoDownloadMode.CacheFirst,
            Action<string>? log = null)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
            _cache = cache ?? throw new ArgumentNullException(nameof(cache));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _mode = mode;
            _log = log;
        }

        public async Task<EscoDownloadedListing> DownloadAsync(EscoListing listing, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(listing);

            // On the first failure, cancel the pages that are still running instead of finishing them.
            using var failFast = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var fromCache = 0;
            var downloaded = 0;
            var done = 0;

            async Task<EscoPage> Fetch(int pageIndex, int pageCount, int? expectedTotal)
            {
                try
                {
                    var (page, cached) = await GetPageAsync(listing, pageIndex, expectedTotal, failFast.Token).ConfigureAwait(false);
                    if (cached)
                    {
                        Interlocked.Increment(ref fromCache);
                    }
                    else
                    {
                        Interlocked.Increment(ref downloaded);
                    }
                    var count = Interlocked.Increment(ref done);
                    if (pageCount > 1 && (count % 20 == 0 || count == pageCount))
                    {
                        _log?.Invoke($"{listing.Name}: {count}/{pageCount} pages");
                    }
                    return page;
                }
                catch
                {
                    failFast.Cancel();
                    throw;
                }
            }

            // Page 0 tells us the total, and so the number of pages.
            var first = await Fetch(0, 0, null).ConfigureAwait(false);
            var pageCount = EscoCompleteness.PageCount(first.Total, _options.PageSize);
            var rest = await Task.WhenAll(
                Enumerable.Range(1, pageCount - 1).Select(i => Fetch(i, pageCount, first.Total))).ConfigureAwait(false);

            var concepts = EscoCompleteness.Check(listing, [first, .. rest], _options.PageSize);
            _log?.Invoke(
                $"{listing.Name}: {concepts.Count} items in {pageCount} pages ({fromCache} from cache, {downloaded} downloaded)");

            return new EscoDownloadedListing(listing, first.Total, concepts, fromCache, downloaded);
        }

        private async Task<(EscoPage Page, bool FromCache)> GetPageAsync(
            EscoListing listing, int pageIndex, int? expectedTotal, CancellationToken cancellationToken)
        {
            if (_mode != EscoDownloadMode.Refresh)
            {
                var cached = await _cache.TryReadAsync(listing, _options.PageSize, pageIndex, cancellationToken).ConfigureAwait(false);
                if (cached is not null && UsableFromCache(listing, pageIndex, expectedTotal, cached) is { } cachedPage)
                {
                    return (cachedPage, true);
                }
            }

            if (_mode == EscoDownloadMode.Offline)
            {
                throw new EscoIncompleteDownloadException(
                    $"{listing.Name} page {pageIndex} is not in the cache, and offline mode doesn't download.");
            }

            await EnsureVersionCheckedAsync(cancellationToken).ConfigureAwait(false);

            var json = await _source.GetPageAsync(listing, pageIndex, cancellationToken).ConfigureAwait(false);
            var page = EscoPageParser.Parse(json); // throws when we can't read it, so it's never cached

            // The cache never expires, so a bad page in it would come back in every run. This run still
            // gets the page: the completeness check and the builder decide what to do with it.
            if (EscoCompleteness.PageProblem(page, pageIndex, _options.PageSize, expectedTotal) is { } problem)
            {
                _log?.Invoke($"{listing.Name}: page {pageIndex} is not cached: {problem}.");
            }
            else
            {
                await _cache.WriteAsync(listing, _options.PageSize, pageIndex, json, cancellationToken).ConfigureAwait(false);
            }
            return (page, false);
        }

        /// <summary>
        /// The cached page, or null when it must be downloaded again: a cache written before pages
        /// were validated can hold bad ones. Offline there is no second chance, so the page is used as it is.
        /// </summary>
        private EscoPage? UsableFromCache(EscoListing listing, int pageIndex, int? expectedTotal, string json)
        {
            if (_mode == EscoDownloadMode.Offline)
            {
                return EscoPageParser.Parse(json);
            }

            string? problem;
            try
            {
                var page = EscoPageParser.Parse(json);
                problem = EscoCompleteness.PageProblem(page, pageIndex, _options.PageSize, expectedTotal);
                if (problem is null)
                {
                    return page;
                }
            }
            catch (EscoFormatException ex)
            {
                problem = ex.Message.TrimEnd('.');
            }
            _log?.Invoke($"{listing.Name}: cached page {pageIndex} is downloaded again: {problem}.");
            return null;
        }

        /// <summary>Once per run, and only when something must be downloaded.</summary>
        private async Task EnsureVersionCheckedAsync(CancellationToken cancellationToken)
        {
            if (_versionChecked)
            {
                return;
            }

            await _versionCheckLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (!_versionChecked)
                {
                    await _source.CheckVersionAsync(cancellationToken).ConfigureAwait(false);
                    _versionChecked = true;
                }
            }
            finally
            {
                _versionCheckLock.Release();
            }
        }
    }

    /// <summary>
    /// Checks that a listing was downloaded completely. This is what makes deactivation safe:
    /// a skill is only deactivated when we are sure we saw every item ESCO has.
    /// </summary>
    public static class EscoCompleteness
    {
        public static int PageCount(int total, int pageSize)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(total);
            ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
            return total == 0 ? 1 : (total + pageSize - 1) / pageSize;
        }

        private static int ExpectedItems(int total, int pageIndex, int pageSize) =>
            Math.Clamp(total - pageIndex * pageSize, 0, pageSize);

        /// <summary>
        /// Why a page must not be cached, or null when it's fine: the right total and number of items,
        /// no URI twice, and every item usable (an ESCO URI and an English name).
        /// </summary>
        public static string? PageProblem(EscoPage page, int pageIndex, int pageSize, int? expectedTotal = null)
        {
            ArgumentNullException.ThrowIfNull(page);

            if (page.Total == 0)
            {
                return "ESCO reports 0 items";
            }
            if (expectedTotal is { } total && page.Total != total)
            {
                return $"it reports {page.Total} items in total, page 0 reports {total}";
            }

            var expected = ExpectedItems(page.Total, pageIndex, pageSize);
            if (page.Concepts.Count != expected)
            {
                return $"it has {page.Concepts.Count} items, {expected} expected";
            }
            if (page.Concepts.DistinctBy(c => c.Uri, StringComparer.OrdinalIgnoreCase).Count() != expected)
            {
                return "it holds the same item twice";
            }

            var unusable = page.Concepts.Count(c => EscoCatalogueBuilder.SkipReason(c) is not null);
            return unusable == 0 ? null : $"{unusable} items have no valid ESCO URI or no English name";
        }

        /// <summary>
        /// Every page reports the same total, every page but the last is full, the last one holds
        /// the rest, and no URI appears twice. Returns all items in page order.
        /// Throws <see cref="EscoIncompleteDownloadException"/> otherwise.
        /// </summary>
        public static IReadOnlyList<EscoConcept> Check(EscoListing listing, IReadOnlyList<EscoPage> pages, int pageSize)
        {
            ArgumentNullException.ThrowIfNull(listing);
            ArgumentNullException.ThrowIfNull(pages);

            if (pages.Count == 0)
            {
                throw new EscoIncompleteDownloadException($"{listing.Name}: no pages downloaded.");
            }

            var total = pages[0].Total;
            if (total == 0)
            {
                // An empty ESCO listing is never real; deactivating everything would be the result.
                throw new EscoIncompleteDownloadException($"{listing.Name}: ESCO reports 0 items.");
            }

            var pageCount = PageCount(total, pageSize);
            if (pages.Count != pageCount)
            {
                throw new EscoIncompleteDownloadException(
                    $"{listing.Name}: {pages.Count} pages downloaded, {pageCount} expected for {total} items.");
            }

            var all = new List<EscoConcept>(total);
            var uris = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (var i = 0; i < pages.Count; i++)
            {
                var page = pages[i];
                if (page.Total != total)
                {
                    throw new EscoIncompleteDownloadException(
                        $"{listing.Name}: ESCO's total changed during the download ({total} on page 0, {page.Total} on page {i}). Run the import again with --refresh.");
                }

                var expected = ExpectedItems(total, i, pageSize);
                if (page.Concepts.Count != expected)
                {
                    throw new EscoIncompleteDownloadException(
                        $"{listing.Name}: page {i} has {page.Concepts.Count} items, {expected} expected.");
                }

                foreach (var concept in page.Concepts)
                {
                    if (!uris.Add(concept.Uri))
                    {
                        // A duplicate means another item is missing: the paging shifted under us.
                        throw new EscoIncompleteDownloadException(
                            $"{listing.Name}: {concept.Uri} appears on more than one page, so another item is missing. Run the import again with --refresh.");
                    }
                    all.Add(concept);
                }
            }

            return all;
        }
    }
}
