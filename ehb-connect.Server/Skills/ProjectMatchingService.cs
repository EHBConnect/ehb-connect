using ehb_connect.Matching;
using ehb_connect.Server.Authorization;
using ehb_connect.Server.Data;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace ehb_connect.Server.Skills
{
    /// <summary>A project, and whether the caller owns it (Project.OwnerId, or a member with MemberRole.Owner).</summary>
    public sealed record ProjectAccessInfo(int ProjectId, string OwnerId, bool CallerIsOwner);

    /// <summary>
    /// Loads what the matcher needs (project skills, student skills, the cached graph), runs it and
    /// maps the result. Access decisions stay in the controller; this class applies the privacy rules
    /// on who can be matched at all.
    /// </summary>
    public sealed class ProjectMatchingService
    {
        private readonly ApplicationDbContext _db;
        private readonly ISkillGraphProvider _graphs;
        private readonly IMatchingService _matcher;
        private readonly TimeProvider _time;

        public ProjectMatchingService(
            ApplicationDbContext db,
            ISkillGraphProvider graphs,
            IMatchingService matcher,
            TimeProvider time)
        {
            _db = db;
            _graphs = graphs;
            _matcher = matcher;
            _time = time;
        }

        /// <summary>Null when the project doesn't exist.</summary>
        public Task<ProjectAccessInfo?> GetProjectAsync(int projectId, string userId, CancellationToken cancellationToken) =>
            _db.Projects.AsNoTracking()
                .Where(p => p.ProjectId == projectId)
                .Select(p => new ProjectAccessInfo(
                    p.ProjectId,
                    p.OwnerId,
                    p.OwnerId == userId
                        || p.ProjectMembers.Any(m => m.UserId == userId && m.MemberRole == MemberRole.Owner)))
                .FirstOrDefaultAsync(cancellationToken);

        /// <summary>The caller's own score. Their own profile, so its visibility doesn't matter.</summary>
        public async Task<MatchDto?> MatchSelfAsync(int projectId, string userId, CancellationToken cancellationToken)
        {
            var profile = await _db.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new PublicProfileDto(
                    u.Id, u.FirstName, u.LastName, u.Campus, u.Programme, u.Availability, u.ProfileUpdatedAt))
                .FirstOrDefaultAsync(cancellationToken);

            return profile is null ? null : await MatchOneAsync(projectId, profile, cancellationToken);
        }

        /// <summary>
        /// One student, for the project owner. Null when the student doesn't exist OR may not be matched
        /// (hidden, deactivated, not a student): the caller can't tell those apart (SAT 3).
        /// </summary>
        public async Task<MatchDto?> MatchCandidateAsync(int projectId, string studentId, CancellationToken cancellationToken)
        {
            var row = await VisibleStudents()
                .Where(u => u.Id == studentId)
                .Select(u => new
                {
                    Profile = new PublicProfileDto(
                        u.Id, u.FirstName, u.LastName, u.Campus, u.Programme, u.Availability, u.ProfileUpdatedAt),
                    u.LockoutEnabled,
                    u.LockoutEnd
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (row is null || CandidateRanking.IsLockedOut(row.LockoutEnabled, row.LockoutEnd, _time.GetUtcNow()))
            {
                return null;
            }
            return await MatchOneAsync(projectId, row.Profile, cancellationToken);
        }

        /// <summary>
        /// Every eligible student is scored in memory: a few thousand students with a handful of skills
        /// each is cheap next to the queries. Revisit (pre-filter in SQL) if the student count grows a lot.
        /// </summary>
        public async Task<CandidateRankingDto> RankCandidatesAsync(ProjectAccessInfo project, int take, CancellationToken cancellationToken)
        {
            var requirements = await LoadRequirementsAsync(project.ProjectId, cancellationToken);
            if (requirements.Count == 0)
            {
                return new CandidateRankingDto(project.ProjectId, []);
            }

            var pool = CandidatePool(project);

            var students = await pool
                .Select(u => new
                {
                    Profile = new PublicProfileDto(
                        u.Id, u.FirstName, u.LastName, u.Campus, u.Programme, u.Availability, u.ProfileUpdatedAt),
                    u.LockoutEnabled,
                    u.LockoutEnd
                })
                .ToListAsync(cancellationToken);

            var skillRows = await _db.UserSkills.AsNoTracking()
                .Where(us => us.Intent == SkillIntent.Offered && us.IsConfirmed && pool.Any(u => u.Id == us.UserId))
                .Select(us => new { us.UserId, us.SkillId, us.Level })
                .ToListAsync(cancellationToken);
            var skillsByStudent = skillRows
                .GroupBy(s => s.UserId)
                .ToDictionary(g => g.Key, g => g.Select(s => ToStudentSkill(s.SkillId, s.Level)).ToList());

            var graph = await _graphs.GetGraphAsync(cancellationToken);
            var now = _time.GetUtcNow();

            // Lockout is checked here, not in SQL: same rule as Identity, in one place (CandidateRanking.IsLockedOut).
            var scored = students
                .Where(s => !CandidateRanking.IsLockedOut(s.LockoutEnabled, s.LockoutEnd, now))
                .Select(s => new ScoredCandidate(
                    s.Profile,
                    _matcher.Match(graph, skillsByStudent.GetValueOrDefault(s.Profile.Id) ?? [], requirements)));

            var ranked = CandidateRanking.Rank(scored, take);
            return new CandidateRankingDto(
                project.ProjectId,
                ranked.Select(c => MatchDtoMapper.ToDto(project.ProjectId, c.Student, c.Result, graph, requirements)).ToList());
        }

        private async Task<MatchDto> MatchOneAsync(int projectId, PublicProfileDto student, CancellationToken cancellationToken)
        {
            var requirements = await LoadRequirementsAsync(projectId, cancellationToken);

            var skills = await _db.UserSkills.AsNoTracking()
                .Where(us => us.UserId == student.Id && us.Intent == SkillIntent.Offered && us.IsConfirmed)
                .Select(us => new { us.SkillId, us.Level })
                .ToListAsync(cancellationToken);

            var graph = await _graphs.GetGraphAsync(cancellationToken);
            var result = _matcher.Match(graph, skills.Select(s => ToStudentSkill(s.SkillId, s.Level)), requirements);
            return MatchDtoMapper.ToDto(projectId, student, result, graph, requirements);
        }

        // Only students with a visible profile can be matched (SAT 3, R10). Lockout is checked afterwards.
        private IQueryable<User> VisibleStudents() =>
            _db.Users.Where(u => u.IsVisible && u.Role == Roles.Student);

        // Who can appear in a ranking: visible students with at least one confirmed offered skill,
        // except the project's owner and members (they're already on the team).
        private IQueryable<User> CandidatePool(ProjectAccessInfo project)
        {
            var projectId = project.ProjectId;
            var ownerId = project.OwnerId;
            return VisibleStudents()
                .Where(u => u.Id != ownerId && !u.ProjectMembers.Any(m => m.ProjectId == projectId))
                .Where(u => u.UserSkills.Any(us => us.Intent == SkillIntent.Offered && us.IsConfirmed));
        }

        // Required skills first, then by name: the order of the per-skill explanations in the response.
        // Disabled or inactive project skills still count (design doc, PR 3 decision 1).
        private async Task<List<ProjectSkillRequirement>> LoadRequirementsAsync(int projectId, CancellationToken cancellationToken)
        {
            var rows = await _db.ProjectSkills.AsNoTracking()
                .Where(ps => ps.ProjectId == projectId)
                .OrderByDescending(ps => ps.IsRequired).ThenBy(ps => ps.Skill.Name).ThenBy(ps => ps.SkillId)
                .Select(ps => new { ps.SkillId, ps.IsRequired, ps.MinLevel, ps.Weight })
                .ToListAsync(cancellationToken);

            return rows
                .Select(r => new ProjectSkillRequirement(r.SkillId, r.IsRequired, r.MinLevel is { } min ? (int)min : null, r.Weight))
                .ToList();
        }

        private static StudentSkill ToStudentSkill(int skillId, SkillLevel? level) =>
            new(skillId, level is { } l ? (int)l : null);
    }
}
