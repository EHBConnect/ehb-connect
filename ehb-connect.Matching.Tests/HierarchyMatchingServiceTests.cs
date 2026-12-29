using static ehb_connect.Matching.Tests.TestGraph;

namespace ehb_connect.Matching.Tests
{
    public class HierarchyMatchingServiceTests
    {
        private const int Precision = 6;

        private readonly SkillGraph _graph = Build();
        private readonly HierarchyMatchingService _matcher = new();

        private SkillMatch MatchOne(int studentSkill, int projectSkill, int? level = 3, int? minLevel = null) =>
            _matcher.Match(_graph,
                [new StudentSkill(studentSkill, level)],
                [new ProjectSkillRequirement(projectSkill, MinLevel: minLevel)]).Skills.Single();

        // --- Relationship scores ---

        [Fact]
        public void SameSkill_ScoresExact()
        {
            var match = MatchOne(PostgreSql, PostgreSql);

            Assert.Equal(MatchKind.Exact, match.Kind);
            Assert.Equal(1.0, match.Score, Precision);
            Assert.Equal(PostgreSql, match.StudentSkillId);
        }

        [Theory]
        [InlineData(PostgreSql, Dbms)] // student has the narrower skill
        [InlineData(Dbms, PostgreSql)] // student has the broader skill
        public void DirectParentOrChild_ScoresParentChild(int student, int project)
        {
            var match = MatchOne(student, project);

            Assert.Equal(MatchKind.ParentChild, match.Kind);
            Assert.Equal(0.7, match.Score, Precision);
        }

        [Fact]
        public void SharedParent_ScoresSibling()
        {
            var match = MatchOne(MySql, PostgreSql);

            Assert.Equal(MatchKind.Sibling, match.Kind);
            Assert.Equal(0.5, match.Score, Precision);
            Assert.Equal(Dbms, match.ViaSkillId);
        }

        [Theory]
        [InlineData(SqlServer, Sql)]   // shares "query languages"
        [InlineData(SqlServer, MySql)] // shares "database management systems"
        public void SeveralParents_SharingAnyParentIsASibling(int student, int project)
        {
            Assert.Equal(MatchKind.Sibling, MatchOne(student, project).Kind);
        }

        [Theory]
        [InlineData(Sql, PostgreSql)] // student has the prerequisite
        [InlineData(PostgreSql, Sql)] // the other direction counts too
        public void EssentialRelation_BeatsSameGroup(int student, int project)
        {
            // SQL and PostgreSQL also share a group (0.3); the essential relation (0.4) wins.
            var match = MatchOne(student, project);

            Assert.Equal(MatchKind.EssentialRelation, match.Kind);
            Assert.Equal(0.4, match.Score, Precision);
        }

        [Fact]
        public void SameNearestGroup_ScoresSameGroup()
        {
            var match = MatchOne(Java, MySql); // Java in the group directly, MySQL via its parent

            Assert.Equal(MatchKind.SameGroup, match.Kind);
            Assert.Equal(0.3, match.Score, Precision);
            Assert.Equal(SoftwareGroup, match.ViaSkillId);
        }

        [Fact]
        public void SharingOnlyAGroupParent_IsSameGroupNotSibling()
        {
            Assert.Equal(MatchKind.SameGroup, MatchOne(Java, QueryLanguages).Kind);
        }

        [Theory]
        [InlineData(Teamwork, Java)]
        [InlineData(Isolated, Java)]
        public void UnrelatedSkills_ScoreZero(int student, int project)
        {
            var match = MatchOne(student, project);

            Assert.Equal(MatchKind.None, match.Kind);
            Assert.Equal(0, match.Score);
            Assert.Null(match.StudentSkillId);
        }

        [Fact]
        public void OptionalRelation_DoesNotCount()
        {
            // Teamwork is optional for public speaking; they only share a group.
            Assert.Equal(MatchKind.SameGroup, MatchOne(Teamwork, PublicSpeaking).Kind);
        }

        [Fact]
        public void SkillNotInGraph_StillMatchesExactly()
        {
            Assert.Equal(MatchKind.Exact, MatchOne(999, 999).Kind);
            Assert.Equal(MatchKind.None, MatchOne(999, PostgreSql).Kind);
        }

        // --- Choosing the best student skill ---

