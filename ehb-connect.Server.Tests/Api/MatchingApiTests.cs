using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Tests.TestSupport;

namespace ehb_connect.Server.Tests.Api
{
    /// <summary>
    /// The matching endpoints on the test data (TestPeopleSeeder): who may see what (ASVS 8.2.2, R04, SAT 1),
    /// who is never matched (SAT 3), what a response contains (R10, SAT 5) and the explanations.
    /// </summary>
    public class MatchingApiTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _api;

        public MatchingApiTests(ApiFactory api)
        {
            _api = api;
        }

        private string Candidates(int? projectId = null) => $"/api/projects/{projectId ?? _api.People.ProjectId}/candidates";

        private async Task<CandidateRankingDto> RankingAsOwnerAsync(string query = "")
        {
            var client = await _api.LoginAsync("Owner");
            var response = await client.GetAsync(Candidates() + query);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<CandidateRankingDto>())!;
        }

        [Fact]
        public async Task The_owner_gets_students_ranked_by_score()
        {
            var ranking = await RankingAsOwnerAsync();

            Assert.Equal(["Bob", "Alice", "Carol"], ranking.Candidates.Select(c => c.Student.FirstName));
            Assert.Equal([1.0, 0.5, 0.367], ranking.Candidates.Select(c => c.Score));
        }

        [Fact]
        public async Task Hidden_and_non_student_profiles_and_the_owner_are_never_ranked()
        {
            var ids = (await RankingAsOwnerAsync()).Candidates.Select(c => c.Student.Id).ToList();

            // Each of these offers PostgreSQL and C# at Expert level: they'd rank first otherwise.
            Assert.DoesNotContain(_api.People.Hidden, ids);  // SAT 3
            Assert.DoesNotContain(_api.People.Admin, ids);   // not a student
            Assert.DoesNotContain(_api.People.Owner, ids);   // their own project
            Assert.DoesNotContain(_api.People.Dave, ids);    // only LookingFor / unconfirmed skills
        }

        [Fact]
        public async Task The_response_has_public_profile_fields_only_no_email()
        {
            var client = await _api.LoginAsync("Owner");

            var json = await client.GetStringAsync(Candidates());

            Assert.DoesNotContain("@example.com", json);
            var studentFields = PropertyNames(JsonDocument.Parse(json).RootElement.GetProperty("candidates")[0].GetProperty("student"));
            Assert.Equal(
                ["availability", "bio", "campus", "firstName", "id", "lastName", "profileUpdatedAt", "programme"],
                studentFields.Order());
        }

        private static IEnumerable<string> PropertyNames(JsonElement element) =>
            element.EnumerateObject().Select(p => p.Name).ToList();

        [Fact]
        public async Task Each_candidate_comes_with_a_per_skill_explanation()
        {
            var ranking = await RankingAsOwnerAsync();
            var alice = ranking.Candidates.Single(c => c.Student.FirstName == "Alice");
            var carol = ranking.Candidates.Single(c => c.Student.FirstName == "Carol");

            var postgres = alice.Skills[0];
            Assert.Equal("PostgreSQL", postgres.ProjectSkill.Name);
            Assert.True(postgres.IsRequired);
            Assert.Equal("Sibling", postgres.Kind);
            Assert.Equal("MySQL", postgres.MatchedBy!.Name);
            Assert.Equal("database management systems", postgres.Via!.Name);
            Assert.Equal("Matched via MySQL → database management systems ← PostgreSQL: both are kinds of database management systems.",
                postgres.Explanation);

            Assert.Equal("EssentialRelation", carol.Skills[0].Kind);
            Assert.Equal("Matched via SQL: SQL is essential for PostgreSQL.", carol.Skills[0].Explanation);
            // Carol's unconfirmed C# (a course suggestion) doesn't count: C# only matches through the skill group.
            Assert.Equal("SameGroup", carol.Skills[1].Kind);
        }

        [Fact]
        public async Task The_minimum_level_is_a_name_in_the_json_or_null()
        {
            var client = await _api.LoginAsync("Owner");

            var json = await client.GetStringAsync(Candidates());

            var skills = JsonDocument.Parse(json).RootElement.GetProperty("candidates")[0].GetProperty("skills");
            Assert.Equal("Advanced", skills[0].GetProperty("minLevel").GetString()); // PostgreSQL
            Assert.Equal(JsonValueKind.Null, skills[1].GetProperty("minLevel").ValueKind); // C#: no minimum
        }

        [Fact]
        public async Task Take_limits_the_ranking()
        {
            var ranking = await RankingAsOwnerAsync("?take=1");

            Assert.Equal("Bob", Assert.Single(ranking.Candidates).Student.FirstName);
        }

        [Fact]
        public async Task An_admin_who_is_not_the_owner_may_see_the_ranking()
        {
            var client = await _api.LoginAsync("Admin");

            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Candidates())).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Candidates() + "/" + _api.People.Bob)).StatusCode);
        }

        [Theory]
        [InlineData("Alice")] // owns another project, not this one
        [InlineData("Bob")]   // owns no project
        public async Task Others_get_403_for_the_ranking_and_for_one_candidate(string who)
        {
            var client = await _api.LoginAsync(who);

            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Candidates())).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(Candidates() + "/" + _api.People.Bob)).StatusCode);
        }

        [Fact]
        public async Task An_unknown_project_gets_404()
        {
            var client = await _api.LoginAsync("Owner");

            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Candidates(999))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/projects/999/match")).StatusCode);
        }

        [Fact]
        public async Task A_project_without_skills_ranks_nobody()
        {
            var client = await _api.LoginAsync("Alice");

            var ranking = await client.GetFromJsonAsync<CandidateRankingDto>(Candidates(_api.People.ProjectWithoutSkillsId));

            Assert.Empty(ranking!.Candidates);
        }

        [Fact]
        public async Task Invalid_take_gets_a_controlled_400()
        {
            var client = await _api.LoginAsync("Owner");

            var response = await client.GetAsync(Candidates() + "?take=51");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await ApiAssert.NoTechnicalDetailsAsync(response);
        }

        [Fact]
        public async Task The_owner_can_score_one_visible_student()
        {
            var client = await _api.LoginAsync("Owner");

            var match = await client.GetFromJsonAsync<MatchDto>(Candidates() + "/" + _api.People.Bob);

            Assert.Equal(1.0, match!.Score);
            Assert.Equal("Exact match: PostgreSQL.", match.Skills[0].Explanation);
        }

        [Fact]
        public async Task Hidden_non_student_and_unknown_profiles_answer_the_same_404()
        {
            var client = await _api.LoginAsync("Owner");
            var bodies = new List<string>();

            foreach (var id in new[] { _api.People.Hidden, _api.People.Admin, "no-such-user" })
            {
                var response = await client.GetAsync(Candidates() + "/" + id);
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
                bodies.Add(await response.Content.ReadAsStringAsync());
            }

            Assert.Single(bodies.Distinct());
        }

        [Fact]
        public async Task Wrong_passwords_lock_the_login_but_never_hide_the_student_from_matching()
        {
            // Anyone can lock an account by guessing five times (R01), so a lockout must not affect matching.
            // Carol: no other test in this class logs in as Carol.
            var attacker = _api.Anonymous();
            for (var attempt = 0; attempt < 5; attempt++)
            {
                await attacker.PostAsJsonAsync("/login?useCookies=true",
                    new { email = TestPeople.Email("Carol"), password = "wrong-" + _api.Password });
            }
            var login = await attacker.PostAsJsonAsync("/login?useCookies=true",
                new { email = TestPeople.Email("Carol"), password = _api.Password });
            Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode); // really locked: the right password is refused too

            var ranking = await RankingAsOwnerAsync();
            Assert.Contains(_api.People.Carol, ranking.Candidates.Select(c => c.Student.Id));

            var owner = await _api.LoginAsync("Owner");
            Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync(Candidates() + "/" + _api.People.Carol)).StatusCode);
        }

        [Fact]
        public async Task Every_user_can_see_their_own_score()
        {
            var client = await _api.LoginAsync("Alice");

            var match = await client.GetFromJsonAsync<MatchDto>($"/api/projects/{_api.People.ProjectId}/match");

            Assert.Equal(_api.People.Alice, match!.Student.Id);
            Assert.Equal(0.5, match.Score);
        }

        [Fact]
        public async Task A_hidden_student_still_sees_their_own_score()
        {
            var client = await _api.LoginAsync("Hidden");

            var match = await client.GetFromJsonAsync<MatchDto>($"/api/projects/{_api.People.ProjectId}/match");

            Assert.Equal(_api.People.Hidden, match!.Student.Id);
            Assert.Equal(1.0, match.Score);
        }

        [Fact]
        public async Task Without_confirmed_offered_skills_the_score_is_zero_with_an_explanation_per_skill()
        {
            var client = await _api.LoginAsync("Dave");

            var match = await client.GetFromJsonAsync<MatchDto>($"/api/projects/{_api.People.ProjectId}/match");

            Assert.Equal(0, match!.Score);
            Assert.Equal(1, match.MissingRequiredCount);
            Assert.All(match.Skills, s => Assert.Equal("None", s.Kind));
            Assert.Equal("No matching skill for PostgreSQL.", match.Skills[0].Explanation);
        }
    }
}
