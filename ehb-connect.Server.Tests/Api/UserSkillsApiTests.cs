using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Models;
using ehb_connect.Server.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace ehb_connect.Server.Tests.Api
{
    /// <summary>
    /// Managing your own skills: ownership (ASVS 8.2.2, R04, SAT 1), login (SAT 10) and input validation.
    /// The routes have no user id, so another user's skill is "not on my profile": 404, not 403.
    /// The tests share one database: Alice and Carol are never changed, Bob, Dave and Promoted each by one test.
    /// </summary>
    public class UserSkillsApiTests : IClassFixture<ApiFactory>
    {
        private const string Url = "/api/userskills";
        private readonly ApiFactory _api;

        public UserSkillsApiTests(ApiFactory api)
        {
            _api = api;
        }

        private static string UrlOf(int skillId) => $"{Url}/{skillId}";

        private Task<UserSkill?> RowAsync(string userId, int skillId) =>
            _api.WithDbAsync((db, _) => db.UserSkills.AsNoTracking()
                .SingleOrDefaultAsync(us => us.UserId == userId && us.SkillId == skillId));

        // ---- Ownership: user A = Alice, user B = Carol, the only one with SQL (Advanced) ----

        [Fact]
        public async Task A_cannot_delete_Bs_skill()
        {
            // 1. Log in as user A
            var client = await _api.LoginAsync("Alice");

            // 2. A tries to delete a skill that only B has
            var response = await client.DeleteAsync(UrlOf(_api.Skills.Sql));
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

            // 3. B's skill must still exist in the database
            Assert.NotNull(await RowAsync(_api.People.Carol, _api.Skills.Sql));
        }

        [Fact]
        public async Task A_cannot_change_Bs_skill()
        {
            var client = await _api.LoginAsync("Alice");

            var response = await client.PutAsJsonAsync(UrlOf(_api.Skills.Sql), new { level = "Beginner" });

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(SkillLevel.Advanced, (await RowAsync(_api.People.Carol, _api.Skills.Sql))!.Level);
        }

        [Fact]
        public async Task A_only_sees_their_own_skills()
        {
            var client = await _api.LoginAsync("Alice");

            var skills = await client.GetFromJsonAsync<List<UserSkillResponseDto>>(Url);

            // Exactly Alice's own two: an empty list would fail too.
            Assert.Equal(["MySQL", "Python"], skills!.Select(s => s.Name));
        }

        [Fact]
        public async Task A_cannot_add_a_skill_to_Bs_profile()
        {
            var client = await _api.LoginAsync("Dave");

            // The user id in the body must be ignored: the user comes from the session (dev rule 2, SAT 4).
            var response = await client.PostAsJsonAsync(Url,
                new { skillId = _api.Skills.MySql, level = "Expert", userId = _api.People.Carol });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Null(await RowAsync(_api.People.Carol, _api.Skills.MySql));
            Assert.NotNull(await RowAsync(_api.People.Dave, _api.Skills.MySql));
        }

        [Fact]
        public async Task A_shared_skill_only_changes_on_your_own_profile()
        {
            // Bob, Owner, Hidden and Admin all offer C#.
            var client = await _api.LoginAsync("Bob");
            var othersBefore = await OthersWithCSharpAsync();
            Assert.NotEmpty(othersBefore);

            var put = await client.PutAsJsonAsync(UrlOf(_api.Skills.CSharp), new { level = "Intermediate" });
            Assert.Equal(HttpStatusCode.NoContent, put.StatusCode);
            Assert.Equal(SkillLevel.Intermediate, (await RowAsync(_api.People.Bob, _api.Skills.CSharp))!.Level);
            Assert.Equal(othersBefore, await OthersWithCSharpAsync());

            var delete = await client.DeleteAsync(UrlOf(_api.Skills.CSharp));
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
            Assert.Null(await RowAsync(_api.People.Bob, _api.Skills.CSharp));
            Assert.Equal(othersBefore, await OthersWithCSharpAsync());
        }

        private Task<List<string>> OthersWithCSharpAsync() =>
            _api.WithDbAsync((db, _) => db.UserSkills
                .Where(us => us.SkillId == _api.Skills.CSharp && us.UserId != _api.People.Bob)
                .OrderBy(us => us.UserId)
                .Select(us => us.UserId + ":" + us.Level)
                .ToListAsync());

        // ---- Login ----

        [Theory]
        [InlineData("GET", "")]
        [InlineData("POST", "")]
        [InlineData("PUT", "/1")]
        [InlineData("DELETE", "/1")]
        public async Task Anonymous_requests_get_401(string method, string path)
        {
            var request = new HttpRequestMessage(new HttpMethod(method), Url + path);
            if (method is "POST" or "PUT")
            {
                request.Content = JsonContent.Create(new { skillId = 1, level = "Expert" });
            }

            var response = await _api.Anonymous().SendAsync(request);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        // ---- Own skills ----

        [Fact]
        public async Task You_can_add_read_change_and_delete_your_own_skill()
        {
            var client = await _api.LoginAsync("Promoted"); // starts without skills
            var python = _api.Skills.Python;

            var post = await client.PostAsJsonAsync(Url, new { skillId = python, level = "Beginner" });
            Assert.Equal(HttpStatusCode.OK, post.StatusCode);
            var row = (await RowAsync(_api.People.Promoted, python))!;
            Assert.Equal((SkillLevel.Beginner, SkillIntent.Offered, UserSkillSource.SelfDeclared, true),
                (row.Level, row.Intent, row.Source, row.IsConfirmed));

            var skill = Assert.Single((await client.GetFromJsonAsync<JsonElement>(Url)).EnumerateArray());
            Assert.Equal(python, skill.GetProperty("skillId").GetInt32());
            Assert.Equal("Beginner", skill.GetProperty("level").GetString()); // the name, not a number

            var put = await client.PutAsJsonAsync(UrlOf(python), new { level = "Expert" });
            Assert.Equal(HttpStatusCode.NoContent, put.StatusCode);
            Assert.Equal(SkillLevel.Expert, (await RowAsync(_api.People.Promoted, python))!.Level);

            var delete = await client.DeleteAsync(UrlOf(python));
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
            Assert.Null(await RowAsync(_api.People.Promoted, python));
        }

        [Fact]
        public async Task The_list_leaves_out_unconfirmed_and_looking_for_skills()
        {
            var client = await _api.LoginAsync("Carol"); // also: C# unconfirmed, Python LookingFor

            var skills = await client.GetFromJsonAsync<List<UserSkillResponseDto>>(Url);

            Assert.Equal("SQL", Assert.Single(skills!).Name);
        }

        [Fact]
        public async Task A_duplicate_skill_gets_409_and_keeps_the_old_level()
        {
            var client = await _api.LoginAsync("Alice");

            var response = await client.PostAsJsonAsync(Url, new { skillId = _api.Skills.MySql, level = "Expert" });

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal(SkillLevel.Advanced, (await RowAsync(_api.People.Alice, _api.Skills.MySql))!.Level);
        }

        [Theory]
        [InlineData("unknown")]
        [InlineData("disabled")]
        [InlineData("inactive")]
        [InlineData("group")]
        public async Task A_skill_you_cannot_select_gets_404(string kind)
        {
            var skillId = kind switch
            {
                "unknown" => 999_999,
                "disabled" => _api.Skills.Cobol,
                "inactive" => _api.Skills.VisualBasic6,
                "group" => _api.Skills.IctGroup,
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            var client = await _api.LoginAsync("Alice");

            var response = await client.PostAsJsonAsync(Url, new { skillId, level = "Expert" });

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Null(await RowAsync(_api.People.Alice, skillId));
        }

        // ---- Input validation ----

        [Theory]
        [InlineData("""{ "skillId": SQL }""")]                    // no level
        [InlineData("""{ "skillId": SQL, "level": null }""")]
        [InlineData("""{ "skillId": SQL, "level": "Guru" }""")]
        [InlineData("""{ "skillId": SQL, "level": 99 }""")]
        [InlineData("""{ "level": "Expert" }""")]                 // no skill
        [InlineData("""{ "skillId": SQL, "level": """)]           // broken JSON
        public async Task Adding_with_invalid_input_gets_a_controlled_400(string json)
        {
            var client = await _api.LoginAsync("Alice");

            var response = await client.PostAsync(Url, Json(json));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await ApiAssert.NoTechnicalDetailsAsync(response);
            Assert.Null(await RowAsync(_api.People.Alice, _api.Skills.Sql));
        }

        [Theory]
        [InlineData("{ }")] // no level
        [InlineData("""{ "level": "Guru" }""")]
        [InlineData("""{ "level": 99 }""")]
        public async Task Changing_to_an_invalid_level_gets_a_controlled_400(string json)
        {
            var client = await _api.LoginAsync("Alice");

            var response = await client.PutAsync(UrlOf(_api.Skills.MySql), Json(json));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await ApiAssert.NoTechnicalDetailsAsync(response);
            Assert.Equal(SkillLevel.Advanced, (await RowAsync(_api.People.Alice, _api.Skills.MySql))!.Level);
        }

        private StringContent Json(string json) =>
            new(json.Replace("SQL", _api.Skills.Sql.ToString()), Encoding.UTF8, "application/json");
    }
}