        [Fact]
        public void BestStudentSkill_Wins()
        {
            var result = _matcher.Match(_graph,
                [new StudentSkill(Java, 3), new StudentSkill(MySql, 3)],
                [new ProjectSkillRequirement(PostgreSql)]);

            var match = result.Skills.Single();
            Assert.Equal(MySql, match.StudentSkillId);
            Assert.Equal(MatchKind.Sibling, match.Kind);
        }

        [Fact]
        public void OnEqualScore_TheStrongerRelationshipWins()
        {
            // Exact at level 1 of 3 = 1.0 × 0.5; sibling at level 4 = 0.5 × 1. Both 0.5.
            var result = _matcher.Match(_graph,
                [new StudentSkill(MySql, 4), new StudentSkill(PostgreSql, 1)],
                [new ProjectSkillRequirement(PostgreSql, MinLevel: 3)]);

            var match = result.Skills.Single();
            Assert.Equal(0.5, match.Score, Precision);
            Assert.Equal(MatchKind.Exact, match.Kind);
        }

        [Fact]
        public void UnconfirmedSkills_AreIgnored()
        {
            var result = _matcher.Match(_graph,
                [new StudentSkill(PostgreSql, 3, IsConfirmed: false)],
                [new ProjectSkillRequirement(PostgreSql)]);

            Assert.Equal(MatchKind.None, result.Skills.Single().Kind);
            Assert.Equal(0, result.Score);
        }

        // --- Levels ---

        [Theory]
        [InlineData(3, null, 1.0)] // no minimum
        [InlineData(3, 3, 1.0)]    // meets it
        [InlineData(4, 2, 1.0)]    // exceeds it
        [InlineData(2, 3, 0.75)]   // one short
        [InlineData(1, 3, 0.5)]    // two short
        [InlineData(1, 4, 0.25)]   // three short
        [InlineData(null, 2, 0.5)] // unknown level
        public void LevelFactor_FollowsTheOptions(int? level, int? minLevel, double expectedFactor)
        {
            var match = MatchOne(PostgreSql, PostgreSql, level, minLevel);

            Assert.Equal(expectedFactor, match.LevelFactor, Precision);
            Assert.Equal(expectedFactor, match.Score, Precision);
        }

        [Fact]
        public void LevelFactor_AppliesToRelatedMatchesToo()
        {
            var match = MatchOne(MySql, PostgreSql, level: 2, minLevel: 3);

            Assert.Equal(0.5 * 0.75, match.Score, Precision);
        }

        [Fact]
        public void LevelFactor_NeverGoesBelowZero()
        {
            var matcher = new HierarchyMatchingService(new MatchingOptions { LevelShortfallPenalty = 0.5 });

            var result = matcher.Match(_graph,
                [new StudentSkill(PostgreSql, 1)],
                [new ProjectSkillRequirement(PostgreSql, MinLevel: 4)]);

            var match = result.Skills.Single();
            Assert.Equal(0, match.Score);
            Assert.Equal(MatchKind.Exact, match.Kind); // still explains what it found
            Assert.Equal(1, result.MissingRequiredCount);
        }

        // --- Project score ---

        [Fact]
        public void ProjectScore_IsAWeightedAverage_WithRequiredSkillsCountingDouble()
        {
            var result = _matcher.Match(_graph,
                [new StudentSkill(PostgreSql, 3)],
                [
                    new ProjectSkillRequirement(PostgreSql, IsRequired: true), // 1.0, weight 2
                    new ProjectSkillRequirement(Java, IsRequired: false),      // 0.3, weight 1
                ]);

            Assert.Equal((2 * 1.0 + 1 * 0.3) / 3, result.Score, Precision);
            Assert.Equal(0, result.MissingRequiredCount);
        }

        [Fact]
        public void ProjectScore_UsesTheProjectSkillWeight()
        {
            var result = _matcher.Match(_graph,
                [new StudentSkill(PostgreSql, 3)],
                [
                    new ProjectSkillRequirement(PostgreSql, IsRequired: false, Weight: 3), // 1.0, weight 3
                    new ProjectSkillRequirement(Teamwork, IsRequired: false),            // 0,   weight 1
                ]);

            Assert.Equal(0.75, result.Score, Precision);
        }

