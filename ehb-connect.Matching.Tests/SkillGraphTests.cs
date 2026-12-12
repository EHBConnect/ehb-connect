using static ehb_connect.Matching.Tests.TestGraph;

namespace ehb_connect.Matching.Tests
{
    public class SkillGraphTests
    {
        private readonly SkillGraph _graph = Build();

        [Fact]
        public void ParentsOf_ReturnsBroaderSkillsOnly_NotGroups()
        {
            Assert.Equal([Dbms], _graph.ParentsOf(PostgreSql));
            Assert.Empty(_graph.ParentsOf(Dbms)); // its only parent is a group
        }

        [Fact]
        public void ParentsOf_SupportsSeveralParents()
        {
            Assert.Equal(new HashSet<int> { Dbms, QueryLanguages }, _graph.ParentsOf(SqlServer));
        }

        [Fact]
        public void ChildrenOf_ReturnsNarrowerSkills()
        {
            Assert.Equal(new HashSet<int> { MySql, PostgreSql, SqlServer }, _graph.ChildrenOf(Dbms));
        }

        [Fact]
        public void NearestGroupsOf_WalksUpToTheFirstAncestorWithAGroup()
        {
            Assert.Equal([SoftwareGroup], _graph.NearestGroupsOf(Java));       // direct
            Assert.Equal([SoftwareGroup], _graph.NearestGroupsOf(PostgreSql)); // via its parent
            Assert.Empty(_graph.NearestGroupsOf(Isolated));
        }

        [Fact]
        public void IsEssentialFor_IsDirectional_AndIgnoresOptionalRelations()
        {
            Assert.True(_graph.IsEssentialFor(Sql, PostgreSql));
            Assert.False(_graph.IsEssentialFor(PostgreSql, Sql));
            Assert.False(_graph.IsEssentialFor(Teamwork, PublicSpeaking));
        }

        [Fact]
        public void NameOf_FallsBackForUnknownIds()
        {
            Assert.Equal("PostgreSQL", _graph.NameOf(PostgreSql));
            Assert.Equal("skill #999", _graph.NameOf(999));
        }

        [Fact]
        public void Constructor_RejectsDuplicateIds()
        {
            Assert.Throws<ArgumentException>(() =>
                new SkillGraph([new SkillNode(1, "a"), new SkillNode(1, "b")]));
        }

        [Fact]
        public void Constructor_RejectsLinksToUnknownSkills()
        {
            Assert.Throws<ArgumentException>(() =>
                new SkillGraph([new SkillNode(1, "a")], [new HierarchyLink(1, 2)]));
            Assert.Throws<ArgumentException>(() =>
                new SkillGraph([new SkillNode(1, "a")], relations: [new RelationLink(2, 1, true)]));
        }

        [Fact]
        public void Constructor_SurvivesACycleInTheHierarchy()
        {
            var graph = new SkillGraph(
                [new SkillNode(1, "a"), new SkillNode(2, "b"), new SkillNode(3, "c")],
                [new HierarchyLink(1, 2), new HierarchyLink(2, 3), new HierarchyLink(3, 1)]);

            Assert.Empty(graph.NearestGroupsOf(1));
            Assert.Equal([3], graph.ParentsOf(1));
        }
    }
}
