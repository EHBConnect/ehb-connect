
using ehb_connect.Server.Models;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace ehb_connect.Server.DTO
{
    // DTO om de vereisten van een projectskill aan te passen
    public class UpdateProjectSkillDto
    {
        //is skill optioneel of verplicht voor project? 
        public bool IsRequired { get; set; } = true;

        [EnumDataType(typeof(SkillLevel))]
        [JsonConverter(typeof(JsonStringEnumConverter<SkillLevel>))]

        //min.niveau dat kandidaat moet hebben, dat mag null zijn.
        public SkillLevel? MinLevel { get; set; }

        [Range(double.Epsilon, double.MaxValue)]
        
        // bepaalde skill kan zwaarder doorwegen dan andere. 
        public double? Weight { get; set; }
    }

    // DTO om een skill aan een project toe te voegen
    public class CreateProjectSkillDto : UpdateProjectSkillDto
    {
        [Range(1, int.MaxValue)]
        public int SkillId { get; set; }
    }

    // DTO om een gekoppelde projectskill terug te geven
    public class ProjectSkillResponseDto
    {
        public int ProjectId { get; set; }
        public int SkillId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? NameNl { get; set; }
        public bool IsRequired { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter<SkillLevel>))]
        public SkillLevel? MinLevel { get; set; }

        public double? Weight { get; set; }
    }
}
