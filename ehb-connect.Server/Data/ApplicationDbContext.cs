using ehb_connect.Server.Data.Configurations;
using ehb_connect.Server.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ehb_connect.Server.Data
{
    public class ApplicationDbContext : IdentityDbContext<User>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }
        public DbSet<Project> Projects { get; set; }
        public DbSet<ProjectMember> ProjectMembers { get; set; }
        public DbSet<Skill> Skills { get; set; }
        public DbSet<UserSkill> UserSkills { get; set; }
        public DbSet<ProjectSkill> ProjectSkills { get; set; }
        public DbSet<SkillLabel> SkillLabels { get; set; }
        public DbSet<SkillHierarchy> SkillHierarchy { get; set; }
        public DbSet<SkillRelation> SkillRelations { get; set; }
        public DbSet<SkillCollection> SkillCollections { get; set; }
        public DbSet<Occupation> Occupations { get; set; }
        public DbSet<OccupationSkill> OccupationSkills { get; set; }
        public DbSet<ContactRequest> ContactRequests { get; set; }
        public DbSet<CollaborationAgreement> CollaborationAgreements { get; set; }
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.Entity<User>().ToTable("Users");
            builder.Entity<Project>().ToTable("Projects");
            builder.Entity<ProjectMember>().ToTable("ProjectMembers");
            builder.Entity<ContactRequest>().ToTable("ContactRequests");
            builder.Entity<CollaborationAgreement>().ToTable("CollaborationAgreements");


            builder.Entity<Project>()
                .HasOne(p => p.Owner)
                .WithMany()
                .HasForeignKey(p => p.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ProjectMember>()
                .HasKey(pm => new { pm.ProjectId, pm.UserId });

            builder.Entity<ProjectMember>()
                .HasOne(pm => pm.Project)
                .WithMany(p => p.ProjectMembers)
                .HasForeignKey(pm => pm.ProjectId);

            builder.Entity<ProjectMember>()
                .HasOne(pm => pm.User)
                .WithMany(u => u.ProjectMembers)
                .HasForeignKey(pm => pm.UserId);


            // Skills catalogue and user/project skills (docs/features/skills-model-design.md)
            builder.ApplyConfiguration(new SkillConfiguration());
            builder.ApplyConfiguration(new SkillLabelConfiguration());
            builder.ApplyConfiguration(new SkillHierarchyConfiguration());
            builder.ApplyConfiguration(new SkillRelationConfiguration());
            builder.ApplyConfiguration(new SkillCollectionConfiguration());
            builder.ApplyConfiguration(new OccupationConfiguration());
            builder.ApplyConfiguration(new OccupationSkillConfiguration());
            builder.ApplyConfiguration(new UserSkillConfiguration());
            builder.ApplyConfiguration(new ProjectSkillConfiguration());

            builder.Entity<ContactRequest>()
              .HasOne(cr => cr.Sender)
              .WithMany(u => u.SentContactRequests)
              .HasForeignKey(cr => cr.SenderId)
              .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ContactRequest>()
                .HasOne(cr => cr.Receiver)
                .WithMany(u => u.ReceivedContactRequests)
                .HasForeignKey(cr => cr.ReceiverId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
