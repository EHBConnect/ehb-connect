using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.Models
{
    /// <summary>
    /// Membership of an ESCO collection (Digital, Transversal, ...). A curation helper.
    /// Stored as text so new ESCO collections need no code change.
    /// </summary>
    public class SkillCollection
    {
        public int SkillId { get; set; }
        public Skill Skill { get; set; } = null!;

        [Required]
        [StringLength(100)]
        public string Collection { get; set; } = string.Empty;
    }
}
