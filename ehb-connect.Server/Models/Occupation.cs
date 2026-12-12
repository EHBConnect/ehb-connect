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

        public ICollection<OccupationSkill> OccupationSkills { get; set; } = new List<OccupationSkill>();
    }
}
