using System.Net;

namespace ehb_connect.Esco
{
    /// <summary>Where the downloader gets pages that aren't cached yet. The real one is <see cref="EscoApiClient"/>.</summary>
    public interface IEscoPageSource
    {
        /// <summary>Fails fast when ESCO doesn't know the configured version.</summary>
        Task CheckVersionAsync(CancellationToken cancellationToken);

        /// <summary>The raw JSON of one listing page.</summary>
        Task<string> GetPageAsync(EscoListing listing, int pageIndex, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Talks to the ESCO REST API: at most <see cref="EscoOptions.MaxConcurrentRequests"/> requests in
    /// flight, a short pause after each one, and retries with backoff (<see cref="EscoRetryPolicy"/>).
    /// </summary>
    public sealed class EscoApiClient : IEscoPageSource, IDisposable
    {
        private readonly HttpClient _http;
        private readonly EscoOptions _options;
        private readonly SemaphoreSlim _slots;
        private readonly Action<string>? _log;
        private readonly Func<TimeSpan, CancellationToken, Task> _delay;
        private readonly Func<double> _random;

        /// <param name="http">Use <see cref="CreateHttpClient"/>; tests pass a client with a fake handler.</param>
        /// <param name="delay">Replaces Task.Delay in tests, so retries don't really wait.</param>
        /// <param name="random">Replaces the jitter source in tests.</param>
        public EscoApiClient(
            HttpClient http,
            EscoOptions options,
            Action<string>? log = null,
            Func<TimeSpan, CancellationToken, Task>? delay = null,
            Func<double>? random = null)
        {
            ArgumentNullException.ThrowIfNull(http);
            ArgumentNullException.ThrowIfNull(options);
            options.Validate();

            _http = http;
            _options = options;
            _slots = new SemaphoreSlim(options.MaxConcurrentRequests, options.MaxConcurrentRequests);
            _log = log;
            _delay = delay ?? Task.Delay;
            _random = random ?? Random.Shared.NextDouble;
        }

        /// <summary>
        /// An HttpClient for ESCO: gzip/brotli accepted (pages shrink about tenfold), a generic
        /// User-Agent, and a response size limit. Its own timeout is off because we time each attempt.
        /// </summary>
        public static HttpClient CreateHttpClient(EscoOptions options)
        {
            var handler = new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            };
            var client = new HttpClient(handler)
            {
                Timeout = Timeout.InfiniteTimeSpan,
                MaxResponseContentBufferSize = options.MaxResponseBytes,
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(EscoOptions.UserAgent);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            return client;
        }

        public async Task CheckVersionAsync(CancellationToken cancellationToken)
        {
            try
            {
                await GetStringAsync(EscoListing.VersionCheckUrl(_options.Version), cancellationToken).ConfigureAwait(false);
            }
            catch (EscoApiException ex)
            {
                throw new EscoApiException($"ESCO version check for '{_options.Version}' failed. {ex.Message}", ex);
            }
        }

        public Task<string> GetPageAsync(EscoListing listing, int pageIndex, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(listing);
            ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
            return GetStringAsync(listing.PageUrl(_options.Version, pageIndex, _options.PageSize), cancellationToken);
        }

        /// <summary>GET with retries. Throws <see cref="EscoApiException"/> when it gives up.</summary>
        public async Task<string> GetStringAsync(string relativeUrl, CancellationToken cancellationToken)
        {
            var uri = new Uri(_options.BaseUri, relativeUrl);

            for (var attempt = 1; ; attempt++)
            {
                AttemptResult result;

                await _slots.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    result = await SendOnceAsync(uri, cancellationToken).ConfigureAwait(false);

                    // Polite pause: the slot stays taken a little longer, which spaces out requests.
                    if (_options.DelayBetweenRequests > TimeSpan.Zero)
                    {
                        await _delay(_options.DelayBetweenRequests, cancellationToken).ConfigureAwait(false);
                    }
                }
                finally
                {
                    _slots.Release();
                }

                if (result.Body is not null)
                {
                    return result.Body;
                }
                if (!result.Retryable)
                {
                    throw new EscoApiException($"ESCO refused {uri.PathAndQuery}: {result.Failure}.");
                }
                if (attempt >= _options.MaxAttempts)
                {
                    throw new EscoApiException(
                        $"ESCO request {uri.PathAndQuery} failed after {attempt} attempts: {result.Failure}.");
                }

                var wait = EscoRetryPolicy.Backoff(_options, attempt, result.RetryAfter, _random());
                _log?.Invoke(
                    $"ESCO {uri.PathAndQuery}: {result.Failure}; retry {attempt} of {_options.MaxAttempts - 1} in {wait.TotalSeconds:0.#} s");
                await _delay(wait, cancellationToken).ConfigureAwait(false);
            }
        }

        private async Task<AttemptResult> SendOnceAsync(Uri uri, CancellationToken cancellationToken)
        {
            using var perAttempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            perAttempt.CancelAfter(_options.RequestTimeout);

            try
            {
                using var response = await _http
                    .GetAsync(uri, HttpCompletionOption.ResponseContentRead, perAttempt.Token)
                    .ConfigureAwait(false);
                var body = await response.Content.ReadAsStringAsync(perAttempt.Token).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    return new AttemptResult(body, null, false, null);
                }

                var failure = $"HTTP {(int)response.StatusCode}";
                var message = EscoRetryPolicy.ErrorMessageOf(body);
                if (message is not null)
                {
                    failure += $" ({message})";
                }

                return EscoRetryPolicy.IsRetryable(response.StatusCode, body)
                    ? new AttemptResult(null, failure, true, RetryAfterOf(response))
                    : new AttemptResult(null, failure, false, null);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new AttemptResult(null, $"no response within {_options.RequestTimeout.TotalSeconds:0} s", true, null);
            }
            catch (HttpRequestException ex)
            {
                return new AttemptResult(null, $"network error ({ex.HttpRequestError})", true, null);
            }
        }

        private static TimeSpan? RetryAfterOf(HttpResponseMessage response)
        {
            var header = response.Headers.RetryAfter;
            if (header?.Delta is { } delta)
            {
                return delta;
            }
            if (header?.Date is { } date)
            {
                var wait = date - DateTimeOffset.UtcNow;
                return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
            }
            return null;
        }

        public void Dispose() => _slots.Dispose();

        private sealed record AttemptResult(string? Body, string? Failure, bool Retryable, TimeSpan? RetryAfter);
    }
}
