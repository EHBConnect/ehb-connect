using System.Net;
using System.Net.Http.Json;
using ehb_connect.Server.Models;
using ehb_connect.Server.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace ehb_connect.Server.Tests.Api
{
    public class ProjectSkillsApiTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _api;

        public ProjectSkillsApiTests(ApiFactory api)
        {
            _api = api;
        }

        private Task<ProjectSkill?> RowAsync(int projectId, int skillId) =>
            _api.WithDbAsync((db, _) => db.ProjectSkills
                .AsNoTracking()
                .SingleOrDefaultAsync(ps =>
                    ps.ProjectId == projectId &&
                    ps.SkillId == skillId));

        [Fact]
        public async Task Adding_a_skill_ignores_the_supplied_weight()
        {
            var client = await _api.LoginAsync("Alice");
            var projectId = _api.People.ProjectWithoutSkillsId;
            var skillId = _api.Skills.Python;

            var response = await client.PostAsJsonAsync(
                $"/api/projects/{projectId}/skills",
                new
                {
                    skillId,
                    isRequired = true,
                    minLevel = "Advanced",
                    weight = 9.0
                });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var row = await RowAsync(projectId, skillId);

            Assert.NotNull(row);
            Assert.Null(row.Weight);
            Assert.True(row.IsRequired);
            Assert.Equal(SkillLevel.Advanced, row.MinLevel);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(3.0)]
        public async Task Updating_a_skill_preserves_the_existing_weight(
            double? existingWeight)
        {
            var client = await _api.LoginAsync("Owner");
            var projectId = _api.People.ProjectId;
            var skillId = _api.Skills.PostgreSql;

            await _api.WithDbAsync(async (db, _) =>
            {
                var skill = await db.ProjectSkills.SingleAsync(ps =>
                    ps.ProjectId == projectId &&
                    ps.SkillId == skillId);

                skill.Weight = existingWeight;

                return await db.SaveChangesAsync();
            });

            var response = await client.PutAsJsonAsync(
                $"/api/projects/{projectId}/skills/{skillId}",
                new
                {
                    isRequired = false,
                    minLevel = "Expert",
                    weight = 9.0
                });

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

            var row = await RowAsync(projectId, skillId);

            Assert.NotNull(row);
            Assert.Equal(existingWeight, row.Weight);
            Assert.False(row.IsRequired);
            Assert.Equal(SkillLevel.Expert, row.MinLevel);


            /*
            Test	                                        Verwacht resultaat
            POST met weight = 9	                            Nieuwe skill wordt opgeslagen met Weight = null
            PUT met weight = 9 bij bestaande null-waarde	Gewicht blijft null
            PUT met weight = 9 bij bestaand gewicht 3	    Gewicht blijft 3
            Wijziging van IsRequired en MinLevel	        Wordt wel correct opgeslagen

            */



        }
    }
}
