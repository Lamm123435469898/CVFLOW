using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Reflection;

namespace CVFlow.Infrastructure.Persistence;

public class CVFlowDbContext : DbContext
{
    public CVFlowDbContext(DbContextOptions<CVFlowDbContext> options) : base(options)
    {
    }

    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<JobPublication> JobPublications => Set<JobPublication>();
    public DbSet<PrivateCvCheck> PrivateCvChecks => Set<PrivateCvCheck>();
    public DbSet<JobApplication> JobApplications => Set<JobApplication>();
    public DbSet<JobRequirement> JobRequirements => Set<JobRequirement>();
    public DbSet<AIProcessingJob> AIProcessingJobs => Set<AIProcessingJob>();
    public DbSet<Resume> Resumes => Set<Resume>();
    public DbSet<Candidate> Candidates => Set<Candidate>();
    public DbSet<ScreeningRun> ScreeningRuns => Set<ScreeningRun>();
    public DbSet<CandidateScreeningResult> CandidateScreeningResults => Set<CandidateScreeningResult>();
    public DbSet<MatchEvidence> MatchEvidence => Set<MatchEvidence>();
    public DbSet<ResumeEmbedding> ResumeEmbeddings => Set<ResumeEmbedding>();
    public DbSet<CandidateRequirementEvaluation> CandidateRequirementEvaluations => Set<CandidateRequirementEvaluation>();
    public DbSet<CandidateDecision> CandidateDecisions => Set<CandidateDecision>();
    public DbSet<User> Users => Set<User>();
    
    public DbSet<Interview> Interviews => Set<Interview>();
    public DbSet<InterviewSlot> InterviewSlots => Set<InterviewSlot>();
    public DbSet<InterviewOutbox> InterviewOutboxes => Set<InterviewOutbox>();
    public DbSet<ProcessedWebhookEvent> ProcessedWebhookEvents => Set<ProcessedWebhookEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        
        modelBuilder.HasPostgresExtension("vector");
        
        // Apply configurations from the assembly containing JobConfiguration
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

    }
}
