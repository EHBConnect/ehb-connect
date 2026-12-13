using System.Text;
using ehb_connect.Server.Data;
using ehb_connect.Server.DTO;
using ehb_connect.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace ehb_connect.Server.Skills
{
    /// <summary>
    /// Escapes user input for a LIKE pattern, so it's matched literally. The value still goes to the
    /// database as a parameter (EF Core); escaping only stops %, _ and [ from acting as wildcards.
    /// </summary>
    public static class LikePattern
    {
        public const string EscapeCharacter = "\\";

        public static string Escape(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            var result = new StringBuilder(text.Length + 4);
            foreach (var c in text)
            {
                // [ is a character class in SQL Server's LIKE; \ is our escape character itself.
                if (c is '\\' or '%' or '_' or '[')
                {
                    result.Append('\\');
                }
                result.Append(c);
            }
            return result.ToString();
        }
    }

    /// <summary>Skill autocomplete.</summary>
    public sealed class SkillSearchService
    {
        public const int MinTermLength = 2;

        private readonly ApplicationDbContext _db;

        public SkillSearchService(ApplicationDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Searches the English and Dutch name and all English and Dutch labels. Returns only skills users
        /// may pick: enabled (curation) AND active (still in ESCO), and never groups.
        /// Order: exact name, name starts with the term, a label starts with it, then contains;
        /// within each, shorter names first.
        /// </summary>
        public async Task<IReadOnlyList<SkillSearchResultDto>> SearchAsync(string term, int take, CancellationToken cancellationToken)
        {
            var escaped = LikePattern.Escape(term);
            var contains = "%" + escaped + "%";
            var startsWith = escaped + "%";
            const string esc = LikePattern.EscapeCharacter;

            var rows = await _db.Skills.AsNoTracking()
                .Where(s => s.IsEnabled && s.IsActive && s.Kind == SkillKind.Skill)
                .Where(s => EF.Functions.Like(s.Name, contains, esc)
                    || (s.NameNl != null && EF.Functions.Like(s.NameNl, contains, esc))
                    || s.Labels.Any(l => (l.Language == "en" || l.Language == "nl")
                        && EF.Functions.Like(l.Label, contains, esc)))
                .Select(s => new
                {
                    s.SkillId,
                    s.Name,
                    s.NameNl,
                    Rank = EF.Functions.Like(s.Name, escaped, esc)
                            || (s.NameNl != null && EF.Functions.Like(s.NameNl, escaped, esc)) ? 0
                        : EF.Functions.Like(s.Name, startsWith, esc)
                            || (s.NameNl != null && EF.Functions.Like(s.NameNl, startsWith, esc)) ? 1
                        : s.Labels.Any(l => (l.Language == "en" || l.Language == "nl")
                            && EF.Functions.Like(l.Label, startsWith, esc)) ? 2
                        : 3,
                    NameMatches = EF.Functions.Like(s.Name, contains, esc)
                        || (s.NameNl != null && EF.Functions.Like(s.NameNl, contains, esc)),
                    Label = s.Labels
                        .Where(l => (l.Language == "en" || l.Language == "nl") && EF.Functions.Like(l.Label, contains, esc))
                        .OrderBy(l => l.Label.Length).ThenBy(l => l.Label)
                        .Select(l => l.Label)
                        .FirstOrDefault()
                })
                .OrderBy(r => r.Rank).ThenBy(r => r.Name.Length).ThenBy(r => r.Name).ThenBy(r => r.SkillId)
                .Take(take)
                .ToListAsync(cancellationToken);

            return rows
                .Select(r => new SkillSearchResultDto(r.SkillId, r.Name, r.NameNl, r.NameMatches ? null : r.Label))
                .ToList();
        }
    }
}
