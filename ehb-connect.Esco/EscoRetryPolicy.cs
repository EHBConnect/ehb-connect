using System.Net;
using System.Text.Json;

namespace ehb_connect.Esco
{
    /// <summary>
    /// Which failures are worth retrying, and how long to wait. Written by hand instead of using
    /// Polly: no extra package (dev rule 14), and the whole policy fits on one screen.
    /// </summary>
    public static class EscoRetryPolicy
    {
        /// <summary>We wait for a server's Retry-After, but never longer than this.</summary>
        public static readonly TimeSpan MaxRetryAfter = TimeSpan.FromMinutes(5);

        /// <summary>
        /// Timeouts (408), rate limiting (429) and server errors (5xx) are retried. ESCO also answers
        /// some permanent problems with a 500 (an unknown version, for example): those are not retried.
        /// </summary>
        public static bool IsRetryable(HttpStatusCode status, string? body)
        {
            var code = (int)status;
            if (code == 408 || code == 429)
            {
                return true;
            }
            return code >= 500 && !IsPermanentServerError(body);
        }

        /// <summary>ESCO reports validation errors (such as "Invalid ESCO version") as a 500 with this logref.</summary>
        public static bool IsPermanentServerError(string? body) =>
            string.Equals(ReadErrorField(body, "logref"), "ConstraintViolationException", StringComparison.Ordinal);

        /// <summary>ESCO's error message, shortened, for logs. Null when the body isn't an ESCO error.</summary>
        public static string? ErrorMessageOf(string? body)
        {
            var message = ReadErrorField(body, "message");
            return message is { Length: > 200 } ? message[..200] + "…" : message;
        }

        /// <summary>
        /// Wait before the next attempt: the server's Retry-After when it sends one, otherwise
        /// InitialBackoff doubled per failed attempt (2, 4, 8, 16 s…), capped at MaxBackoff, with
        /// ±20% jitter so four parallel workers don't retry in lockstep.
        /// </summary>
        /// <param name="failedAttempts">Attempts that failed so far (1 after the first failure).</param>
        /// <param name="random01">A random number in [0, 1).</param>
        public static TimeSpan Backoff(EscoOptions options, int failedAttempts, TimeSpan? retryAfter, double random01)
        {
            if (retryAfter is { } serverWait && serverWait > TimeSpan.Zero)
            {
                return serverWait <= MaxRetryAfter ? serverWait : MaxRetryAfter;
            }

            var exponent = Math.Min(Math.Max(failedAttempts - 1, 0), 30);
            var wait = options.InitialBackoff * Math.Pow(2, exponent);
            if (wait > options.MaxBackoff)
            {
                wait = options.MaxBackoff;
            }
            return wait * (0.8 + 0.4 * random01);
        }

        private static string? ReadErrorField(string? body, string field)
        {
            if (string.IsNullOrWhiteSpace(body) || body.Length > 100_000)
            {
                return null;
            }
            try
            {
                using var doc = JsonDocument.Parse(body);
                return doc.RootElement.ValueKind == JsonValueKind.Object
                    && doc.RootElement.TryGetProperty(field, out var value)
                    && value.ValueKind == JsonValueKind.String
                        ? value.GetString()
                        : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
