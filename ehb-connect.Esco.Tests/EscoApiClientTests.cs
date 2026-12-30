using System.Net;
using System.Net.Http.Headers;

namespace ehb_connect.Esco.Tests
{
    public class EscoRetryPolicyTests
    {
        private static readonly EscoOptions Options = new();

        [Theory]
        [InlineData(408, true)]
        [InlineData(429, true)]
        [InlineData(500, true)]
        [InlineData(502, true)]
        [InlineData(503, true)]
        [InlineData(400, false)]
        [InlineData(404, false)]
        public void IsRetryable_ByStatusCode(int status, bool expected)
        {
            Assert.Equal(expected, EscoRetryPolicy.IsRetryable((HttpStatusCode)status, body: null));
        }

        [Fact]
        public void IsRetryable_InvalidVersionIsPermanent_EvenThoughEscoSends500()
        {
            const string body = """{"logref":"ConstraintViolationException","status":500,"message":"storeEscoVersion.selectedVersion: Invalid ESCO version"}""";

            Assert.False(EscoRetryPolicy.IsRetryable(HttpStatusCode.InternalServerError, body));
            Assert.Equal("storeEscoVersion.selectedVersion: Invalid ESCO version", EscoRetryPolicy.ErrorMessageOf(body));
        }

        [Fact]
        public void IsRetryable_OtherServerErrorsAreRetried()
        {
            const string body = """{"logref":"RemoteSolrException","status":500,"message":"Error from server"}""";

            Assert.True(EscoRetryPolicy.IsRetryable(HttpStatusCode.InternalServerError, body));
        }

        [Fact]
        public void Backoff_DoublesPerFailedAttempt()
        {
            // random 0.5 → jitter factor exactly 1.0
            var waits = Enumerable.Range(1, 4).Select(a => EscoRetryPolicy.Backoff(Options, a, null, 0.5)).ToList();

            Assert.Equal(new double[] { 2, 4, 8, 16 }, waits.Select(w => w.TotalSeconds));
        }

        [Fact]
        public void Backoff_IsCappedAtMaxBackoff()
        {
            Assert.Equal(Options.MaxBackoff, EscoRetryPolicy.Backoff(Options, 20, null, 0.5));
        }

        [Fact]
        public void Backoff_JitterStaysWithin20Percent()
        {
            Assert.Equal(1.6, EscoRetryPolicy.Backoff(Options, 1, null, 0.0).TotalSeconds, 3);
            Assert.Equal(2.4, EscoRetryPolicy.Backoff(Options, 1, null, 1.0).TotalSeconds, 3);
        }

        [Fact]
        public void Backoff_UsesTheServersRetryAfter_ButNotForever()
        {
            Assert.Equal(TimeSpan.FromSeconds(7), EscoRetryPolicy.Backoff(Options, 1, TimeSpan.FromSeconds(7), 0.5));
            Assert.Equal(EscoRetryPolicy.MaxRetryAfter, EscoRetryPolicy.Backoff(Options, 1, TimeSpan.FromHours(1), 0.5));
        }
    }

    public class EscoApiClientTests
    {
        private static EscoOptions FastOptions() => new() { DelayBetweenRequests = TimeSpan.Zero };

        private static (EscoApiClient Client, RecordedDelays Delays) Create(FakeHandler handler, EscoOptions? options = null)
        {
            var delays = new RecordedDelays();
            var client = new EscoApiClient(new HttpClient(handler), options ?? FastOptions(), delay: delays.Delay, random: () => 0.5);
            return (client, delays);
        }

        [Fact]
        public async Task RetriesServerErrors_ThenReturnsTheBody()
        {
            var handler = new FakeHandler((_, call, _) => Task.FromResult(call < 3
                ? FakeHandler.Json(HttpStatusCode.ServiceUnavailable, "")
                : FakeHandler.Json(HttpStatusCode.OK, "ok")));
            var (client, delays) = Create(handler);

            var body = await client.GetStringAsync("resource/skill", CancellationToken.None);

            Assert.Equal("ok", body);
            Assert.Equal(3, handler.Calls);
            Assert.Equal([TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)], delays.Waits);
        }

