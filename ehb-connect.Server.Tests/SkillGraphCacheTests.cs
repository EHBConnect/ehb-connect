using ehb_connect.Server.Models;
using ehb_connect.Server.Skills;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ehb_connect.Server.Tests
{
    public class SkillGraphCacheTests
    {
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

        private sealed class ManualClock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

            public override DateTimeOffset GetUtcNow() => Now;

            public void Advance(TimeSpan by) => Now += by;
        }

        private sealed class FakeSource : ISkillGraphSource
        {
            public SkillGraphStamp Stamp { get; set; } = StampWith(skills: 1);
            public SkillGraphData Data { get; set; } = DataWith("first");
            public Exception? Fail { get; set; }
            public TaskCompletionSource? Gate { get; set; }
            public int StampCalls { get; private set; }
            public int LoadCalls { get; private set; }

            public Task<SkillGraphStamp> GetStampAsync(CancellationToken cancellationToken)
            {
                StampCalls++;
                return Fail is null ? Task.FromResult(Stamp) : Task.FromException<SkillGraphStamp>(Fail);
            }

            public async Task<SkillGraphData> LoadAsync(CancellationToken cancellationToken)
            {
                LoadCalls++;
                if (Gate is not null)
                {
                    await Gate.Task;
                }
                return Data;
            }
        }

        private static SkillGraphStamp StampWith(int skills, DateTime? lastSyncedAt = null) =>
            new(skills, skills, lastSyncedAt, 0, 0);

        private static SkillGraphData DataWith(string name) =>
            new([new SkillGraphRow(1, name, SkillKind.Skill)], [], []);

        private static (SkillGraphCache Cache, FakeSource Source, ManualClock Clock) Create()
        {
            var source = new FakeSource();
            var clock = new ManualClock();
            var scopes = new ServiceCollection()
                .AddSingleton<ISkillGraphSource>(source)
                .BuildServiceProvider()
                .GetRequiredService<IServiceScopeFactory>();
            var cache = new SkillGraphCache(
                scopes,
                Options.Create(new SkillGraphCacheOptions { CheckInterval = Interval }),
                clock,
                NullLogger<SkillGraphCache>.Instance);
            return (cache, source, clock);
        }

        [Fact]
        public async Task The_first_request_loads_the_graph()
        {
            var (cache, source, _) = Create();

            var graph = await cache.GetGraphAsync(default);

            Assert.Equal("first", graph.NameOf(1));
            Assert.Equal(1, source.LoadCalls);
        }

        [Fact]
        public async Task Within_the_interval_the_database_is_not_asked_again()
        {
            var (cache, source, clock) = Create();
            var first = await cache.GetGraphAsync(default);

            clock.Advance(Interval - TimeSpan.FromSeconds(1));
            var second = await cache.GetGraphAsync(default);

            Assert.Same(first, second);
            Assert.Equal(1, source.StampCalls);
            Assert.Equal(1, source.LoadCalls);
        }

        [Fact]
        public async Task After_the_interval_an_unchanged_stamp_keeps_the_same_graph()
        {
            var (cache, source, clock) = Create();
            var first = await cache.GetGraphAsync(default);

            clock.Advance(Interval);
            var second = await cache.GetGraphAsync(default);

            Assert.Same(first, second);
            Assert.Equal(2, source.StampCalls);
            Assert.Equal(1, source.LoadCalls);
        }

        [Fact]
        public async Task After_an_import_the_new_stamp_triggers_a_rebuild()
        {
            var (cache, source, clock) = Create();
            await cache.GetGraphAsync(default);

            // What an import does: LastSyncedAt moves on every active ESCO skill.
            source.Stamp = StampWith(skills: 1, lastSyncedAt: new DateTime(2027, 1, 1, 12, 0, 30, DateTimeKind.Utc));
            source.Data = DataWith("after import");
            clock.Advance(Interval);
            var graph = await cache.GetGraphAsync(default);

            Assert.Equal("after import", graph.NameOf(1));
            Assert.Equal(2, source.LoadCalls);
        }

        [Fact]
        public async Task A_failed_refresh_keeps_the_old_graph_and_waits_an_interval_before_retrying()
        {
            var (cache, source, clock) = Create();
            var first = await cache.GetGraphAsync(default);

            source.Fail = new InvalidOperationException("database unavailable");
            clock.Advance(Interval);
            Assert.Same(first, await cache.GetGraphAsync(default));
            Assert.Same(first, await cache.GetGraphAsync(default));
            Assert.Equal(2, source.StampCalls); // the second request didn't hit the failing database again

            source.Fail = null;
            source.Stamp = StampWith(skills: 2);
            source.Data = DataWith("recovered");
            clock.Advance(Interval);
            Assert.Equal("recovered", (await cache.GetGraphAsync(default)).NameOf(1));
        }

        [Fact]
        public async Task A_failed_first_load_is_not_hidden()
        {
            var (cache, source, _) = Create();
            source.Fail = new InvalidOperationException("database unavailable");

            await Assert.ThrowsAsync<InvalidOperationException>(() => cache.GetGraphAsync(default).AsTask());
        }

        [Fact]
        public async Task Invalidate_forces_a_rebuild_even_when_the_stamp_is_unchanged()
        {
            var (cache, source, _) = Create();
            await cache.GetGraphAsync(default);

            source.Data = DataWith("changed in this process");
            cache.Invalidate();
            var graph = await cache.GetGraphAsync(default);

            Assert.Equal("changed in this process", graph.NameOf(1));
            Assert.Equal(2, source.LoadCalls);
        }

        [Fact]
        public async Task Concurrent_first_requests_share_one_load()
        {
            var (cache, source, _) = Create();
            source.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var requests = Enumerable.Range(0, 8).Select(_ => cache.GetGraphAsync(default).AsTask()).ToList();
            source.Gate.SetResult();
            var graphs = await Task.WhenAll(requests);

            Assert.Equal(1, source.LoadCalls);
            Assert.All(graphs, g => Assert.Same(graphs[0], g));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void A_check_interval_that_is_not_positive_is_refused(int seconds)
        {
            var scopes = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

            Assert.Throws<ArgumentOutOfRangeException>(() => new SkillGraphCache(
                scopes,
                Options.Create(new SkillGraphCacheOptions { CheckInterval = TimeSpan.FromSeconds(seconds) }),
                TimeProvider.System,
                NullLogger<SkillGraphCache>.Instance));
        }
    }
}
