using System.Net;
using System.Net.Http.Json;
using ehb_connect.Server.Tests.TestSupport;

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
        public async Task Wrong_passwords_lock_the_login_but_never_block_a_logged_in_admin()
        {
            var client = await _api.LoginAsync("LockedAdmin");
            var body = new { skillIds = new[] { _api.Skills.Sql }, isEnabled = true };

            // Anyone can lock an account by guessing five times (R01): that must not take admin rights away.
            var attacker = _api.Anonymous();
            for (var attempt = 0; attempt < 5; attempt++)
            {
                await attacker.PostAsJsonAsync("/login?useCookies=true",
                    new { email = TestPeople.Email("LockedAdmin"), password = "wrong-" + _api.Password });
            }
            var login = await attacker.PostAsJsonAsync("/login?useCookies=true",
                new { email = TestPeople.Email("LockedAdmin"), password = _api.Password });
            Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode); // really locked: the right password is refused too

            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/admin/skills/enabled", body)).StatusCode);
        }

        [Fact]
        public async Task A_deleted_admin_loses_the_session_on_the_next_request()
        {
            // Why the Admin policy needs no account check of its own: the security stamp is checked on every
            // request (R03), and a deleted account has none (ASVS 7.4.2).
            var client = await _api.LoginAsync("DeletedAdmin");
            var body = new { skillIds = new[] { _api.Skills.Sql }, isEnabled = true };
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync("/api/admin/skills/enabled", body)).StatusCode);

            var otherAdmin = await _api.LoginAsync("Admin");
            Assert.Equal(HttpStatusCode.OK, (await otherAdmin.DeleteAsync("/api/user/" + _api.People.DeletedAdmin)).StatusCode);

            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync("/api/admin/skills/enabled", body)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/skills/search?q=sql")).StatusCode);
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
