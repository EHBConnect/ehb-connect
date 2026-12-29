namespace ehb_connect.Esco.Tests
{
    /// <summary>Serves <c>total</c> items in pages, like ESCO: the offset is a page index.</summary>
    internal sealed class FakeSource(int total, int pageSize) : IEscoPageSource
    {
        public List<int> RequestedPages { get; } = [];
        public int VersionChecks { get; private set; }
        public Exception? VersionError { get; set; }

        /// <summary>Return JSON to replace a page, or null to serve the normal page.</summary>
        public Func<int, string?> Override { get; set; } = _ => null;

        public Task CheckVersionAsync(CancellationToken cancellationToken)
        {
            VersionChecks++;
            return VersionError is null ? Task.CompletedTask : Task.FromException(VersionError);
        }

        public Task<string> GetPageAsync(EscoListing listing, int pageIndex, CancellationToken cancellationToken)
        {
            lock (RequestedPages)
            {
                RequestedPages.Add(pageIndex);
            }
            return Task.FromResult(Override(pageIndex) ?? Page(pageIndex));
        }

        public string Page(int pageIndex, int? reportedTotal = null)
        {
            var first = pageIndex * pageSize;
            var count = Math.Clamp(total - first, 0, pageSize);
            return PageJson.For(reportedTotal ?? total, Enumerable.Range(first, count).Select(i => (Esco.Skill($"item-{i}"), $"item {i}")));
        }
    }

    public class EscoDownloaderTests : IDisposable
    {
        private const int PageSize = 2;
        private readonly TempDirectory _temp = new();
        private readonly EscoOptions _options = new() { PageSize = PageSize };

        public void Dispose() => _temp.Dispose();

        private EscoDownloader Downloader(IEscoPageSource source, EscoDownloadMode mode = EscoDownloadMode.CacheFirst) =>
            new(source, new EscoPageCache(_temp.Path, _options.Version), _options, mode);

        [Fact]
        public async Task DownloadsEveryPage_UsingPageIndexes()
        {
            var source = new FakeSource(total: 5, PageSize);

            var result = await Downloader(source).DownloadAsync(EscoListing.Skills, CancellationToken.None);

            Assert.Equal([0, 1, 2], source.RequestedPages.Order());
            Assert.Equal(5, result.Total);
            Assert.Equal(Enumerable.Range(0, 5).Select(i => Esco.Skill($"item-{i}")), result.Concepts.Select(c => c.Uri));
            Assert.Equal(3, result.PagesDownloaded);
        }

        [Fact]
        public async Task SecondRun_ReadsFromTheCache_WithoutNetwork()
        {
            await Downloader(new FakeSource(5, PageSize)).DownloadAsync(EscoListing.Skills, CancellationToken.None);
            var second = new FakeSource(5, PageSize);

            var result = await Downloader(second).DownloadAsync(EscoListing.Skills, CancellationToken.None);

            Assert.Empty(second.RequestedPages);
            Assert.Equal(0, second.VersionChecks); // nothing to download, so no version check either
            Assert.Equal(3, result.PagesFromCache);
        }

        [Fact]
        public async Task Offline_UsesTheCache()
        {
            await Downloader(new FakeSource(5, PageSize)).DownloadAsync(EscoListing.Skills, CancellationToken.None);

            var result = await Downloader(new FakeSource(5, PageSize), EscoDownloadMode.Offline)
                .DownloadAsync(EscoListing.Skills, CancellationToken.None);

            Assert.Equal(5, result.Concepts.Count);
        }

        [Fact]
        public async Task Offline_WithAMissingPage_Fails()
        {
            var source = new FakeSource(5, PageSize);

            await Assert.ThrowsAsync<EscoIncompleteDownloadException>(
                () => Downloader(source, EscoDownloadMode.Offline).DownloadAsync(EscoListing.Skills, CancellationToken.None));
            Assert.Empty(source.RequestedPages);
        }

        [Fact]
        public async Task Refresh_IgnoresTheCache()
        {
            await Downloader(new FakeSource(5, PageSize)).DownloadAsync(EscoListing.Skills, CancellationToken.None);
            var second = new FakeSource(5, PageSize);

            await Downloader(second, EscoDownloadMode.Refresh).DownloadAsync(EscoListing.Skills, CancellationToken.None);

            Assert.Equal(3, second.RequestedPages.Count);
        }

        [Fact]
        public async Task ChecksTheVersionOnce_BeforeTheFirstDownload()
        {
            var source = new FakeSource(5, PageSize);
            var downloader = Downloader(source);

            await downloader.DownloadAsync(EscoListing.Skills, CancellationToken.None);
            await downloader.DownloadAsync(EscoListing.Groups, CancellationToken.None);

            Assert.Equal(1, source.VersionChecks);
        }

        [Fact]
        public async Task AFailedVersionCheck_StopsBeforeAnyPage()
        {
            var source = new FakeSource(5, PageSize) { VersionError = new EscoApiException("Invalid ESCO version") };

            await Assert.ThrowsAsync<EscoApiException>(() => Downloader(source).DownloadAsync(EscoListing.Skills, CancellationToken.None));
            Assert.Empty(source.RequestedPages);
        }

        [Fact]
        public async Task APageThatCannotBeParsed_IsNotCached()
        {
            var source = new FakeSource(5, PageSize) { Override = i => i == 1 ? "<html>maintenance</html>" : null };
            var cache = new EscoPageCache(_temp.Path, _options.Version);

            await Assert.ThrowsAsync<EscoFormatException>(() => Downloader(source).DownloadAsync(EscoListing.Skills, CancellationToken.None));

            Assert.False(File.Exists(cache.PathFor(EscoListing.Skills, PageSize, 1)));
        }

        // ---- only validated pages are cached ----

        private static string PageWith(int total, params (string Uri, string Name)[] items) => PageJson.For(total, items);

        private static readonly (string, string) Item2 = (Esco.Skill("item-2"), "item 2");
        private static readonly (string, string) Item3 = (Esco.Skill("item-3"), "item 3");

        private bool IsCached(int pageIndex) =>
            File.Exists(new EscoPageCache(_temp.Path, _options.Version).PathFor(EscoListing.Skills, PageSize, pageIndex));

        /// <summary>Page 1 of 5 items in pages of 2 should hold items 2 and 3.</summary>
        public static TheoryData<string, string> BadPages => new()
        {
            { "one item short", PageWith(5, Item2) },
            { "empty", PageWith(5) },
            { "one item too many", PageWith(5, Item2, Item3, (Esco.Skill("item-9"), "item 9")) },
            { "another total", PageWith(7, Item2, Item3) },
            { "zero items in total", PageWith(0) },
        };

        [Theory]
        [MemberData(nameof(BadPages))]
        public async Task APageThatFailsValidation_IsNotCached_SoTheNextRunRecovers(string what, string badPage)
        {
            Assert.NotNull(what);
            var source = new FakeSource(5, PageSize) { Override = i => i == 1 ? badPage : null };
            await Assert.ThrowsAsync<EscoIncompleteDownloadException>(
                () => Downloader(source).DownloadAsync(EscoListing.Skills, CancellationToken.None));
            Assert.False(IsCached(1));

            var healthy = new FakeSource(5, PageSize);
            var result = await Downloader(healthy).DownloadAsync(EscoListing.Skills, CancellationToken.None);

            Assert.Equal(5, result.Concepts.Count);
            Assert.Contains(1, healthy.RequestedPages);
        }

        [Fact]
        public async Task APageWithAnUnusableItem_IsUsedInThisRun_ButNotCached()
        {
            var source = new FakeSource(5, PageSize) { Override = i => i == 1 ? PageWith(5, Item2, (Esco.Skill("item-3"), " ")) : null };

            var first = await Downloader(source).DownloadAsync(EscoListing.Skills, CancellationToken.None);

            Assert.Equal(5, first.Concepts.Count); // the builder sees the item and can warn about it
            Assert.False(IsCached(1));
            Assert.True(IsCached(0));

            var second = new FakeSource(5, PageSize);
            var recovered = await Downloader(second).DownloadAsync(EscoListing.Skills, CancellationToken.None);

            Assert.Equal([1], second.RequestedPages);
            Assert.Equal("item 3", recovered.Concepts[3].PreferredLabel("en"));
        }

        [Fact]
        public async Task ABadPageDuringRefresh_DoesNotOverwriteTheGoodCachedOne()
        {
            await Downloader(new FakeSource(5, PageSize)).DownloadAsync(EscoListing.Skills, CancellationToken.None);
            var broken = new FakeSource(5, PageSize) { Override = i => i == 1 ? PageWith(5, Item2) : null };

            await Assert.ThrowsAsync<EscoIncompleteDownloadException>(
                () => Downloader(broken, EscoDownloadMode.Refresh).DownloadAsync(EscoListing.Skills, CancellationToken.None));

            var offline = await Downloader(broken, EscoDownloadMode.Offline).DownloadAsync(EscoListing.Skills, CancellationToken.None);
            Assert.Equal(5, offline.Concepts.Count);
        }

        [Theory]
        [InlineData("<html>maintenance</html>")]
        [InlineData("""{"total":5,"_embedded":{}}""")]
        public async Task ABadPageAlreadyInTheCache_IsDownloadedAgain_ButOfflineItStopsTheRun(string cachedPage)
        {
            // Older versions of the importer cached pages before validating them.
            await Downloader(new FakeSource(5, PageSize)).DownloadAsync(EscoListing.Skills, CancellationToken.None);
            await new EscoPageCache(_temp.Path, _options.Version).WriteAsync(EscoListing.Skills, PageSize, 1, cachedPage, CancellationToken.None);

            var offlineError = await Record.ExceptionAsync(
                () => Downloader(new FakeSource(5, PageSize), EscoDownloadMode.Offline).DownloadAsync(EscoListing.Skills, CancellationToken.None));
            Assert.True(offlineError is EscoFormatException or EscoIncompleteDownloadException);

            var source = new FakeSource(5, PageSize);
            var result = await Downloader(source).DownloadAsync(EscoListing.Skills, CancellationToken.None);

            Assert.Equal([1], source.RequestedPages);
            Assert.Equal(5, result.Concepts.Count);
        }

        [Fact]
        public async Task ATotalThatChangesDuringTheDownload_Fails()
        {
            var source = new FakeSource(5, PageSize);
            source.Override = i => i == 2 ? source.Page(i, reportedTotal: 6) : null;

            await Assert.ThrowsAsync<EscoIncompleteDownloadException>(
                () => Downloader(source).DownloadAsync(EscoListing.Skills, CancellationToken.None));
        }
    }

    public class EscoCompletenessTests
    {
        private static EscoPage Page(int total, params int[] items) =>
            new(total, items.Select(i => (EscoConcept)Esco.Item(Esco.Skill($"item-{i}"), $"item {i}")).ToList());

        [Theory]
        [InlineData(13939, 100, 140)]
        [InlineData(100, 100, 1)]
        [InlineData(101, 100, 2)]
        [InlineData(0, 100, 1)]
        public void PageCount(int total, int pageSize, int expected)
        {
            Assert.Equal(expected, EscoCompleteness.PageCount(total, pageSize));
        }

        [Fact]
        public void CompletePages_ReturnEveryItemInOrder()
        {
            var all = EscoCompleteness.Check(EscoListing.Skills, [Page(5, 0, 1), Page(5, 2, 3), Page(5, 4)], 2);

            Assert.Equal(5, all.Count);
            Assert.Equal(Esco.Skill("item-4"), all[^1].Uri);
        }

        [Fact]
        public void AShortPage_Fails()
        {
            Assert.Throws<EscoIncompleteDownloadException>(
                () => EscoCompleteness.Check(EscoListing.Skills, [Page(5, 0, 1), Page(5, 2), Page(5, 4)], 2));
        }

        [Fact]
        public void AMissingPage_Fails()
        {
            Assert.Throws<EscoIncompleteDownloadException>(
                () => EscoCompleteness.Check(EscoListing.Skills, [Page(5, 0, 1), Page(5, 2, 3)], 2));
        }

        [Fact]
        public void ADuplicateAcrossPages_Fails_BecauseAnotherItemIsMissing()
        {
            var ex = Assert.Throws<EscoIncompleteDownloadException>(
                () => EscoCompleteness.Check(EscoListing.Skills, [Page(4, 0, 1), Page(4, 1, 3)], 2));

            Assert.Contains("item-1", ex.Message);
        }

        [Fact]
        public void ADifferentTotalOnALaterPage_Fails()
        {
            Assert.Throws<EscoIncompleteDownloadException>(
                () => EscoCompleteness.Check(EscoListing.Skills, [Page(4, 0, 1), Page(5, 2, 3)], 2));
        }

        [Fact]
        public void PageProblem_IsNull_ForFullPagesAndAShortLastPage()
        {
            Assert.Null(EscoCompleteness.PageProblem(Page(5, 0, 1), 0, 2));
            Assert.Null(EscoCompleteness.PageProblem(Page(5, 2, 3), 1, 2, expectedTotal: 5));
            Assert.Null(EscoCompleteness.PageProblem(Page(5, 4), 2, 2, expectedTotal: 5));
        }

        [Fact]
        public void PageProblem_NoticesTheSameItemTwice()
        {
            Assert.Contains("twice", EscoCompleteness.PageProblem(Page(5, 2, 2), 1, 2));
        }

        [Fact]
        public void AnEmptyListing_Fails_RatherThanDeactivatingEverything()
        {
            Assert.Throws<EscoIncompleteDownloadException>(
                () => EscoCompleteness.Check(EscoListing.Skills, [Page(0)], 2));
        }
    }

    public class EscoPageCacheTests : IDisposable
    {
        private readonly TempDirectory _temp = new();

        public void Dispose() => _temp.Dispose();

        [Fact]
        public async Task WriteThenRead_ReturnsTheSameJson_FromAGzipFile()
        {
            var cache = new EscoPageCache(_temp.Path, "v1.2.0");
            const string json = """{"total":1,"label":"Groß – ç – 日本"}""";

            await cache.WriteAsync(EscoListing.Skills, 100, 7, json, CancellationToken.None);
            var read = await cache.TryReadAsync(EscoListing.Skills, 100, 7, CancellationToken.None);

            Assert.Equal(json, read);
            var path = cache.PathFor(EscoListing.Skills, 100, 7);
            Assert.EndsWith(Path.Combine("v1.2.0", "skills", "limit-100", "page-0007.json.gz"), path);
            Assert.Equal(0x1f, File.ReadAllBytes(path)[0]); // gzip magic number
        }

        [Fact]
        public async Task Write_LeavesNoTemporaryFiles()
        {
            var cache = new EscoPageCache(_temp.Path, "v1.2.0");

            await cache.WriteAsync(EscoListing.Skills, 100, 0, "{}", CancellationToken.None);

            Assert.Empty(Directory.GetFiles(_temp.Path, "*.tmp", SearchOption.AllDirectories));
        }

        [Fact]
        public async Task TryRead_MissingPage_ReturnsNull()
        {
            var cache = new EscoPageCache(_temp.Path, "v1.2.0");

            Assert.Null(await cache.TryReadAsync(EscoListing.Skills, 100, 0, CancellationToken.None));
        }

        [Fact]
        public async Task TryRead_DamagedFile_CountsAsNotCached()
        {
            var cache = new EscoPageCache(_temp.Path, "v1.2.0");
            var path = cache.PathFor(EscoListing.Skills, 100, 0);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, "not gzip");

            Assert.Null(await cache.TryReadAsync(EscoListing.Skills, 100, 0, CancellationToken.None));
        }

        [Fact]
        public async Task EachVersionHasItsOwnFolder()
        {
            await new EscoPageCache(_temp.Path, "v1.2.0").WriteAsync(EscoListing.Skills, 100, 0, "{}", CancellationToken.None);

            Assert.Null(await new EscoPageCache(_temp.Path, "v1.1.2").TryReadAsync(EscoListing.Skills, 100, 0, CancellationToken.None));
        }

        [Theory]
        [InlineData("../v1.2.0")]
        [InlineData("v1.2.0/../../x")]
        [InlineData("latest")]
        public void RejectsVersionsThatCouldEscapeTheCacheFolder(string version)
        {
            Assert.Throws<ArgumentException>(() => new EscoPageCache(_temp.Path, version));
        }
    }
}