        [Fact]
        public async Task GivesUpAfterMaxAttempts()
        {
            var handler = new FakeHandler((_, _, _) => Task.FromResult(FakeHandler.Json(HttpStatusCode.InternalServerError, "")));
            var (client, _) = Create(handler);

            var ex = await Assert.ThrowsAsync<EscoApiException>(() => client.GetStringAsync("resource/skill", CancellationToken.None));

            Assert.Equal(5, handler.Calls);
            Assert.Contains("after 5 attempts", ex.Message);
        }

        [Theory]
        [InlineData(HttpStatusCode.NotFound, "")]
        [InlineData(HttpStatusCode.InternalServerError, """{"logref":"ConstraintViolationException","message":"Invalid ESCO version"}""")]
        public async Task DoesNotRetryPermanentErrors(HttpStatusCode status, string body)
        {
            var handler = new FakeHandler((_, _, _) => Task.FromResult(FakeHandler.Json(status, body)));
            var (client, _) = Create(handler);

            await Assert.ThrowsAsync<EscoApiException>(() => client.GetStringAsync("resource/skill", CancellationToken.None));

            Assert.Equal(1, handler.Calls);
        }

        [Fact]
        public async Task WaitsForRetryAfter_OnRateLimit()
        {
            var handler = new FakeHandler((_, call, _) =>
            {
                if (call > 1)
                {
                    return Task.FromResult(FakeHandler.Json(HttpStatusCode.OK, "ok"));
                }
                var response = FakeHandler.Json(HttpStatusCode.TooManyRequests, "");
                response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(7));
                return Task.FromResult(response);
            });
            var (client, delays) = Create(handler);

            await client.GetStringAsync("resource/skill", CancellationToken.None);

