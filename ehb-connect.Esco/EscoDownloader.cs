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

            async Task<EscoPage> Fetch(int pageIndex, int pageCount)
            {
                try
                {
                    var (page, cached) = await GetPageAsync(listing, pageIndex, failFast.Token).ConfigureAwait(false);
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
            var first = await Fetch(0, 0).ConfigureAwait(false);
            var pageCount = EscoCompleteness.PageCount(first.Total, _options.PageSize);
            var rest = await Task.WhenAll(
                Enumerable.Range(1, pageCount - 1).Select(i => Fetch(i, pageCount))).ConfigureAwait(false);

            var concepts = EscoCompleteness.Check(listing, [first, .. rest], _options.PageSize);
            _log?.Invoke(
                $"{listing.Name}: {concepts.Count} items in {pageCount} pages ({fromCache} from cache, {downloaded} downloaded)");

            return new EscoDownloadedListing(listing, first.Total, concepts, fromCache, downloaded);
        }

        private async Task<(EscoPage Page, bool FromCache)> GetPageAsync(
            EscoListing listing, int pageIndex, CancellationToken cancellationToken)
        {
            if (_mode != EscoDownloadMode.Refresh)
            {
                var cached = await _cache.TryReadAsync(listing, _options.PageSize, pageIndex, cancellationToken).ConfigureAwait(false);
                if (cached is not null)
                {
                    return (EscoPageParser.Parse(cached), true);
                }
            }

            if (_mode == EscoDownloadMode.Offline)
            {
                throw new EscoIncompleteDownloadException(
                    $"{listing.Name} page {pageIndex} is not in the cache, and offline mode doesn't download.");
            }

            await EnsureVersionCheckedAsync(cancellationToken).ConfigureAwait(false);

            var json = await _source.GetPageAsync(listing, pageIndex, cancellationToken).ConfigureAwait(false);
            var page = EscoPageParser.Parse(json); // parse first: never cache a response we can't read
            await _cache.WriteAsync(listing, _options.PageSize, pageIndex, json, cancellationToken).ConfigureAwait(false);
            return (page, false);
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
                        $"{listing.Name}: ESCO's total changed during the download ({total} on page 0, {page.Total} on page {i}). Run the import again.");
                }

                var expected = i < pageCount - 1 ? pageSize : total - (pageCount - 1) * pageSize;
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
                            $"{listing.Name}: {concept.Uri} appears on more than one page, so another item is missing. Run the import again.");
                    }
                    all.Add(concept);
                }
            }

            return all;
        }
    }
}
