using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CVFlow.Infrastructure.Persistence.Configurations;

public class ResumeConfiguration : IEntityTypeConfiguration<Resume>
{
    public void Configure(EntityTypeBuilder<Resume> builder)
    {
        builder.ToTable("resumes");

        builder.HasKey(r => r.Id);
        
        builder.Property(r => r.Id)
            .HasColumnName("id");

        builder.Property(r => r.JobId)
            .HasColumnName("job_id")
            .IsRequired();

        builder.Property(r => r.CandidateId)
            .HasColumnName("candidate_id")
            .IsRequired(false);

        builder.HasOne<Job>()
            .WithMany()
            .HasForeignKey(r => r.JobId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(r => r.FileName)
            .HasColumnName("file_name")
            .IsRequired()
            .HasMaxLength(255);

        builder.Property(r => r.StorageKey)
            .HasColumnName("storage_key")
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(r => r.FileHash)
            .HasColumnName("file_hash")
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(r => r.ParsingStatus)
            .HasColumnName("parsing_status")
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(r => r.ParsedText)
            .HasColumnName("parsed_text");
    }
}
