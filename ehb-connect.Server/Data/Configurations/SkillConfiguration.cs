using ehb_connect.Server.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ehb_connect.Server.Data.Configurations
{
    public class SkillConfiguration : IEntityTypeConfiguration<Skill>
    {
        public void Configure(EntityTypeBuilder<Skill> builder)
        {
            builder.ToTable("Skills", t =>
            {
                // An ESCO skill must carry its ESCO identity; EhB skills may not have one.
                t.HasCheckConstraint("CK_Skills_EscoUri_RequiredForEsco",
                    $"[Source] <> {(int)SkillSource.Esco} OR [EscoUri] IS NOT NULL");
            });

            // EscoUri is the identity; unique only where set, so EhB skills (null) fit in.
            builder.HasIndex(s => s.EscoUri)
                .IsUnique()
                .HasFilter("[EscoUri] IS NOT NULL");

            // Not unique: ESCO doesn't guarantee unique labels.
            builder.HasIndex(s => s.Name);

            // Autocomplete reads enabled skills only.
            builder.HasIndex(s => new { s.IsEnabled, s.Kind });
        }
    }

    public class SkillLabelConfiguration : IEntityTypeConfiguration<SkillLabel>
    {
        public void Configure(EntityTypeBuilder<SkillLabel> builder)
        {
            builder.ToTable("SkillLabels");

            builder.HasOne(l => l.Skill)
                .WithMany(s => s.Labels)
                .HasForeignKey(l => l.SkillId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(l => new { l.SkillId, l.Language, l.Label }).IsUnique();
            builder.HasIndex(l => l.Label);
        }
    }

    public class SkillHierarchyConfiguration : IEntityTypeConfiguration<SkillHierarchy>
    {
        public void Configure(EntityTypeBuilder<SkillHierarchy> builder)
        {
            builder.ToTable("SkillHierarchy", t =>
            {
                t.HasCheckConstraint("CK_SkillHierarchy_NotSelf", "[ParentSkillId] <> [ChildSkillId]");
            });

            builder.HasKey(h => new { h.ParentSkillId, h.ChildSkillId });

            // Two foreign keys to Skills: cascading both would give SQL Server multiple
            // cascade paths. Skills are deactivated, never deleted.
            builder.HasOne(h => h.ParentSkill)
                .WithMany(s => s.Children)
                .HasForeignKey(h => h.ParentSkillId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(h => h.ChildSkill)
                .WithMany(s => s.Parents)
                .HasForeignKey(h => h.ChildSkillId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(h => h.ChildSkillId);
        }
    }

    public class SkillRelationConfiguration : IEntityTypeConfiguration<SkillRelation>
    {
        public void Configure(EntityTypeBuilder<SkillRelation> builder)
        {
            builder.ToTable("SkillRelations", t =>
            {
                t.HasCheckConstraint("CK_SkillRelations_NotSelf", "[FromSkillId] <> [ToSkillId]");
            });

            builder.HasKey(r => new { r.FromSkillId, r.ToSkillId });

            // Restricted for the same reason as SkillHierarchy.
            builder.HasOne(r => r.FromSkill)
                .WithMany(s => s.RelationsFrom)
                .HasForeignKey(r => r.FromSkillId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(r => r.ToSkill)
                .WithMany(s => s.RelationsTo)
                .HasForeignKey(r => r.ToSkillId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(r => r.ToSkillId);
        }
    }

    public class SkillCollectionConfiguration : IEntityTypeConfiguration<SkillCollection>
    {
        public void Configure(EntityTypeBuilder<SkillCollection> builder)
        {
            builder.ToTable("SkillCollections");

            builder.HasKey(c => new { c.SkillId, c.Collection });

            builder.HasOne(c => c.Skill)
                .WithMany(s => s.Collections)
                .HasForeignKey(c => c.SkillId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(c => c.Collection);
        }
    }

    public class OccupationConfiguration : IEntityTypeConfiguration<Occupation>
    {
        public void Configure(EntityTypeBuilder<Occupation> builder)
        {
            builder.ToTable("Occupations");

            builder.HasIndex(o => o.EscoUri).IsUnique();
            builder.HasIndex(o => o.Name);
        }
    }

    public class OccupationSkillConfiguration : IEntityTypeConfiguration<OccupationSkill>
    {
        public void Configure(EntityTypeBuilder<OccupationSkill> builder)
        {
            builder.ToTable("OccupationSkills");

            builder.HasKey(os => new { os.OccupationId, os.SkillId });

            builder.HasOne(os => os.Occupation)
                .WithMany(o => o.OccupationSkills)
                .HasForeignKey(os => os.OccupationId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(os => os.Skill)
                .WithMany(s => s.OccupationSkills)
                .HasForeignKey(os => os.SkillId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasIndex(os => os.SkillId);
        }
    }
}
