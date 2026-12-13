using System.Net;
using System.Text.Json;

namespace ehb_connect.Esco.Tests
{
    /// <summary>
    /// Fixtures in Fixtures/ are trimmed ESCO v1.2.0 API responses (three languages, at most three
    /// links per relation). ESCO data © European Union, reused under Commission Decision 2011/833/EU.
    /// No personal data (dev rule 15).
    /// </summary>
    internal static class Fixture
    {
        public static string Read(string name) =>
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
    }

    /// <summary>Short URIs and a fluent builder for hand-made ESCO items.</summary>
    internal static class Esco
    {
        public static string Skill(string id) => $"http://data.europa.eu/esco/skill/{id}";
        public static string Isced(string code) => $"http://data.europa.eu/esco/isced-f/{code}";
        public static string Occupation(string id) => $"http://data.europa.eu/esco/occupation/{id}";
        public static string Scheme(string id) => $"http://data.europa.eu/esco/concept-scheme/{id}";

        public static ConceptBuilder Item(string uri, string? en, string? nl = null) => new(uri, en, nl);
    }

    internal sealed class ConceptBuilder(string uri, string? en, string? nl)
    {
        private readonly Dictionary<string, List<string>> _alternatives = new();
        private readonly Dictionary<string, List<EscoLink>> _links = new();
        private string? _description;

        public ConceptBuilder Alt(string language, params string[] labels)
        {
            if (!_alternatives.TryGetValue(language, out var list))
            {
                _alternatives[language] = list = [];
            }
            list.AddRange(labels);
            return this;
        }

        public ConceptBuilder Link(string rel, string uri, string? title = null)
        {
            if (!_links.TryGetValue(rel, out var list))
            {
                _links[rel] = list = [];
            }
            list.Add(new EscoLink(uri, title));
            return this;
        }

        public ConceptBuilder Description(string text)
        {
            _description = text;
            return this;
        }

        public ConceptBuilder Type(string type) => Link(EscoRel.HasSkillType, $"http://data.europa.eu/esco/skill-type/{type}");

        public ConceptBuilder Reuse(string level) => Link(EscoRel.HasReuseLevel, $"http://data.europa.eu/esco/skill-reuse-level/{level}");

        public EscoConcept Build()
        {
            var preferred = new Dictionary<string, string>();
            if (en is not null)
            {
                preferred["en"] = en;
            }
            if (nl is not null)
            {
                preferred["nl"] = nl;
            }

            return new EscoConcept(
                uri,
                null,
                preferred,
                _alternatives.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)p.Value),
                _description,
                _links.ToDictionary(p => p.Key, p => (IReadOnlyList<EscoLink>)p.Value));
        }

        public static implicit operator EscoConcept(ConceptBuilder builder) => builder.Build();
    }

    /// <summary>Builds listing-page JSON in ESCO's shape.</summary>
    internal static class PageJson
    {
        public static string For(int total, IEnumerable<(string Uri, string Name)> items) =>
            JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["count"] = items.Count(),
                ["total"] = total,
                ["offset"] = 0,
                ["_embedded"] = items.ToDictionary(
                    i => i.Uri,
                    i => (object)new Dictionary<string, object>
                    {
                        ["uri"] = i.Uri,
                        ["className"] = "Skill",
                        ["preferredLabel"] = new Dictionary<string, string> { ["en"] = i.Name },
                    }),
            });
    }

    /// <summary>An HttpMessageHandler that answers from a script and records every request.</summary>
    internal sealed class FakeHandler(Func<HttpRequestMessage, int, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        private int _calls;
        public List<Uri> Requests { get; } = [];

        public int Calls => Volatile.Read(ref _calls);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            int call;
            lock (Requests)
            {
                Requests.Add(request.RequestUri!);
                call = ++_calls;
            }
            return respond(request, call, cancellationToken);
        }

        public static HttpResponseMessage Json(HttpStatusCode status, string body) =>
            new(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
    }

    /// <summary>Records the waits the client asks for, without really waiting.</summary>
    internal sealed class RecordedDelays
    {
        public List<TimeSpan> Waits { get; } = [];

        public Task Delay(TimeSpan wait, CancellationToken cancellationToken)
        {
            lock (Waits)
            {
                Waits.Add(wait);
            }
            return Task.CompletedTask;
        }
    }

    /// <summary>A temporary folder, removed after the test.</summary>
    internal sealed class TempDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "esco-tests-" + Guid.NewGuid().ToString("N"));

        public TempDirectory() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
                // best effort
            }
        }
    }
}
