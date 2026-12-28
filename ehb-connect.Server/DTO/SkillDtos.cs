
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ehb_connect.Server.Models;

namespace ehb_connect.Server.DTO
{


    // DTO om het niveau van een aangeboden skill aan te passen
    public class UpdateUserSkillDto
    {
        [EnumDataType(typeof(SkillLevel))]
        [JsonConverter(typeof(JsonStringEnumConverter<SkillLevel>))]

        // De frontend communiceert met de naam van het niveau,
        // bijvoorbeeld "Expert", in plaats van de numerieke waarde.
        public SkillLevel Level { get; set; }
    }

    // DTO om een persoonlijke skill toe te voegen
    public class CreateUserSkillDto : UpdateUserSkillDto
    {
        [Range(1, int.MaxValue)]
        public int SkillId { get; set; }
    }

    // Persoonlijke skill van een gebruiker
    public class UserSkillResponseDto
    {
        public int SkillId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? NameNl { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter<SkillLevel>))]
        public SkillLevel? Level { get; set; }
    }
}
