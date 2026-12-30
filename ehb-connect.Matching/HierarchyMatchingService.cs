namespace ehb_connect.Matching
{
    /// <summary>
    /// Matcher v1: scores each project skill by its closest relationship in the skill graph
    /// (same skill, parent/child, sibling, essential relation, same group) to one of the
    /// student's confirmed skills, adjusted for level. See <see cref="MatchingOptions"/> for the formulas.
    /// </summary>
    public sealed class HierarchyMatchingService : IMatchingService
    {
        private readonly MatchingOptions _options;

        public HierarchyMatchingService() : this(new MatchingOptions())
        {
        }

        public HierarchyMatchingService(MatchingOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            options.Validate();
            // Own copy, so a later change to the caller's object can't bypass validation.
            _options = options.Copy();
        }

        public MatchResult Match(
            SkillGraph graph,
            IEnumerable<StudentSkill> studentSkills,
            IEnumerable<ProjectSkillRequirement> projectSkills)
        {
            ArgumentNullException.ThrowIfNull(graph);
            ArgumentNullException.ThrowIfNull(studentSkills);
            ArgumentNullException.ThrowIfNull(projectSkills);

            var student = studentSkills.ToList();
            foreach (var skill in student)
            {
                ArgumentNullException.ThrowIfNull(skill, nameof(studentSkills));
                SkillLevels.Validate(skill.Level, nameof(studentSkills));
            }
            var confirmed = student.Where(s => s.IsConfirmed).ToList();

            var project = projectSkills.ToList();
            var seen = new HashSet<int>();
            foreach (var requirement in project)
            {
                ArgumentNullException.ThrowIfNull(requirement, nameof(projectSkills));
                SkillLevels.Validate(requirement.MinLevel, nameof(projectSkills));
                if (!seen.Add(requirement.SkillId))
                {
                    throw new ArgumentException($"Project skill {requirement.SkillId} is listed twice.", nameof(projectSkills));
                }
            }

            if (project.Count == 0)
            {
                return new MatchResult(0, [], 0);
            }

            var matches = new List<SkillMatch>(project.Count);
            double weightedSum = 0, totalWeight = 0;
            var missingRequired = 0;

            foreach (var requirement in project)
            {
                var match = BestMatch(graph, confirmed, requirement);
                matches.Add(match);

                var weight = UsableWeight(requirement.Weight)
                    * (requirement.IsRequired ? _options.RequiredWeightMultiplier : 1);
                weightedSum += weight * match.Score;
                totalWeight += weight;

                if (requirement.IsRequired && match.Score <= _options.MissingRequiredThreshold)
                {
                    missingRequired++;
                }
            }

            var score = weightedSum / totalWeight * Math.Pow(1 - _options.MissingRequiredPenalty, missingRequired);
            return new MatchResult(Math.Clamp(score, 0, 1), matches, missingRequired);
        }

        /// <summary>
        /// The weight itself when it's above 0 and at most <see cref="MatchingOptions.MaxWeight"/>, else the default.
        /// NaN fails both comparisons. Without the maximum, a huge weight overflows and makes the score NaN.
        /// </summary>
        private double UsableWeight(double? weight) =>
            weight is > 0 and <= MatchingOptions.MaxWeight ? weight.Value : _options.DefaultWeight;

        private SkillMatch BestMatch(SkillGraph graph, List<StudentSkill> student, ProjectSkillRequirement requirement)
        {
            var bestRelation = Relation.None;
            StudentSkill? bestSkill = null;
            double bestFactor = 1, bestScore = 0;

            foreach (var skill in student)
            {
                var relation = Relate(graph, skill.SkillId, requirement.SkillId);
                if (relation.Kind == MatchKind.None)
                {
                    continue;
                }

                var factor = LevelFactor(skill.Level, requirement.MinLevel);
                var score = relation.Score * factor;

                // Best final score wins; on a tie, the stronger relationship; then the first one given.
                var better = score > bestScore
                    || (score == bestScore && relation.Score > bestRelation.Score)
                    || (score == bestScore && relation.Score == bestRelation.Score && relation.Kind < bestRelation.Kind);
                if (better)
                {
                    bestRelation = relation;
                    bestSkill = skill;
                    bestFactor = factor;
                    bestScore = score;
                }
            }

            if (bestSkill is null)
            {
                return new SkillMatch(requirement.SkillId, requirement.IsRequired, 0, MatchKind.None,
                    null, null, 0, 1, $"No matching skill for {graph.NameOf(requirement.SkillId)}.");
            }

            var explanation = Explain(graph, bestRelation, bestSkill.SkillId, requirement.SkillId)
                + ExplainLevel(bestSkill.Level, requirement.MinLevel, bestFactor);

            return new SkillMatch(requirement.SkillId, requirement.IsRequired, bestScore, bestRelation.Kind,
                bestSkill.SkillId, bestRelation.ViaSkillId, bestRelation.Score, bestFactor, explanation);
        }

        private Relation Relate(SkillGraph graph, int studentId, int projectId)
        {
            if (studentId == projectId)
            {
                return new Relation(MatchKind.Exact, _options.ExactScore, null);
            }

            var best = Relation.None;

            void Consider(MatchKind kind, double score, int? via)
            {
                if (score > best.Score || (score == best.Score && score > 0 && kind < best.Kind))
                {
                    best = new Relation(kind, score, via);
                }
            }

            if (graph.ParentsOf(studentId).Contains(projectId) || graph.ParentsOf(projectId).Contains(studentId))
            {
                Consider(MatchKind.ParentChild, _options.ParentChildScore, null);
            }

            // A skill with several parents is a sibling if it shares any of them.
            if (SharedLowest(graph.ParentsOf(studentId), graph.ParentsOf(projectId)) is { } parent)
            {
                Consider(MatchKind.Sibling, _options.SiblingScore, parent);
            }

            if (graph.IsEssentialFor(studentId, projectId) || graph.IsEssentialFor(projectId, studentId))
            {
                Consider(MatchKind.EssentialRelation, _options.EssentialRelationScore, null);
            }

            if (SharedLowest(graph.NearestGroupsOf(studentId), graph.NearestGroupsOf(projectId)) is { } group)
            {
                Consider(MatchKind.SameGroup, _options.SameGroupScore, group);
            }

            return best;
        }

        private double LevelFactor(int? studentLevel, int? minLevel)
        {
            if (minLevel is null)
            {
                return 1;
            }
            if (studentLevel is null)
            {
                return _options.UnknownLevelFactor;
            }
            if (studentLevel >= minLevel)
            {
                return 1;
            }
            return Math.Max(0, 1 - _options.LevelShortfallPenalty * (minLevel.Value - studentLevel.Value));
        }

        // The lowest id both sets share, so the explanation is the same on every run.
        private static int? SharedLowest(IReadOnlySet<int> a, IReadOnlySet<int> b)
        {
            var (small, large) = a.Count <= b.Count ? (a, b) : (b, a);
            int? lowest = null;
            foreach (var id in small)
            {
                if (large.Contains(id) && (lowest is null || id < lowest))
                {
                    lowest = id;
                }
            }
            return lowest;
        }

        private static string Explain(SkillGraph graph, Relation relation, int studentId, int projectId)
        {
            var s = graph.NameOf(studentId);
            var p = graph.NameOf(projectId);

            return relation.Kind switch
            {
                MatchKind.Exact => $"Exact match: {p}.",
                MatchKind.ParentChild when graph.ParentsOf(studentId).Contains(projectId)
                    => $"Matched via {s} → {p}: {s} is a kind of {p}.",
                MatchKind.ParentChild => $"Matched via {s} → {p}: {p} is a kind of {s}.",
                MatchKind.Sibling => $"Matched via {s} → {graph.NameOf(relation.ViaSkillId!.Value)} ← {p}: both are kinds of {graph.NameOf(relation.ViaSkillId.Value)}.",
                MatchKind.EssentialRelation when graph.IsEssentialFor(studentId, projectId)
                    => $"Matched via {s}: {s} is essential for {p}.",
                MatchKind.EssentialRelation => $"Matched via {s}: {p} is essential for {s}.",
                MatchKind.SameGroup => $"Matched via {s}: same skill group as {p} ({graph.NameOf(relation.ViaSkillId!.Value)}).",
                _ => $"No matching skill for {p}."
            };
        }

        private static string ExplainLevel(int? studentLevel, int? minLevel, double factor)
        {
            if (factor >= 1 || minLevel is not { } required)
            {
                return string.Empty;
            }
            var has = studentLevel is { } level ? $"Has {SkillLevels.NameOf(level)}" : "No level given";
            return $" {has}, {SkillLevels.NameOf(required)} required.";
        }

        private readonly record struct Relation(MatchKind Kind, double Score, int? ViaSkillId)
        {
            public static Relation None => new(MatchKind.None, 0, null);
        }
    }
}
