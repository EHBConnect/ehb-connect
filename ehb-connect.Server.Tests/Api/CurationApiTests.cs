using System.Net;
using System.Net.Http.Json;
using System.Text;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace ehb_connect.Server.Tests.Api
{
    /// <summary>PUT /api/admin/skills/...: what curation changes, and what it deliberately doesn't.</summary>
    public class CurationApiTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _api;

        public CurationApiTests(ApiFactory api)
        {
            _api = api;
        }

        private Task<bool> IsEnabledAsync(int skillId) =>
            _api.WithDbAsync((db, _) => db.Skills.Where(s => s.SkillId == skillId).Select(s => s.IsEnabled).SingleAsync());

        [Fact]
        public async Task Disabling_by_id_counts_groups_unknown_ids_and_duplicates()
        {
            var admin = await _api.LoginAsync("Admin");
            var ids = new[] { _api.Skills.MySql, _api.Skills.IctGroup, 999_999, _api.Skills.MySql };

            var response = await admin.PutAsJsonAsync("/api/admin/skills/enabled", new { skillIds = ids, isEnabled = false });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(new CurationResultDto(Requested: 3, Updated: 1, Unchanged: 0, NotFound: 1, GroupsIgnored: 1),
                await response.Content.ReadFromJsonAsync<CurationResultDto>());
            Assert.False(await IsEnabledAsync(_api.Skills.MySql));
            Assert.True(await IsEnabledAsync(_api.Skills.IctGroup)); // groups are never touched
        }

        [Fact]
        public async Task A_disabled_skill_disappears_from_search_at_once_but_existing_matches_keep_it()
        {
            var admin = await _api.LoginAsync("Admin");
            var owner = await _api.LoginAsync("Owner");

            var response = await admin.PutAsJsonAsync("/api/admin/skills/enabled",
                new { skillIds = new[] { _api.Skills.PostgreSql }, isEnabled = false });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            // Search reads IsEnabled from the database: no cache to refresh.
            var search = await owner.GetFromJsonAsync<List<SkillSearchResultDto>>("/api/skills/search?q=postgres");
            Assert.Empty(search!);

            // Decision 1: the project still needs PostgreSQL and Bob still offers it.
            var match = await owner.GetFromJsonAsync<MatchDto>($"/api/projects/{_api.People.ProjectId}/candidates/{_api.People.Bob}");
            Assert.Equal(1.0, match!.Score);
            Assert.Equal("Exact", match.Skills[0].Kind);
        }

        [Fact]
        public async Task Enabling_a_collection_enables_its_skills()
        {
            var admin = await _api.LoginAsync("Admin");
            Assert.False(await IsEnabledAsync(_api.Skills.Cobol));

            var response = await admin.PutAsJsonAsync("/api/admin/skills/collections/enabled", new { collection = "Green", isEnabled = true });

            Assert.Equal(new CurationResultDto(Requested: 1, Updated: 1, Unchanged: 0, NotFound: 0, GroupsIgnored: 0),
                await response.Content.ReadFromJsonAsync<CurationResultDto>());
            Assert.True(await IsEnabledAsync(_api.Skills.Cobol));
            var search = await admin.GetFromJsonAsync<List<SkillSearchResultDto>>("/api/skills/search?q=cobol");
            Assert.Equal("COBOL", Assert.Single(search!).Name);
        }

        [Fact]
        public async Task A_collection_with_a_group_skips_the_group()
        {
            var admin = await _api.LoginAsync("Admin");

            var result = await (await admin.PutAsJsonAsync("/api/admin/skills/collections/enabled",
                    new { collection = "Digital", isEnabled = true }))
                .Content.ReadFromJsonAsync<CurationResultDto>();

            Assert.Equal(3, result!.Requested);
            Assert.Equal(1, result.GroupsIgnored);
            Assert.Equal(0, result.NotFound);
        }

        [Fact]
        public async Task An_unknown_collection_gets_404()
        {
            var admin = await _api.LoginAsync("Admin");

            var response = await admin.PutAsJsonAsync("/api/admin/skills/collections/enabled", new { collection = "No such collection", isEnabled = true });

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        public static TheoryData<string, string> InvalidBodies() => new()
        {
            { "/api/admin/skills/enabled", """{"skillIds":[1]}""" },                       // isEnabled missing: must not mean false
            { "/api/admin/skills/enabled", """{"skillIds":[],"isEnabled":false}""" },
            { "/api/admin/skills/enabled", """{"isEnabled":false}""" },
            { "/api/admin/skills/enabled", "{\"skillIds\":[" + string.Join(",", Enumerable.Range(1, 1001)) + "],\"isEnabled\":false}" },
            { "/api/admin/skills/enabled", """{"skillIds":[1],"isEnabled":"yes"}""" },
            { "/api/admin/skills/enabled", "not json" },
            { "/api/admin/skills/collections/enabled", """{"isEnabled":true}""" },
            { "/api/admin/skills/collections/enabled", "{\"collection\":\"" + new string('x', 101) + "\",\"isEnabled\":true}" },
        };

        [Theory]
        [MemberData(nameof(InvalidBodies))]
        public async Task Invalid_bodies_get_a_controlled_400_and_change_nothing(string url, string body)
        {
            var admin = await _api.LoginAsync("Admin");
            var enabledBefore = await _api.WithDbAsync((db, _) => db.Skills.CountAsync(s => s.IsEnabled));

            var response = await admin.PutAsync(url, new StringContent(body, Encoding.UTF8, "application/json"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await ApiAssert.NoTechnicalDetailsAsync(response);
            Assert.Equal(enabledBefore, await _api.WithDbAsync((db, _) => db.Skills.CountAsync(s => s.IsEnabled)));
        }
    }
}
