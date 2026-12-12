namespace ehb_connect.Server.Models
{
    /// <summary>Why a skill is on a student's profile.</summary>
    public enum SkillIntent
    {
        /// <summary>The student can do this. A level is required.</summary>
        Offered = 1,

        /// <summary>The student wants to learn this. A level is optional.</summary>
        LookingFor = 2
    }
}
