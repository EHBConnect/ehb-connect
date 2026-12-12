namespace ehb_connect.Server.Models
{
    /// <summary>
    /// Where a catalogue skill comes from. Users can't create skills (design decision 1):
    /// a skill comes from ESCO, or from an EhB course when ESCO has no fit.
    /// </summary>
    public enum SkillSource
    {
        Esco = 1,
        EhB = 2
    }
}
