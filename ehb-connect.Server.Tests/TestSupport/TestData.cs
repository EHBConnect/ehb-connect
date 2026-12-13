using ehb_connect.Server.Data;
using ehb_connect.Server.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ehb_connect.Server.Tests.TestSupport
{
    /// <summary>Ids of the test catalogue (a small, hand-made slice of ESCO-like data).</summary>
    public sealed record TestSkills(
        int IctGroup,
        int Dbms,
        int PostgreSql,
        int MySql,
        int SqlServer,
        int Sql,
        int Programming,
        int CSharp,
        int Python,
        int Cobol,
        int VisualBasic6,
        int TestCoverage);

    /// <summary>
    /// The test catalogue:
    /// <code>
    /// ICT skills (group, enabled)
    /// ├─ database management systems ─┬─ PostgreSQL   (label "Postgres"; in collection Digital)
    /// │                               ├─ MySQL        (in collection Digital)
    /// │                               └─ SQL Server   (label "MS SQL Server")
    /// ├─ SQL  (essential for PostgreSQL)
    /// ├─ computer programming (nl "computerprogrammering", nl label "programmeren")
    /// │   ├─ C#, Python
    /// │   ├─ COBOL            (disabled; in collection Green)
    /// │   └─ Visual Basic 6   (inactive: gone from ESCO)
    /// └─ 100% test coverage   (a literal % for the LIKE-escaping tests)
    /// </code>
    /// MySQL is optional for SQL Server (an optional relation, ignored by the matcher).
    /// </summary>
    public static class TestCatalogue
    {
        public static async Task<TestSkills> SeedAsync(ApplicationDbContext db)
        {
            Skill Add(string name, SkillKind kind = SkillKind.Skill, bool enabled = true, bool active = true, string? nameNl = null)
            {
                var skill = new Skill
                {
                    Name = name, NameNl = nameNl, Kind = kind, Source = SkillSource.EhB,
                    IsEnabled = enabled, IsActive = active
                };
                db.Skills.Add(skill);
                return skill;
            }

            var ict = Add("ICT skills", SkillKind.Group);
            var dbms = Add("database management systems");
            var postgres = Add("PostgreSQL");
            var mysql = Add("MySQL");
            var sqlServer = Add("SQL Server");
            var sql = Add("SQL");
            var programming = Add("computer programming", nameNl: "computerprogrammering");
            var csharp = Add("C#");
            var python = Add("Python");
            var cobol = Add("COBOL", enabled: false);
            var vb6 = Add("Visual Basic 6", active: false);
            var coverage = Add("100% test coverage");
            await db.SaveChangesAsync();

            void Link(Skill parent, Skill child) => db.SkillHierarchy.Add(new SkillHierarchy
            {
                ParentSkillId = parent.SkillId,
                ChildSkillId = child.SkillId,
                Type = parent.Kind == SkillKind.Group ? SkillHierarchyType.BroaderGroup : SkillHierarchyType.BroaderSkill
            });

            Link(ict, dbms);
            Link(ict, sql);
            Link(ict, programming);
            Link(ict, coverage);
            Link(dbms, postgres);
            Link(dbms, mysql);
            Link(dbms, sqlServer);
            Link(programming, csharp);
            Link(programming, python);
            Link(programming, cobol);
            Link(programming, vb6);

            db.SkillRelations.Add(new SkillRelation { FromSkillId = sql.SkillId, ToSkillId = postgres.SkillId, Type = SkillRelationType.Essential });
            db.SkillRelations.Add(new SkillRelation { FromSkillId = mysql.SkillId, ToSkillId = sqlServer.SkillId, Type = SkillRelationType.Optional });

            db.SkillLabels.Add(new SkillLabel { SkillId = postgres.SkillId, Language = "en", Label = "Postgres" });
            db.SkillLabels.Add(new SkillLabel { SkillId = sqlServer.SkillId, Language = "en", Label = "MS SQL Server" });
            db.SkillLabels.Add(new SkillLabel { SkillId = programming.SkillId, Language = "nl", Label = "programmeren" });

            db.SkillCollections.Add(new SkillCollection { SkillId = postgres.SkillId, Collection = "Digital" });
            db.SkillCollections.Add(new SkillCollection { SkillId = mysql.SkillId, Collection = "Digital" });
            db.SkillCollections.Add(new SkillCollection { SkillId = ict.SkillId, Collection = "Digital" });
            db.SkillCollections.Add(new SkillCollection { SkillId = cobol.SkillId, Collection = "Green" });

            await db.SaveChangesAsync();

            return new TestSkills(ict.SkillId, dbms.SkillId, postgres.SkillId, mysql.SkillId, sqlServer.SkillId, sql.SkillId,
                programming.SkillId, csharp.SkillId, python.SkillId, cobol.SkillId, vb6.SkillId, coverage.SkillId);
        }
    }

    /// <summary>Fictitious people and projects (dev rule 15). Every e-mail is @example.com.</summary>
    public sealed record TestPeople(
        string Owner,
        string CoOwner,
        string Member,
        string Alice,
        string Bob,
        string Carol,
        string Dave,
        string Hidden,
        string Locked,
        string Admin,
        string LockedAdmin,
        string Promoted,
        int ProjectId,
        int ProjectWithoutSkillsId)
    {
        public static string Email(string name) => $"{name.ToLowerInvariant()}@example.com";
    }

    public static class TestPeopleSeeder
    {
        /// <summary>
        /// Project "Demo project" (owner: Owner; co-owner: CoOwner; member: Member) needs
        /// PostgreSQL (required, min level Advanced) and C# (optional). Expected ranking:
        /// Bob 1.0 (exact), Alice 0.5 (siblings), Carol 0.367 (essential relation + same group).
        /// </summary>
        public static async Task<TestPeople> SeedAsync(IServiceProvider services, TestSkills skills, string password)
        {
            var users = services.GetRequiredService<UserManager<User>>();
            var db = services.GetRequiredService<ApplicationDbContext>();

            async Task<string> AddUser(string name, string role = "Student", bool visible = true)
            {
                var user = new User
                {
                    UserName = TestPeople.Email(name), Email = TestPeople.Email(name), EmailConfirmed = true,
                    FirstName = name, LastName = "Test", Role = role, Campus = "Kaai", Programme = "Toegepaste Informatica",
                    IsVisible = visible, ProfileUpdatedAt = DateTime.UtcNow
                };
                var result = await users.CreateAsync(user, password);
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
                }
                return user.Id;
            }

            void Offer(string userId, int skillId, SkillLevel level, bool confirmed = true) =>
                db.UserSkills.Add(new UserSkill { UserId = userId, SkillId = skillId, Intent = SkillIntent.Offered, Level = level, IsConfirmed = confirmed });

            var owner = await AddUser("Owner");
            var coOwner = await AddUser("CoOwner");
            var member = await AddUser("Member");
            var alice = await AddUser("Alice");
            var bob = await AddUser("Bob");
            var carol = await AddUser("Carol");
            var dave = await AddUser("Dave");
            var hidden = await AddUser("Hidden", visible: false);
            var locked = await AddUser("Locked");
            var admin = await AddUser("Admin", role: "Admin");
            var lockedAdmin = await AddUser("LockedAdmin", role: "Admin");
            var promoted = await AddUser("Promoted");

            // Locked like UserController.DeactivateUser does it.
            var lockedUser = await users.FindByIdAsync(locked);
            await users.SetLockoutEnabledAsync(lockedUser!, true);
            await users.SetLockoutEndDateAsync(lockedUser!, DateTimeOffset.MaxValue);

            var project = new Project
            {
                Name = "Demo project", Description = "Fictitious.", OwnerId = owner,
                StartDate = new DateTime(2027, 2, 1), EndDate = new DateTime(2027, 5, 31)
            };
            var emptyProject = new Project
            {
                Name = "Project without skills", Description = "Fictitious.", OwnerId = alice,
                StartDate = new DateTime(2027, 2, 1), EndDate = new DateTime(2027, 5, 31)
            };
            db.Projects.AddRange(project, emptyProject);
            await db.SaveChangesAsync();

            db.ProjectMembers.Add(new ProjectMember { ProjectId = project.ProjectId, UserId = coOwner, MemberRole = MemberRole.Owner, JoinedAt = DateTime.UtcNow });
            db.ProjectMembers.Add(new ProjectMember { ProjectId = project.ProjectId, UserId = member, MemberRole = MemberRole.Member, JoinedAt = DateTime.UtcNow });
            db.ProjectSkills.Add(new ProjectSkill { ProjectId = project.ProjectId, SkillId = skills.PostgreSql, IsRequired = true, MinLevel = SkillLevel.Advanced });
            db.ProjectSkills.Add(new ProjectSkill { ProjectId = project.ProjectId, SkillId = skills.CSharp, IsRequired = false });

            // Would all rank first if the privacy rules didn't exclude them.
            foreach (var excluded in new[] { owner, member, hidden, locked, admin })
            {
                Offer(excluded, skills.PostgreSql, SkillLevel.Expert);
                Offer(excluded, skills.CSharp, SkillLevel.Expert);
            }

            Offer(alice, skills.MySql, SkillLevel.Advanced);
            Offer(alice, skills.Python, SkillLevel.Intermediate);

            Offer(bob, skills.PostgreSql, SkillLevel.Expert);
            Offer(bob, skills.CSharp, SkillLevel.Beginner);

            Offer(carol, skills.Sql, SkillLevel.Advanced);
            Offer(carol, skills.CSharp, SkillLevel.Expert, confirmed: false); // a course suggestion: must not count
            db.UserSkills.Add(new UserSkill { UserId = carol, SkillId = skills.Python, Intent = SkillIntent.LookingFor });

            // Dave only wants to learn: no confirmed offered skill, so never in a ranking.
            db.UserSkills.Add(new UserSkill { UserId = dave, SkillId = skills.PostgreSql, Intent = SkillIntent.LookingFor });
            Offer(dave, skills.CSharp, SkillLevel.Expert, confirmed: false);

            await db.SaveChangesAsync();

            return new TestPeople(owner, coOwner, member, alice, bob, carol, dave, hidden, locked, admin, lockedAdmin, promoted,
                project.ProjectId, emptyProject.ProjectId);
        }
    }

    /// <summary>An open in-memory SQLite database with the app's schema (EnsureCreated, no migrations).</summary>
    public sealed class SqliteTestDatabase : IAsyncDisposable
    {
        public SqliteConnection Connection { get; } = new("DataSource=:memory:");

        public static async Task<SqliteTestDatabase> CreateAsync()
        {
            var database = new SqliteTestDatabase();
            await database.Connection.OpenAsync();
            await using var db = database.NewContext();
            await db.Database.EnsureCreatedAsync();
            return database;
        }

        public ApplicationDbContext NewContext() =>
            new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(Connection).Options);

        public ValueTask DisposeAsync() => Connection.DisposeAsync();
    }
}
