using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CVFlow.Infrastructure.Persistence.Configurations;
public sealed class PublicationConfiguration : IEntityTypeConfiguration<JobPublication>
{
    public void Configure(EntityTypeBuilder<JobPublication> b)
    {
        b.ToTable("job_publications"); b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.JobId).HasColumnName("job_id");
        b.Property(x => x.Revision).HasColumnName("revision");
        b.Property(x => x.IsPublic).HasColumnName("is_public");
        b.Property(x => x.SnapshotJson).HasColumnName("snapshot_json").HasColumnType("text");
        b.Property(x => x.PublishedAt).HasColumnName("published_at");
        b.HasIndex(x => x.JobId).IsUnique();
        b.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class PrivateCvCheckConfiguration : IEntityTypeConfiguration<PrivateCvCheck>
{
    public void Configure(EntityTypeBuilder<PrivateCvCheck> b)
    {
        b.ToTable("private_cv_checks"); b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.JobId).HasColumnName("job_id");
        b.Property(x => x.PublicationRevision).HasColumnName("publication_revision");
        b.Property(x => x.FileName).HasColumnName("file_name").HasMaxLength(200);
        b.Property(x => x.StorageKey).HasColumnName("storage_key");
        b.Property(x => x.FileHash).HasColumnName("file_hash");
        b.Property(x => x.ResultJson).HasColumnName("result_json").HasColumnType("text");
        b.Property(x => x.CreatedAt).HasColumnName("created_at");
        b.HasIndex(x => new { x.UserId, x.CreatedAt });
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
    }
}
public sealed class JobApplicationConfiguration : IEntityTypeConfiguration<JobApplication>
{
    public void Configure(EntityTypeBuilder<JobApplication> b)
    {
        b.ToTable("job_applications"); b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id");
        b.Property(x => x.UserId).HasColumnName("user_id");
        b.Property(x => x.JobId).HasColumnName("job_id");
        b.Property(x => x.CheckId).HasColumnName("check_id");
        b.Property(x => x.ResumeId).HasColumnName("resume_id");
        b.Property(x => x.PublicationRevision).HasColumnName("publication_revision");
        b.Property(x => x.ConsentedAt).HasColumnName("consented_at");
        b.HasIndex(x => new { x.UserId, x.JobId }).IsUnique();
        b.HasIndex(x => x.ResumeId).IsUnique();
        b.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Job>().WithMany().HasForeignKey(x => x.JobId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<PrivateCvCheck>().WithMany().HasForeignKey(x => x.CheckId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Resume>().WithMany().HasForeignKey(x => x.ResumeId).OnDelete(DeleteBehavior.Restrict);
    }
}

