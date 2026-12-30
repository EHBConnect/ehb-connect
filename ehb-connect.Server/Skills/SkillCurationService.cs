using ehb_connect.Server.Data;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace ehb_connect.Server.Skills
{
    /// <summary>
    /// Curation: which skills users can pick (Skill.IsEnabled). Search reads the flag straight from the
    /// database and the skill graph doesn't contain it, so a change applies to the next search, with no
    /// cache to refresh. Existing user and project skills keep matching (PR 3 decision 1).
    /// </summary>
    public sealed class SkillCurationService
    {
        private readonly ApplicationDbContext _db;

        public SkillCurationService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<CurationResultDto> SetEnabledAsync(
            IReadOnlyCollection<int> skillIds, bool isEnabled, CancellationToken cancellationToken)
        {
            var ids = skillIds.Distinct().ToList();
            var (found, groups, updated) = await ApplyAsync(
                _db.Skills.Where(s => ids.Contains(s.SkillId)), isEnabled, cancellationToken);

            return new CurationResultDto(ids.Count, updated, found - groups - updated, ids.Count - found, groups);
        }

        /// <summary>Null when no skill belongs to a collection with this name.</summary>
        public async Task<CurationResultDto?> SetCollectionEnabledAsync(
            string collection, bool isEnabled, CancellationToken cancellationToken)
        {
            var (found, groups, updated) = await ApplyAsync(
                _db.Skills.Where(s => s.Collections.Any(c => c.Collection == collection)), isEnabled, cancellationToken);

            return found == 0 ? null : new CurationResultDto(found, updated, found - groups - updated, 0, groups);
        }

        // One UPDATE statement for all rows (EF ExecuteUpdate, parameterized). Groups are skipped:
        // users can't pick them, and the matcher doesn't read IsEnabled.
        private async Task<(int Found, int Groups, int Updated)> ApplyAsync(
            IQueryable<Skill> targets, bool isEnabled, CancellationToken cancellationToken)
        {
            var found = await targets.CountAsync(cancellationToken);
            if (found == 0)
            {
                return (0, 0, 0);
            }

            var groups = await targets.CountAsync(s => s.Kind == SkillKind.Group, cancellationToken);
            var updated = await targets
                .Where(s => s.Kind == SkillKind.Skill && s.IsEnabled != isEnabled)
                .ExecuteUpdateAsync(set => set.SetProperty(s => s.IsEnabled, isEnabled), cancellationToken);

            return (found, groups, updated);
        }
    }
}
