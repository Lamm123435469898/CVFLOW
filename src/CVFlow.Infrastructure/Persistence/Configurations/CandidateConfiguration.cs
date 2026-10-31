using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CVFlow.Infrastructure.Persistence.Configurations;

public class CandidateConfiguration : IEntityTypeConfiguration<Candidate>
{
    public void Configure(EntityTypeBuilder<Candidate> builder)
    {
        builder.ToTable("candidates");

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("id");
        
        builder.Property(c => c.FullName).HasColumnName("full_name").IsRequired().HasMaxLength(255);
        builder.Property(c => c.Email).HasColumnName("email").IsRequired().HasMaxLength(255);
        builder.Property(c => c.Phone).HasColumnName("phone").HasMaxLength(50);
        
        builder.Property(c => c.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(c => c.Education)
            .HasColumnName("education")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(c => c.Experience)
            .HasColumnName("experience")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(c => c.Skills)
            .HasColumnName("skills")
            .HasColumnType("jsonb")
            .IsRequired();
    }
}
