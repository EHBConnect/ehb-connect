using System.Net;
using ehb_connect.Server.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace ehb_connect.Server.Tests.Api
{
    public class UserSkillsApiTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _api;

        public UserSkillsApiTests(ApiFactory api)
        {
            _api = api;
        }

        [Fact]
        public async Task A_cannot_delete_Bs_skill()
        {
            // 1. Log in as user A
            var client = await _api.LoginAsync("Alice");

            // 2. A tries to delete a skill that only B has
            var response = await client.DeleteAsync("/api/userskills/" + _api.Skills.PostgreSql);
            Assert.Equal( HttpStatusCode.NotFound , response.StatusCode);

            // 3. B's skill must still exist in the database
            var stillThere = await _api.WithDbAsync((db, _) =>
                db.UserSkills.AnyAsync(us => us.UserId == _api.People.Bob && us.SkillId == _api.Skills.PostgreSql));
            Assert.True(stillThere);
        }
    }
}