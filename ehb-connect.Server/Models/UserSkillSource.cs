namespace ehb_connect.Server.Models
{
    /// <summary>How a skill ended up on a student's profile.</summary>
    public enum UserSkillSource
    {
        SelfDeclared = 1,

        /// <summary>Suggested from a passed course; unconfirmed until the student accepts it.</summary>
        Course = 2,

        Endorsed = 3
    }
}