        [Fact]
        public void ProjectScore_UsesAWeightOfExactlyTheMaximum()
        {
            var result = _matcher.Match(_graph,
                [new StudentSkill(PostgreSql, 3)],
                [
                    new ProjectSkillRequirement(PostgreSql, IsRequired: false, Weight: MatchingOptions.MaxWeight), // 1.0, weight 10
                    new ProjectSkillRequirement(Teamwork, IsRequired: false),                                      // 0,   weight 1
                ]);

            Assert.Equal(10.0 / 11, result.Score, Precision);
        }

        /// <summary>Decision 16: an unusable weight must not break or skew the score.</summary>
        [Theory]
        [InlineData(null)]
        [InlineData(0.0)]
        [InlineData(-1.0)]
        [InlineData(10.001)]
        [InlineData(double.MaxValue)]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void ProjectScore_UsesTheDefaultWeight_WhenTheWeightIsUnusable(double? weight)
        {
            // Required, so the weight is doubled: double.MaxValue would overflow to infinity and give NaN.
            var result = _matcher.Match(_graph,
                [new StudentSkill(PostgreSql, 3)],
                [
                    new ProjectSkillRequirement(PostgreSql, IsRequired: true, Weight: weight), // 1.0, weight 2
                    new ProjectSkillRequirement(Java, IsRequired: false),                      // 0.3, weight 1
                ]);

            Assert.False(double.IsNaN(result.Score));
            Assert.Equal((2 * 1.0 + 1 * 0.3) / 3, result.Score, Precision);
        }

        [Fact]
        public void MissingRequiredSkill_IsPenalised()
        {
            var result = _matcher.Match(_graph,
                [new StudentSkill(PostgreSql, 3)],
                [new ProjectSkillRequirement(PostgreSql), new ProjectSkillRequirement(Teamwork)]);

            // Average (2×1 + 2×0) / 4 = 0.5, then × (1 − 0.25) for one missing required skill.
            Assert.Equal(0.375, result.Score, Precision);
            Assert.Equal(1, result.MissingRequiredCount);
        }

        [Fact]
        public void MissingOptionalSkill_IsNotPenalised()
        {
            var result = _matcher.Match(_graph,
                [new StudentSkill(PostgreSql, 3)],
                [new ProjectSkillRequirement(PostgreSql), new ProjectSkillRequirement(Teamwork, IsRequired: false)]);

            Assert.Equal(2.0 / 3, result.Score, Precision);
            Assert.Equal(0, result.MissingRequiredCount);
        }

        [Fact]
        public void EmptyProject_ScoresZero()
        {
            var result = _matcher.Match(_graph, [new StudentSkill(PostgreSql, 3)], []);

            Assert.Equal(0, result.Score);
            Assert.Empty(result.Skills);
        }

        [Fact]
        public void NoStudentSkills_ScoresZero()
        {
            var result = _matcher.Match(_graph, [], [new ProjectSkillRequirement(PostgreSql, IsRequired: false)]);

            Assert.Equal(0, result.Score);
        }

        [Fact]
        public void Results_KeepTheProjectSkillOrder()
        {
            var result = _matcher.Match(_graph,
                [new StudentSkill(PostgreSql, 3)],
                [new ProjectSkillRequirement(Java), new ProjectSkillRequirement(PostgreSql), new ProjectSkillRequirement(Sql)]);

            Assert.Equal([Java, PostgreSql, Sql], result.Skills.Select(s => s.ProjectSkillId));
        }

        // --- Options ---

        [Fact]
        public void CustomScores_BestScoreStillWins()
        {
            // Make "same group" worth more than "essential relation".
            var matcher = new HierarchyMatchingService(new MatchingOptions { SameGroupScore = 0.6 });

            var match = matcher.Match(_graph,
                [new StudentSkill(Sql, 3)],
                [new ProjectSkillRequirement(PostgreSql)]).Skills.Single();

            Assert.Equal(MatchKind.SameGroup, match.Kind);
            Assert.Equal(0.6, match.Score, Precision);
        }

        [Fact]
        public void ZeroScoredRelationship_CountsAsNoMatch()
        {
            var matcher = new HierarchyMatchingService(new MatchingOptions { SameGroupScore = 0 });

            Assert.Equal(MatchKind.None, matcher.Match(_graph,
                [new StudentSkill(Java, 3)],
                [new ProjectSkillRequirement(MySql)]).Skills.Single().Kind);
        }

