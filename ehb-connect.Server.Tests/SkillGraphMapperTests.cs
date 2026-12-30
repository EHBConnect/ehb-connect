using ehb_connect.Matching;
using ehb_connect.Server.Models;
using ehb_connect.Server.Skills;

namespace ehb_connect.Server.Tests
{
    public class SkillGraphMapperTests
    {
        // 1 = group, 2 = parent skill, 3 and 4 = children of 2, 5 = a loose skill
        private static readonly SkillGraphRow[] Rows =
        [
            new(1, "ICT skills", SkillKind.Group),
            new(2, "database management systems", SkillKind.Skill),
            new(3, "PostgreSQL", SkillKind.Skill),
            new(4, "MySQL", SkillKind.Skill),
            new(5, "SQL", SkillKind.Skill),
        ];

        private static readonly SkillGraphHierarchyRow[] Hierarchy =
        [
            new(1, 2),
            new(2, 3),
            new(2, 4),
        ];

        private static SkillGraphData Data(
            IEnumerable<SkillGraphRow>? rows = null,
            IEnumerable<SkillGraphHierarchyRow>? hierarchy = null,
            IEnumerable<SkillGraphRelationRow>? relations = null) =>
            new((rows ?? Rows).ToList(), (hierarchy ?? Hierarchy).ToList(), (relations ?? []).ToList());

        [Fact]
        public void Maps_every_row_to_a_node_with_its_name_and_kind()
        {
            var (graph, _) = SkillGraphMapper.Map(Data());

            Assert.Equal(5, graph.Count);
            Assert.Equal(new SkillNode(1, "ICT skills", SkillNodeKind.Group), graph.Find(1));
            Assert.Equal(new SkillNode(3, "PostgreSQL", SkillNodeKind.Skill), graph.Find(3));
        }

        [Fact]
        public void A_link_from_a_skill_becomes_parent_and_child()
        {
            var (graph, _) = SkillGraphMapper.Map(Data());

            Assert.Equal([2], graph.ParentsOf(3));
            Assert.Equal([3, 4], graph.ChildrenOf(2).Order());
        }

        [Fact]
        public void A_link_from_a_group_becomes_group_membership_inherited_by_narrower_skills()
        {
            var (graph, _) = SkillGraphMapper.Map(Data());

            Assert.Empty(graph.ParentsOf(2));
            Assert.Equal([1], graph.NearestGroupsOf(2));
            Assert.Equal([1], graph.NearestGroupsOf(3));
        }

        [Fact]
        public void Only_essential_relations_are_essential()
        {
            var (graph, report) = SkillGraphMapper.Map(Data(relations:
            [
                new(5, 3, SkillRelationType.Essential),
                new(5, 4, SkillRelationType.Optional),
            ]));

            Assert.True(graph.IsEssentialFor(5, 3));
            Assert.False(graph.IsEssentialFor(5, 4));
            Assert.Equal(2, report.Relations);
        }

        [Fact]
        public void Links_to_unknown_skills_are_dropped_and_counted_instead_of_failing()
        {
            var (graph, report) = SkillGraphMapper.Map(Data(
                hierarchy: [.. Hierarchy, new(2, 99), new(98, 3)],
                relations: [new(5, 3, SkillRelationType.Essential), new(5, 97, SkillRelationType.Essential)]));

            Assert.Equal(3, report.DroppedLinks);
            Assert.Equal(3, report.HierarchyLinks);
            Assert.Equal(1, report.Relations);
            Assert.Equal([2], graph.ParentsOf(3));
        }

        [Fact]
        public void Report_counts_skills_and_groups_separately()
        {
            var (_, report) = SkillGraphMapper.Map(Data());

            Assert.Equal(new SkillGraphBuildReport(Skills: 4, Groups: 1, HierarchyLinks: 3, Relations: 0, DroppedLinks: 0), report);
        }

        [Fact]
        public void An_empty_catalogue_gives_an_empty_graph()
        {
            var (graph, report) = SkillGraphMapper.Map(Data(rows: [], hierarchy: []));

            Assert.Equal(0, graph.Count);
            Assert.Equal(0, report.DroppedLinks);
        }

        [Fact]
        public void An_unknown_skill_kind_fails_loudly()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                SkillGraphMapper.Map(Data(rows: [new(1, "odd", (SkillKind)99)], hierarchy: [])));
        }

        [Fact]
        public void An_unknown_relation_type_fails_loudly()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                SkillGraphMapper.Map(Data(relations: [new(5, 3, (SkillRelationType)9)])));
        }
    }
}