            Assert.Equal([TimeSpan.FromSeconds(7)], delays.Waits);
        }

        [Fact]
        public async Task RetriesNetworkErrors()
        {
            var handler = new FakeHandler((_, call, _) => call == 1
                ? throw new HttpRequestException("connection reset")
                : Task.FromResult(FakeHandler.Json(HttpStatusCode.OK, "ok")));
            var (client, _) = Create(handler);

            Assert.Equal("ok", await client.GetStringAsync("resource/skill", CancellationToken.None));
            Assert.Equal(2, handler.Calls);
        }

        [Fact]
        public async Task RetriesWhenAnAttemptTimesOut()
        {
            var handler = new FakeHandler(async (_, call, cancellationToken) =>
            {
                if (call == 1)
                {
                    await Task.Delay(Timeout.Infinite, cancellationToken); // hangs until the attempt times out
                }
                return FakeHandler.Json(HttpStatusCode.OK, "ok");
            });
            var options = FastOptions();
            options.RequestTimeout = TimeSpan.FromMilliseconds(50);
            var (client, _) = Create(handler, options);

            Assert.Equal("ok", await client.GetStringAsync("resource/skill", CancellationToken.None));
            Assert.Equal(2, handler.Calls);
        }

        [Fact]
        public async Task NeverHasMoreThanFourRequestsInFlight()
        {
            var inFlight = 0;
            var maxInFlight = 0;
            var fourInFlight = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var handler = new FakeHandler(async (_, _, _) =>
            {
                var now = Interlocked.Increment(ref inFlight);
                InterlockedMax(ref maxInFlight, now);
                if (now == 4)
                {
                    fourInFlight.TrySetResult();
                }
                // The first four wait until all four are in: a fifth would show up in maxInFlight.
                await fourInFlight.Task.WaitAsync(TimeSpan.FromSeconds(5));
                Interlocked.Decrement(ref inFlight);
                return FakeHandler.Json(HttpStatusCode.OK, "ok");
            });
            var (client, _) = Create(handler);

            await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => client.GetStringAsync("resource/skill", CancellationToken.None)));

            Assert.Equal(4, maxInFlight);
            Assert.Equal(12, handler.Calls);
        }

        [Fact]
        public async Task PausesPolitelyAfterEveryRequest()
        {
            var handler = new FakeHandler((_, _, _) => Task.FromResult(FakeHandler.Json(HttpStatusCode.OK, "ok")));
            var options = FastOptions();
            options.DelayBetweenRequests = TimeSpan.FromMilliseconds(250);
            var (client, delays) = Create(handler, options);

            await client.GetStringAsync("a", CancellationToken.None);
            await client.GetStringAsync("b", CancellationToken.None);

            Assert.Equal([TimeSpan.FromMilliseconds(250), TimeSpan.FromMilliseconds(250)], delays.Waits);
        }

        [Fact]
        public async Task GetPageAsync_UsesThePageIndexAsOffset()
        {
            var handler = new FakeHandler((_, _, _) => Task.FromResult(FakeHandler.Json(HttpStatusCode.OK, "{}")));
            var (client, _) = Create(handler);

            await client.GetPageAsync(EscoListing.Skills, 139, CancellationToken.None);

            var uri = Assert.Single(handler.Requests);
            Assert.Equal("/esco/api/resource/skill", uri.AbsolutePath);
            Assert.Contains("offset=139&limit=100", uri.Query);
            Assert.Contains("selectedVersion=v1.2.0", uri.Query);
            Assert.Contains("isInScheme=http%3A%2F%2Fdata.europa.eu%2Fesco%2Fconcept-scheme%2Fmember-skills", uri.Query);
        }

        [Fact]
        public async Task CheckVersionAsync_FailsFast_OnAnUnknownVersion()
        {
            var handler = new FakeHandler((_, _, _) => Task.FromResult(FakeHandler.Json(
                HttpStatusCode.InternalServerError,
                """{"logref":"ConstraintViolationException","message":"storeEscoVersion.selectedVersion: Invalid ESCO version"}""")));
            var (client, _) = Create(handler);

            var ex = await Assert.ThrowsAsync<EscoApiException>(() => client.CheckVersionAsync(CancellationToken.None));

            Assert.Equal(1, handler.Calls);
            Assert.Contains("Invalid ESCO version", ex.Message);
        }

        [Fact]
        public void Constructor_RejectsMoreThanFourConcurrentRequests()
        {
            var options = FastOptions();
            options.MaxConcurrentRequests = 5;

            Assert.Throws<ArgumentException>(() => new EscoApiClient(new HttpClient(), options));
        }

        [Fact]
        public void CreateHttpClient_SendsAGenericUserAgent_AndLimitsResponseSize()
        {
            using var http = EscoApiClient.CreateHttpClient(new EscoOptions());

            Assert.Equal(EscoOptions.UserAgent, http.DefaultRequestHeaders.UserAgent.ToString());
            Assert.Equal(new EscoOptions().MaxResponseBytes, http.MaxResponseContentBufferSize);
        }

        [Theory]
        [InlineData("http://ec.europa.eu/esco/api/")]
        [InlineData("not a url")]
        public void Options_RequireHttps(string baseUrl)
        {
            Assert.Throws<ArgumentException>(() => new EscoOptions { BaseUrl = baseUrl }.Validate());
        }

        [Theory]
        [InlineData("v1.2.0", true)]
        [InlineData("v1.1.2", true)]
        [InlineData("1.2.0", false)]
        [InlineData("v1.2.0/../../x", false)]
        [InlineData("", false)]
        public void Options_AcceptOnlyVersionLikeValues(string version, bool valid)
        {
            Assert.Equal(valid, EscoOptions.IsValidVersion(version));
        }

        private static void InterlockedMax(ref int target, int value)
        {
            int current;
            while ((current = Volatile.Read(ref target)) < value
                   && Interlocked.CompareExchange(ref target, value, current) != current)
            {
            }
        }
    }
}
