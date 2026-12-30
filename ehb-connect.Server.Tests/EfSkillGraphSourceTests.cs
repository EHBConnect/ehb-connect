using ehb_connect.Matching;
using ehb_connect.Server.Models;
using ehb_connect.Server.Skills;
using ehb_connect.Server.Tests.TestSupport;
using Microsoft.EntityFrameworkCore;

namespace ehb_connect.Server.Tests
{
    /// <summary>The loader against a real (SQLite) database with the test catalogue.</summary>
    public class EfSkillGraphSourceTests : IAsyncLifetime
    {
        private SqliteTestDatabase _database = null!;
        private TestSkills _skills = null!;

        public async Task InitializeAsync()
        {
            _database = await SqliteTestDatabase.CreateAsync();
            await using var db = _database.NewContext();
            _skills = await TestCatalogue.SeedAsync(db);
        }

        public async Task DisposeAsync() => await _database.DisposeAsync();

        [Fact]
        public async Task Loads_all_skills_including_groups_disabled_and_inactive_ones()
        {
            await using var db = _database.NewContext();

            var data = await new EfSkillGraphSource(db).LoadAsync(default);
            var (graph, report) = SkillGraphMapper.Map(data);

            Assert.Equal(12, graph.Count);
            Assert.Equal(SkillNodeKind.Group, graph.Find(_skills.IctGroup)!.Kind);
            Assert.Equal("COBOL", graph.NameOf(_skills.Cobol));          // disabled
            Assert.Equal("Visual Basic 6", graph.NameOf(_skills.VisualBasic6)); // inactive
            Assert.Equal(new SkillGraphBuildReport(Skills: 11, Groups: 1, HierarchyLinks: 11, Relations: 2, DroppedLinks: 0), report);
        }

        [Fact]
        public async Task The_loaded_graph_has_the_hierarchy_and_relations_the_matcher_needs()
        {
            await using var db = _database.NewContext();

            var (graph, _) = SkillGraphMapper.Map(await new EfSkillGraphSource(db).LoadAsync(default));

            Assert.Equal([_skills.Dbms], graph.ParentsOf(_skills.PostgreSql));
            Assert.Contains(_skills.Cobol, graph.ChildrenOf(_skills.Programming));
            Assert.Equal([_skills.IctGroup], graph.NearestGroupsOf(_skills.PostgreSql));
            Assert.True(graph.IsEssentialFor(_skills.Sql, _skills.PostgreSql));
            Assert.False(graph.IsEssentialFor(_skills.MySql, _skills.SqlServer)); // optional relation
        }

        [Fact]
        public async Task The_stamp_is_stable_while_nothing_changes()
        {
            await using var db = _database.NewContext();
            var source = new EfSkillGraphSource(db);

            Assert.Equal(await source.GetStampAsync(default), await source.GetStampAsync(default));
        }

        [Fact]
        public async Task An_import_changes_the_stamp()
        {
            await using var db = _database.NewContext();
            var source = new EfSkillGraphSource(db);
            var before = await source.GetStampAsync(default);

            // What every import does at the end (EscoDatabaseSync).
            await db.Skills.ExecuteUpdateAsync(set => set.SetProperty(s => s.LastSyncedAt, new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc)));

            Assert.NotEqual(before, await source.GetStampAsync(default));
        }

        [Fact]
        public async Task A_new_skill_or_link_changes_the_stamp()
        {
            await using var db = _database.NewContext();
            var source = new EfSkillGraphSource(db);
            var before = await source.GetStampAsync(default);

            db.SkillHierarchy.Add(new SkillHierarchy { ParentSkillId = _skills.Dbms, ChildSkillId = _skills.Sql, Type = SkillHierarchyType.BroaderSkill });
            await db.SaveChangesAsync();
            var afterLink = await source.GetStampAsync(default);

            db.Skills.Add(new Skill { Name = "Kotlin", Source = SkillSource.EhB });
            await db.SaveChangesAsync();
            var afterSkill = await source.GetStampAsync(default);

            Assert.NotEqual(before, afterLink);
            Assert.NotEqual(afterLink, afterSkill);
        }

        [Fact]
        public async Task Curation_does_not_change_the_stamp()
        {
            await using var db = _database.NewContext();
            var source = new EfSkillGraphSource(db);
            var before = await source.GetStampAsync(default);

            await db.Skills.Where(s => s.SkillId == _skills.Cobol)
                .ExecuteUpdateAsync(set => set.SetProperty(s => s.IsEnabled, true));

            Assert.Equal(before, await source.GetStampAsync(default));
        }
    }
}
