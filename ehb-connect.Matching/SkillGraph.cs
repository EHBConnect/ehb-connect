namespace ehb_connect.Matching
{
    /// <summary>Whether a node is a pickable skill or an ESCO skill group.</summary>
    public enum SkillNodeKind
    {
        Skill = 1,
        Group = 2
    }

    /// <summary>A skill or skill group in the graph.</summary>
    public sealed record SkillNode(int Id, string Name, SkillNodeKind Kind = SkillNodeKind.Skill);

    /// <summary>
    /// A parent/child link. Whether it is a broader skill or a group membership follows
    /// from the parent's <see cref="SkillNodeKind"/>.
    /// </summary>
    public sealed record HierarchyLink(int ParentId, int ChildId);

    /// <summary>
    /// A skill-to-skill dependency: <see cref="FromId"/> is essential (or optional) for <see cref="ToId"/>.
    /// </summary>
    public sealed record RelationLink(int FromId, int ToId, bool IsEssential);

    /// <summary>
    /// The skill catalogue as an in-memory graph: skills, skill groups, the hierarchy
    /// and skill-to-skill relations. Built once from plain records (the caller loads them
    /// from wherever it likes) and read-only afterwards, so one instance can be cached and
    /// shared between requests.
    /// </summary>
    public sealed class SkillGraph
    {
        private static readonly IReadOnlySet<int> Empty = new HashSet<int>();

        private readonly Dictionary<int, SkillNode> _nodes;
        private readonly Dictionary<int, HashSet<int>> _skillParents = new();
        private readonly Dictionary<int, HashSet<int>> _skillChildren = new();
        private readonly Dictionary<int, HashSet<int>> _groupParents = new();
        private readonly Dictionary<int, IReadOnlySet<int>> _nearestGroups = new();
        private readonly HashSet<(int From, int To)> _essential = new();

        public SkillGraph(
            IEnumerable<SkillNode> nodes,
            IEnumerable<HierarchyLink>? hierarchy = null,
            IEnumerable<RelationLink>? relations = null)
        {
            ArgumentNullException.ThrowIfNull(nodes);

            _nodes = new Dictionary<int, SkillNode>();
            foreach (var node in nodes)
            {
                ArgumentNullException.ThrowIfNull(node, nameof(nodes));
                if (!_nodes.TryAdd(node.Id, node))
                {
                    throw new ArgumentException($"Duplicate skill id {node.Id}.", nameof(nodes));
                }
            }

            foreach (var link in hierarchy ?? [])
            {
                var parent = Require(link.ParentId, nameof(hierarchy));
                var child = Require(link.ChildId, nameof(hierarchy));
                if (parent.Id == child.Id)
                {
                    continue;
                }

                if (parent.Kind == SkillNodeKind.Group)
                {
                    Add(_groupParents, child.Id, parent.Id);
                }
                else if (child.Kind == SkillNodeKind.Skill)
                {
                    Add(_skillParents, child.Id, parent.Id);
                    Add(_skillChildren, parent.Id, child.Id);
                }
            }

            foreach (var relation in relations ?? [])
            {
                Require(relation.FromId, nameof(relations));
                Require(relation.ToId, nameof(relations));
                if (relation.IsEssential && relation.FromId != relation.ToId)
                {
                    _essential.Add((relation.FromId, relation.ToId));
                }
            }

            foreach (var node in _nodes.Values)
            {
                if (node.Kind == SkillNodeKind.Skill)
                {
                    _nearestGroups[node.Id] = FindNearestGroups(node.Id);
                }
            }
        }

        public int Count => _nodes.Count;

        public bool Contains(int skillId) => _nodes.ContainsKey(skillId);

        public SkillNode? Find(int skillId) => _nodes.GetValueOrDefault(skillId);

        /// <summary>The node's name, or a placeholder for an id that isn't in the graph.</summary>
        public string NameOf(int skillId) => Find(skillId)?.Name ?? $"skill #{skillId}";

        /// <summary>Direct broader skills (not groups).</summary>
        public IReadOnlySet<int> ParentsOf(int skillId) => _skillParents.GetValueOrDefault(skillId) ?? Empty;

        /// <summary>Direct narrower skills.</summary>
        public IReadOnlySet<int> ChildrenOf(int skillId) => _skillChildren.GetValueOrDefault(skillId) ?? Empty;

        /// <summary>
        /// The most specific skill groups of a skill: its own groups, or, if it has none,
        /// those of its closest broader skills that have one.
        /// </summary>
        public IReadOnlySet<int> NearestGroupsOf(int skillId) => _nearestGroups.GetValueOrDefault(skillId) ?? Empty;

        /// <summary>True when <paramref name="fromId"/> is essential for <paramref name="toId"/>.</summary>
        public bool IsEssentialFor(int fromId, int toId) => _essential.Contains((fromId, toId));

        private SkillNode Require(int id, string paramName) =>
            _nodes.TryGetValue(id, out var node)
                ? node
                : throw new ArgumentException($"Link refers to unknown skill id {id}.", paramName);

        private static void Add(Dictionary<int, HashSet<int>> map, int key, int value)
        {
            if (!map.TryGetValue(key, out var set))
            {
                map[key] = set = new HashSet<int>();
            }
            set.Add(value);
        }

        // Breadth-first up through broader skills, one level at a time; stops at the first
        // level that has groups. The visited set keeps a cycle in bad data from looping.
        private IReadOnlySet<int> FindNearestGroups(int skillId)
        {
            var visited = new HashSet<int> { skillId };
            var level = new List<int> { skillId };

            while (level.Count > 0)
            {
                var groups = new HashSet<int>();
                foreach (var id in level)
                {
                    if (_groupParents.TryGetValue(id, out var direct))
                    {
                        groups.UnionWith(direct);
                    }
                }

                if (groups.Count > 0)
                {
                    return groups;
                }

                var next = new List<int>();
                foreach (var id in level)
                {
                    foreach (var parent in ParentsOf(id))
                    {
                        if (visited.Add(parent))
                        {
                            next.Add(parent);
                        }
                    }
                }
                level = next;
            }

            return Empty;
        }
    }
}
