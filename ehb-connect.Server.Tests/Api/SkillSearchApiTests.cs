using System.Net;
using System.Net.Http.Json;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Tests.TestSupport;

namespace ehb_connect.Server.Tests.Api
{
    /// <summary>GET /api/skills/search, including SAT 12 (input handling) and SAT 13 (no technical details).</summary>
    public class SkillSearchApiTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _api;

        public SkillSearchApiTests(ApiFactory api)
        {
            _api = api;
        }

        private async Task<List<SkillSearchResultDto>> SearchAsync(string q, int? take = null)
        {
            var client = await _api.LoginAsync("Alice");
            var url = "/api/skills/search?q=" + Uri.EscapeDataString(q) + (take is null ? "" : $"&take={take}");
            var response = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<List<SkillSearchResultDto>>())!;
        }

        [Fact]
        public async Task Exact_name_first_then_names_starting_with_the_term_then_names_containing_it()
        {
            var results = await SearchAsync("sql");

            Assert.Equal(["SQL", "SQL Server", "MySQL", "PostgreSQL"], results.Select(r => r.Name));
            Assert.All(results, r => Assert.Null(r.MatchedLabel));
        }

        [Fact]
        public async Task An_alternative_label_finds_the_skill_and_says_which_label_matched()
        {
            var results = await SearchAsync("MS SQL");

            var result = Assert.Single(results);
            Assert.Equal(_api.Skills.SqlServer, result.SkillId);
            Assert.Equal("MS SQL Server", result.MatchedLabel);
        }

        [Fact]
        public async Task Dutch_names_and_Dutch_labels_are_searched()
        {
            var byName = Assert.Single(await SearchAsync("computerprog"));
            var byLabel = Assert.Single(await SearchAsync("programmeren"));

            Assert.Equal("computerprogrammering", byName.NameNl);
            Assert.Null(byName.MatchedLabel);
            Assert.Equal(_api.Skills.Programming, byLabel.SkillId);
            Assert.Equal("programmeren", byLabel.MatchedLabel);
        }

        [Theory]
        [InlineData("COBOL")]          // disabled
        [InlineData("Visual Basic")]   // inactive: gone from ESCO
        [InlineData("ICT skills")]     // a group, even though it's enabled
        public async Task Only_enabled_active_skills_are_found_never_groups(string q)
        {
            Assert.Empty(await SearchAsync(q));
        }

        [Fact]
        public async Task Take_limits_the_results()
        {
            Assert.Equal(2, (await SearchAsync("sql", take: 2)).Count);
        }

        [Fact]
        public async Task Wildcards_in_the_input_are_matched_literally()
        {
            Assert.Equal(["100% test coverage"], (await SearchAsync("0%")).Select(r => r.Name));
            Assert.Empty(await SearchAsync("%%")); // unescaped, this would match every skill
            Assert.Empty(await SearchAsync("c_"));  // unescaped, this would match "C#"
            Assert.Empty(await SearchAsync("' OR 1=1 --"));
        }

        [Theory]
        [InlineData("/api/skills/search")]                   // q missing
        [InlineData("/api/skills/search?q=a")]               // too short
        [InlineData("/api/skills/search?q=%20%20a%20%20")]   // too short after trimming
        [InlineData("/api/skills/search?q=sql&take=0")]
        [InlineData("/api/skills/search?q=sql&take=21")]
        [InlineData("/api/skills/search?q=sql&take=abc")]
        public async Task Invalid_input_gets_a_controlled_400(string url)
        {
            var client = await _api.LoginAsync("Alice");

            var response = await client.GetAsync(url);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await ApiAssert.NoTechnicalDetailsAsync(response);
        }

        [Fact]
        public async Task An_overly_long_search_text_gets_a_controlled_400()
        {
            var client = await _api.LoginAsync("Alice");

            var response = await client.GetAsync("/api/skills/search?q=" + new string('a', 101));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await ApiAssert.NoTechnicalDetailsAsync(response);
        }
    }

    internal static class ApiAssert
    {
        /// <summary>SAT 13: no stack trace, SQL or file paths in an error response.</summary>
        public static async Task NoTechnicalDetailsAsync(HttpResponseMessage response)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.DoesNotContain("   at ", body);
            Assert.DoesNotContain("Exception", body);
            Assert.DoesNotContain("SELECT", body);
            Assert.DoesNotContain(".cs:line", body);
        }
    }
}
