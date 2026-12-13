using System.Net;
using System.Net.Http.Json;
using ehb_connect.Server.Models;
using ehb_connect.Server.Tests.TestSupport;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace ehb_connect.Server.Tests.Api
{
    /// <summary>Who may call what: SAT 10 (anonymous), Admin policy (ASVS 8.2.1, R05).</summary>
    public class AuthorizationApiTests : IClassFixture<ApiFactory>
    {
        private readonly ApiFactory _api;

        public AuthorizationApiTests(ApiFactory api)
        {
            _api = api;
        }

        [Theory]
        [InlineData("/api/skills/search?q=sql")]
        [InlineData("/api/projects/1/match")]
        [InlineData("/api/projects/1/candidates")]
        [InlineData("/api/projects/1/candidates/some-user")]
        public async Task Anonymous_reads_get_401(string url)
        {
            var response = await _api.Anonymous().GetAsync(url);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Theory]
        [InlineData("/api/admin/skills/enabled")]
        [InlineData("/api/admin/skills/collections/enabled")]
        public async Task Anonymous_curation_gets_401(string url)
        {
            var response = await _api.Anonymous().PutAsJsonAsync(url, new { skillIds = new[] { 1 }, collection = "Digital", isEnabled = true });

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Theory]
        [InlineData("/api/admin/skills/enabled")]
        [InlineData("/api/admin/skills/collections/enabled")]
        public async Task A_student_gets_403_on_curation(string url)
        {
            var client = await _api.LoginAsync("Alice");

            var response = await client.PutAsJsonAsync(url, new { skillIds = new[] { _api.Skills.Cobol }, collection = "Green", isEnabled = true });

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            var cobol = await _api.WithDbAsync((db, _) => db.Skills.FindAsync(_api.Skills.Cobol).AsTask());
            Assert.False(cobol!.IsEnabled);
        }

        [Fact]
        public async Task An_admin_may_curate()
        {
            var client = await _api.LoginAsync("Admin");

            // Enabling an already enabled skill: allowed, changes nothing.
            var response = await client.PutAsJsonAsync("/api/admin/skills/enabled", new { skillIds = new[] { _api.Skills.Sql }, isEnabled = true });

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task The_admin_role_is_read_from_the_database_on_every_request()
        {
            var client = await _api.LoginAsync("Promoted");
            var body = new { skillIds = new[] { _api.Skills.Sql }, isEnabled = true };
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/api/admin/skills/enabled", body)).StatusCode);

            // Same cookie, role changed in the database: applies on the next request.
            await SetRoleAsync(_api.People.Promoted, "Admin");

            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/admin/skills/enabled", body)).StatusCode);
        }

        [Fact]
        public async Task A_deactivated_admin_loses_admin_rights_although_the_cookie_still_works()
        {
            var client = await _api.LoginAsync("LockedAdmin");
            var body = new { skillIds = new[] { _api.Skills.Sql }, isEnabled = true };
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/admin/skills/enabled", body)).StatusCode);

            // What UserController.DeactivateUser does: a lockout, no new security stamp (ASVS 7.4.2 not met yet).
            await _api.WithDbAsync(async (_, services) =>
            {
                var users = services.GetRequiredService<UserManager<User>>();
                var admin = await users.FindByIdAsync(_api.People.LockedAdmin);
                await users.SetLockoutEnabledAsync(admin!, true);
                return await users.SetLockoutEndDateAsync(admin!, DateTimeOffset.MaxValue);
            });

            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/skills/search?q=sql")).StatusCode); // still logged in
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/api/admin/skills/enabled", body)).StatusCode);
        }

        private Task<int> SetRoleAsync(string userId, string role) =>
            _api.WithDbAsync(async (db, _) =>
            {
                var user = await db.Users.FindAsync(userId);
                user!.Role = role;
                return await db.SaveChangesAsync();
            });
    }
}
