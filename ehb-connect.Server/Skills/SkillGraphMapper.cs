using ehb_connect.Matching;
using ehb_connect.Server.Models;

namespace ehb_connect.Server.Skills
{
    /// <summary>What went into a graph, for the log.</summary>
    public sealed record SkillGraphBuildReport(int Skills, int Groups, int HierarchyLinks, int Relations, int DroppedLinks);

    /// <summary>
    /// Turns database rows into the matcher's <see cref="SkillGraph"/>. Pure: no database, so it's unit tested.
    /// </summary>
    public static class SkillGraphMapper
    {
        public static (SkillGraph Graph, SkillGraphBuildReport Report) Map(SkillGraphData data)
        {
            ArgumentNullException.ThrowIfNull(data);

            var nodes = new List<SkillNode>(data.Skills.Count);
            var ids = new HashSet<int>();
            var groups = 0;
            foreach (var row in data.Skills)
            {
                var kind = ToNodeKind(row.Kind);
                nodes.Add(new SkillNode(row.SkillId, row.Name, kind));
                ids.Add(row.SkillId);
                if (kind == SkillNodeKind.Group)
                {
                    groups++;
                }
            }

            // The graph refuses links to unknown ids. The loader reads skills and links in separate
            // queries, so an import that commits in between can add a link to a skill we didn't read.
            // Such a link is dropped and counted; the stamp has changed too, so the next check reloads.
            var dropped = 0;

            var hierarchy = new List<HierarchyLink>(data.Hierarchy.Count);
            foreach (var row in data.Hierarchy)
            {
                if (ids.Contains(row.ParentSkillId) && ids.Contains(row.ChildSkillId))
                {
                    hierarchy.Add(new HierarchyLink(row.ParentSkillId, row.ChildSkillId));
                }
                else
                {
                    dropped++;
                }
            }

            var relations = new List<RelationLink>(data.Relations.Count);
            foreach (var row in data.Relations)
            {
                if (ids.Contains(row.FromSkillId) && ids.Contains(row.ToSkillId))
                {
                    relations.Add(new RelationLink(row.FromSkillId, row.ToSkillId, IsEssential(row.Type)));
                }
                else
                {
                    dropped++;
                }
            }

            var graph = new SkillGraph(nodes, hierarchy, relations);
            var report = new SkillGraphBuildReport(nodes.Count - groups, groups, hierarchy.Count, relations.Count, dropped);
            return (graph, report);
        }

        // Explicit switches, so a new enum value fails loudly instead of being matched as something else.
        private static SkillNodeKind ToNodeKind(SkillKind kind) => kind switch
        {
            SkillKind.Skill => SkillNodeKind.Skill,
            SkillKind.Group => SkillNodeKind.Group,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown skill kind.")
        };

        private static bool IsEssential(SkillRelationType type) => type switch
        {
            SkillRelationType.Essential => true,
            SkillRelationType.Optional => false,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown relation type.")
        };
    }
}
