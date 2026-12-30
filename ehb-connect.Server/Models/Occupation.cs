using System.ComponentModel.DataAnnotations;

namespace ehb_connect.Server.Models
{
    /// <summary>An ESCO occupation (role). Imported now; how matching uses it is decided later.</summary>
    public class Occupation
    {
        public int OccupationId { get; set; }

        [Required]
        [StringLength(512)]
        public string EscoUri { get; set; } = string.Empty;

        [Required]
        [StringLength(256)]
        public string Name { get; set; } = string.Empty;

        [StringLength(256)]
        public string? NameNl { get; set; }

        /// <summary>Sync state, set by the importer: the occupation still exists in ESCO. Never deleted.</summary>
        public bool IsActive { get; set; } = true;

        /// <summary>Last import run in which ESCO still had this occupation.</summary>
        public DateTime? LastSyncedAt { get; set; }

        public ICollection<OccupationSkill> OccupationSkills { get; set; } = new List<OccupationSkill>();
    }
}
