using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ehb_connect.Server.Models;

namespace ehb_connect.Server.DTO
{
    // skill van de catalogus 
    public class SkillResponseDto
    {
        public int SkillId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
    }

    // DTO om personal skill te updaten
    public class UpdateUserSkillDto
    {
        [EnumDataType(typeof(SkillLevel))]
        [JsonConverter(typeof(JsonStringEnumConverter<SkillLevel>))]
        // Dit is bewust gekozen om later gemakkelijker te kunnen overschakelen naar ESCO. In het huidige model heeft Expert de numerieke waarde 3. In het ESCO - model heeft Expert de waarde 4.
        // Door Angular te laten communiceren met "Expert" in plaats van 3, vermijden we dat de betekenis van het niveau verandert voor de frontend.

        //De database kan ondertussen gewoon met de bestaande numerieke waarden blijven werken.
        public SkillLevel Level { get; set; }
    }

    // DTO om personal skill toe te voegen
    public class CreateUserSkillDto : UpdateUserSkillDto
    {
        [Range(1, int.MaxValue)]
        public int SkillId { get; set; }
    }

    // skill van user
    public class UserSkillResponseDto
    {
        public int SkillId { get; set; }
        public string Name { get; set; } = string.Empty;

        [JsonConverter(typeof(JsonStringEnumConverter<SkillLevel>))]
        public SkillLevel Level { get; set; }
    }
}