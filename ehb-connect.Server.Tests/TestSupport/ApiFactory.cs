using System.Net.Http.Json;
using ehb_connect.Server.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace ehb_connect.Server.Tests.TestSupport
{
    /// <summary>
    /// The real API (Program.cs: Identity cookie, FallbackPolicy, Admin policy, controllers) in memory,
    /// on an in-memory SQLite database with the test catalogue and people. One per test class.
    /// Clients log in through the real cookie login (POST /login?useCookies=true), so the 401/403
    /// tests exercise the actual authentication setup, not a test-only scheme.
    /// </summary>
    public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        private static readonly Uri BaseAddress = new("https://localhost");
        private readonly SqliteConnection _connection = new("DataSource=:memory:");

        // Generated per run: no password literal in the repository.
        public string Password { get; } = "test-" + Guid.NewGuid().ToString("N");

        public TestSkills Skills { get; private set; } = null!;

        public TestPeople People { get; private set; } = null!;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Not Development: no appsettings.Development.json, and the production error handling is used.
            builder.UseEnvironment("Testing");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDbContext>>();
                services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(_connection));

                // Fast password hashing for the test users only.
                services.Configure<PasswordHasherOptions>(options => options.IterationCount = 1);
            });
        }

        public async Task InitializeAsync()
        {
            await _connection.OpenAsync();
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureCreatedAsync();
            Skills = await TestCatalogue.SeedAsync(db);
            People = await TestPeopleSeeder.SeedAsync(scope.ServiceProvider, Skills, Password);
        }

        async Task IAsyncLifetime.DisposeAsync()
        {
            await DisposeAsync();
            await _connection.DisposeAsync();
        }

        public HttpClient Anonymous() =>
            CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = BaseAddress, AllowAutoRedirect = false });

        /// <summary>A client with the session cookie of the given test person (e.g. "Owner").</summary>
        public async Task<HttpClient> LoginAsync(string name)
        {
            var client = Anonymous();
            var response = await client.PostAsJsonAsync("/login?useCookies=true",
                new { email = TestPeople.Email(name), password = Password });
            Assert.True(response.IsSuccessStatusCode, $"Login as {name} failed: {(int)response.StatusCode}");
            return client;
        }

        /// <summary>Runs code against the test database, e.g. to check what an endpoint wrote.</summary>
        public async Task<T> WithDbAsync<T>(Func<ApplicationDbContext, IServiceProvider, Task<T>> action)
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            return await action(db, scope.ServiceProvider);
        }
    }
}