        [Fact]
        public void MissingRequiredThreshold_CanCountWeakMatchesAsMissing()
        {
            var matcher = new HierarchyMatchingService(new MatchingOptions { MissingRequiredThreshold = 0.3 });

            var result = matcher.Match(_graph,
                [new StudentSkill(Java, 3)],
                [new ProjectSkillRequirement(MySql)]); // same group, 0.3

            Assert.Equal(1, result.MissingRequiredCount);
            Assert.Equal(0.3 * 0.75, result.Score, Precision);
        }

        [Fact]
        public void Options_AreCopied_SoLaterChangesHaveNoEffect()
        {
            var options = new MatchingOptions();
            var matcher = new HierarchyMatchingService(options);
            options.SiblingScore = 5; // invalid, but no longer read

            Assert.Equal(0.5, matcher.Match(_graph,
                [new StudentSkill(MySql, 3)],
                [new ProjectSkillRequirement(PostgreSql)]).Skills.Single().Score, Precision);
        }

        [Theory]
        [InlineData(nameof(MatchingOptions.ExactScore), 1.5)]
        [InlineData(nameof(MatchingOptions.SiblingScore), -0.1)]
        [InlineData(nameof(MatchingOptions.MissingRequiredPenalty), double.NaN)]
        [InlineData(nameof(MatchingOptions.DefaultWeight), 0)]
        [InlineData(nameof(MatchingOptions.RequiredWeightMultiplier), double.PositiveInfinity)]
        public void InvalidOptions_AreRejected(string property, double value)
        {
            var options = new MatchingOptions();
            typeof(MatchingOptions).GetProperty(property)!.SetValue(options, value);

            Assert.Throws<ArgumentOutOfRangeException>(() => new HierarchyMatchingService(options));
        }

        // --- Input validation ---

        [Fact]
        public void LevelOutOfRange_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _matcher.Match(_graph, [new StudentSkill(PostgreSql, 5)], [new ProjectSkillRequirement(PostgreSql)]));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _matcher.Match(_graph, [new StudentSkill(PostgreSql, 3)], [new ProjectSkillRequirement(PostgreSql, MinLevel: 0)]));
        }

        [Fact]
        public void DuplicateProjectSkill_IsRejected()
        {
            Assert.Throws<ArgumentException>(() =>
                _matcher.Match(_graph, [], [new ProjectSkillRequirement(PostgreSql), new ProjectSkillRequirement(PostgreSql)]));
        }

        // --- Explanations ---

        [Theory]
        [InlineData(PostgreSql, PostgreSql, "Exact match: PostgreSQL.")]
        [InlineData(PostgreSql, Dbms, "Matched via PostgreSQL → database management systems: PostgreSQL is a kind of database management systems.")]
        [InlineData(Dbms, PostgreSql, "Matched via database management systems → PostgreSQL: PostgreSQL is a kind of database management systems.")]
        [InlineData(MySql, PostgreSql, "Matched via MySQL → database management systems ← PostgreSQL: both are kinds of database management systems.")]
        [InlineData(Sql, PostgreSql, "Matched via SQL: SQL is essential for PostgreSQL.")]
        [InlineData(PostgreSql, Sql, "Matched via PostgreSQL: SQL is essential for PostgreSQL.")]
        [InlineData(Java, MySql, "Matched via Java: same skill group as MySQL (software development).")]
        [InlineData(Teamwork, Java, "No matching skill for Java.")]
        public void Explanation_SaysWhy(int student, int project, string expected)
        {
            Assert.Equal(expected, MatchOne(student, project).Explanation);
        }

        [Theory]
        [InlineData(1, 3, "Exact match: PostgreSQL. Has Beginner, Advanced required.")]
        [InlineData(2, 4, "Exact match: PostgreSQL. Has Intermediate, Expert required.")]
        [InlineData(null, 3, "Exact match: PostgreSQL. No level given, Advanced required.")]
        [InlineData(3, 3, "Exact match: PostgreSQL.")]    // level met: nothing to explain
        [InlineData(null, null, "Exact match: PostgreSQL.")] // no minimum
        public void Explanation_MentionsALevelShortfall_ByName(int? level, int? minLevel, string expected)
        {
            Assert.Equal(expected, MatchOne(PostgreSql, PostgreSql, level, minLevel).Explanation);
        }

        [Theory]
        [InlineData(SkillLevels.Min - 1)]
        [InlineData(SkillLevels.Max + 1)]
        public void LevelName_OutsideTheRange_IsRejected(int level)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SkillLevels.NameOf(level));
        }
    }
}
