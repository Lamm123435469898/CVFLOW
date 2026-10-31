using System.Collections.Generic;
using System.Text.Json;
using CVFlow.Domain.Entities;
using CVFlow.Domain.ValueObjects;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CVFlow.Api.Tests.Helpers;

/// <summary>
/// Test-only DbContext derivative that configures InMemory-compatible mappings
/// (such as ignoring vector embeddings and providing JSON conversions for complex collections)
/// exclusively for CVFlow.Api.Tests.
/// This prevents polluting production CVFlowDbContext with test-provider conditional logic.
/// </summary>
public class TestCVFlowDbContext : CVFlowDbContext
{
    public TestCVFlowDbContext(DbContextOptions<CVFlowDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ResumeEmbedding>().Ignore("_embedding");

        modelBuilder.Entity<Candidate>()
            .Property(c => c.Education)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<CandidateEducation>>(v, (JsonSerializerOptions?)null)!
            );

        modelBuilder.Entity<Candidate>()
            .Property(c => c.Experience)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<CandidateExperience>>(v, (JsonSerializerOptions?)null)!
            );

        modelBuilder.Entity<Candidate>()
            .Property(c => c.Skills)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null)!
            );

        modelBuilder.Entity<JobRequirement>()
            .Property(r => r.EvaluationRule)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<EvaluationRule>(v, (JsonSerializerOptions?)null)
            );
    }
}
