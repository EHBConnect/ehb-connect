using ehb_connect.Server.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ehb_connect.Server.Data.Configurations
{
    public class UserSkillConfiguration : IEntityTypeConfiguration<UserSkill>
    {
        public void Configure(EntityTypeBuilder<UserSkill> builder)
        {
            builder.ToTable("UserSkills", t =>
            {
                // An offered skill needs a level; a LookingFor skill may leave it empty.
                t.HasCheckConstraint("CK_UserSkills_Level_RequiredForOffered",
                    $"[Intent] <> {(int)SkillIntent.Offered} OR [Level] IS NOT NULL");
                t.HasCheckConstraint("CK_UserSkills_Level_Range",
                    $"[Level] IS NULL OR [Level] BETWEEN {(byte)SkillLevel.Beginner} AND {(byte)SkillLevel.Expert}");
            });

            builder.HasKey(us => new { us.UserId, us.SkillId });

            builder.HasOne(us => us.User)
                .WithMany(u => u.UserSkills)
                .HasForeignKey(us => us.UserId);

            builder.HasOne(us => us.Skill)
                .WithMany(s => s.UserSkills)
                .HasForeignKey(us => us.SkillId);

            builder.HasIndex(us => us.SkillId);
        }
    }

    public class ProjectSkillConfiguration : IEntityTypeConfiguration<ProjectSkill>
    {
        public void Configure(EntityTypeBuilder<ProjectSkill> builder)
        {
            builder.ToTable("ProjectSkills", t =>
            {
                t.HasCheckConstraint("CK_ProjectSkills_MinLevel_Range",
                    $"[MinLevel] IS NULL OR [MinLevel] BETWEEN {(byte)SkillLevel.Beginner} AND {(byte)SkillLevel.Expert}");
                t.HasCheckConstraint("CK_ProjectSkills_Weight_Positive",
                    "[Weight] IS NULL OR [Weight] > 0");
            });

            builder.HasKey(ps => new { ps.ProjectId, ps.SkillId });

            builder.HasOne(ps => ps.Project)
                .WithMany(p => p.ProjectSkills)
                .HasForeignKey(ps => ps.ProjectId);

            builder.HasOne(ps => ps.Skill)
                .WithMany(s => s.ProjectSkills)
                .HasForeignKey(ps => ps.SkillId);

            builder.HasIndex(ps => ps.SkillId);
        }
    }
}
