using ehb_connect.Matching;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Skills;

namespace ehb_connect.Server.Tests
{
    public class CandidateRankingTests
    {
        private static ScoredCandidate Candidate(string id, double score, int missing = 0) =>
            new(new PublicProfileDto(id, id, "Test", "Kaai", "TI", null, DateTime.UnixEpoch), new MatchResult(score, [], missing));

        [Fact]
        public void Highest_score_first_and_students_who_match_nothing_are_left_out()
        {
            var ranked = CandidateRanking.Rank([Candidate("a", 0.4), Candidate("b", 0), Candidate("c", 0.9)], take: 10);

            Assert.Equal(["c", "a"], ranked.Select(c => c.Student.Id));
        }

        [Fact]
        public void On_equal_scores_fewer_missing_required_skills_wins_then_the_user_id()
        {
            var ranked = CandidateRanking.Rank(
                [Candidate("b", 0.5, missing: 0), Candidate("x", 0.5, missing: 1), Candidate("a", 0.5, missing: 0)],
                take: 10);

            Assert.Equal(["a", "b", "x"], ranked.Select(c => c.Student.Id));
        }

        [Fact]
        public void Take_limits_the_number_of_students()
        {
            var ranked = CandidateRanking.Rank(
                Enumerable.Range(1, 10).Select(i => Candidate($"s{i:00}", i / 10.0)), take: 3);

            Assert.Equal(["s10", "s09", "s08"], ranked.Select(c => c.Student.Id));
        }

        public static TheoryData<bool, DateTimeOffset?, bool> LockoutCases()
        {
            var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);
            return new TheoryData<bool, DateTimeOffset?, bool>
            {
                { true, null, false },
                { true, now.AddMinutes(-1), false },
                { true, now, true },
                { true, now.AddMinutes(15), true },
                { true, DateTimeOffset.MaxValue, true }, // UserController.DeactivateUser
                { false, DateTimeOffset.MaxValue, false }, // lockout switched off: Identity ignores the end date too
            };
        }

        [Theory]
        [MemberData(nameof(LockoutCases))]
        public void Lockout_follows_the_Identity_rule(bool lockoutEnabled, DateTimeOffset? lockoutEnd, bool expected)
        {
            var now = new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

            Assert.Equal(expected, CandidateRanking.IsLockedOut(lockoutEnabled, lockoutEnd, now));
        }
    }

    public class MatchDtoMapperTests
    {
        // database management systems (1) ─┬─ PostgreSQL (2)
        //                                   └─ MySQL (3)
        // C# (4) on its own
        private static readonly SkillGraph Graph = new(
            [new(1, "database management systems"), new(2, "PostgreSQL"), new(3, "MySQL"), new(4, "C#")],
            [new(1, 2), new(1, 3)]);

        private static readonly ProjectSkillRequirement[] Requirements =
        [
            new(2, IsRequired: true, MinLevel: 3),
            new(4, IsRequired: false),
        ];

        private static readonly PublicProfileDto Student =
            new("student-1", "Alice", "Test", "Kaai", "TI", null, DateTime.UnixEpoch);

        private static MatchDto Map(params StudentSkill[] skills)
        {
            var result = new HierarchyMatchingService().Match(Graph, skills, Requirements);
            return MatchDtoMapper.ToDto(7, Student, result, Graph, Requirements);
        }

        [Fact]
        public void Each_project_skill_gets_names_kind_and_the_matcher_explanation()
        {
            var dto = Map(new StudentSkill(3, Level: 3));

            var postgres = dto.Skills[0];
            Assert.Equal(new SkillRefDto(2, "PostgreSQL"), postgres.ProjectSkill);
            Assert.True(postgres.IsRequired);
            Assert.Equal(3, postgres.MinLevel);
            Assert.Equal("Sibling", postgres.Kind);
            Assert.Equal(new SkillRefDto(3, "MySQL"), postgres.MatchedBy);
            Assert.Equal(new SkillRefDto(1, "database management systems"), postgres.Via);
            Assert.Equal(0.5, postgres.Score);
            Assert.Contains("MySQL → database management systems ← PostgreSQL", postgres.Explanation);
        }

        [Fact]
        public void A_project_skill_without_a_match_has_kind_None_and_no_matched_skill()
        {
            var dto = Map(new StudentSkill(3, Level: 3));

            var csharp = dto.Skills[1];
            Assert.Equal("None", csharp.Kind);
            Assert.Null(csharp.MatchedBy);
            Assert.Null(csharp.Via);
            Assert.Null(csharp.MinLevel);
            Assert.Equal(0, csharp.Score);
            Assert.Equal("No matching skill for C#.", csharp.Explanation);
        }

        [Fact]
        public void Scores_are_rounded_to_three_decimals_and_the_student_is_passed_through()
        {
            // Required PostgreSQL via sibling (0.5, weight 2), optional C# missing (0, weight 1): 1/3.
            var dto = Map(new StudentSkill(3, Level: 3));

            Assert.Equal(0.333, dto.Score);
            Assert.Equal(0, dto.MissingRequiredCount);
            Assert.Equal(7, dto.ProjectId);
            Assert.Same(Student, dto.Student);
        }

        [Fact]
        public void A_level_shortfall_shows_in_the_factor_and_the_explanation()
        {
            var dto = Map(new StudentSkill(2, Level: 1));

            var postgres = dto.Skills[0];
            Assert.Equal("Exact", postgres.Kind);
            Assert.Equal(1.0, postgres.RelationScore);
            Assert.Equal(0.5, postgres.LevelFactor);
            Assert.EndsWith("Level 1 of 3 required.", postgres.Explanation);
        }
    }

    public class LikePatternTests
    {
        [Theory]
        [InlineData("sql", "sql")]
        [InlineData("100%", @"100\%")]
        [InlineData("c_", @"c\_")]
        [InlineData("[a-z]", @"\[a-z]")]
        [InlineData(@"a\b", @"a\\b")]
        [InlineData("' OR 1=1 --", "' OR 1=1 --")] // not special in LIKE; it's a parameter anyway
        public void Wildcards_and_the_escape_character_are_escaped(string input, string expected)
        {
            Assert.Equal(expected, LikePattern.Escape(input));
        }
    }
}
