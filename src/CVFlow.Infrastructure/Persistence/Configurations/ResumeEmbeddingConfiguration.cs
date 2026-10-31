using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System;
using System.Linq;

namespace CVFlow.Infrastructure.Persistence.Configurations;

public class ResumeEmbeddingConfiguration : IEntityTypeConfiguration<ResumeEmbedding>
{
    public void Configure(EntityTypeBuilder<ResumeEmbedding> builder)
    {
        builder.ToTable("resume_embeddings");

        builder.HasKey(e => e.Id);
        
        builder.Ignore(e => e.Embedding);

        builder.Property(e => e.Id)
            .HasColumnName("id")
            .IsRequired();

        builder.Property(e => e.ResumeId)
            .HasColumnName("resume_id")
            .IsRequired();

        builder.Property(e => e.ChunkIndex)
            .HasColumnName("chunk_index")
            .IsRequired();

        builder.Property(e => e.Content)
            .HasColumnName("content")
            .IsRequired();

        // Unique constraint
        builder.HasIndex(e => new { e.ResumeId, e.ChunkIndex })
            .IsUnique();

        var comparer = new ValueComparer<float[]>(
            (c1, c2) => c1 != null && c2 != null && c1.SequenceEqual(c2),
            c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            c => c.ToArray()
        );

        var converter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<float[], Pgvector.Vector>(
            v => new Pgvector.Vector(v),
            v => v.ToArray()
        );

        // Map private _embedding field
        builder.Property(typeof(float[]), "_embedding")
            .HasColumnName("embedding")
            .HasColumnType("vector(768)")
            .HasConversion(converter)
            .Metadata.SetValueComparer(comparer);
    }
}
