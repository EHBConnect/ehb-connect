using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.Models
{
    /// <summary>A preferred or alternative label, used for search ("MSSQL" finds "SQL Server").</summary>
    public class SkillLabel
    {
        public int SkillLabelId { get; set; }

        public int SkillId { get; set; }
        public Skill Skill { get; set; } = null!;

        [Required]
        [StringLength(256)]
        public string Label { get; set; } = string.Empty;

        /// <summary>Language code, e.g. "en" or "nl".</summary>
        [Required]
        [StringLength(10)]
        public string Language { get; set; } = string.Empty;

        public bool IsPreferred { get; set; }
    }
}
