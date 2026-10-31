using CVFlow.Application.Jobs;
using CVFlow.Infrastructure.Jobs;
using CVFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pgvector.Npgsql;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CVFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        var dataSourceBuilder = new Npgsql.NpgsqlDataSourceBuilder(connectionString);
        dataSourceBuilder.EnableDynamicJson();
        dataSourceBuilder.UseVector();
        var dataSource = dataSourceBuilder.Build();

        services.AddDbContext<CVFlowDbContext>(options =>
        {
            options.UseNpgsql(dataSource, o => o.UseVector());
            options.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.CoreEventId.ManyServiceProvidersCreatedWarning));
        });

        services.AddScoped<IJobRepository, JobRepository>();
        services.AddScoped<IRecruiterWorkspaceStore, CVFlow.Infrastructure.Persistence.Queries.RecruiterWorkspaceStore>();
        services.AddScoped<RecruiterWorkspaceService>();
        services.AddScoped<CVFlow.Application.Marketplace.IMarketplaceStore, CVFlow.Infrastructure.Marketplace.MarketplaceStore>();
        services.AddScoped<CVFlow.Application.Marketplace.IPrivateCvEvaluator, CVFlow.Application.Marketplace.PrivateCvEvaluator>();
        services.AddScoped<CVFlow.Application.Marketplace.MarketplaceService>();
        services.AddScoped<CVFlow.Application.Auth.IJobAccessMetadataReader, CVFlow.Infrastructure.Persistence.Queries.JobAccessMetadataReader>();
        services.AddScoped<CVFlow.Application.Auth.IJobAccessAuthorizer, CVFlow.Application.Auth.JobAccessAuthorizer>();
        services.AddScoped<CVFlow.Application.Interfaces.IUserPersistence, CVFlow.Infrastructure.Persistence.Repositories.UserPersistence>();
        services.AddScoped<CVFlow.Application.Auth.IPasswordHasher, CVFlow.Infrastructure.Auth.PasswordHasher>();
        services.AddScoped<CVFlow.Application.Auth.IJwtTokenGenerator, CVFlow.Infrastructure.Auth.JwtTokenGenerator>();
        services.AddScoped<CVFlow.Application.Auth.IAuthService, CVFlow.Application.Auth.AuthService>();
        services.TryAddSingleton(new CVFlow.Application.Auth.AccountActionOptions());
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.TryAddSingleton<CVFlow.Application.Auth.IAccountActionMail, CVFlow.Infrastructure.Auth.UnavailableAccountMail>();
        services.AddScoped<CVFlow.Application.Auth.IAccountActionStore, CVFlow.Infrastructure.Auth.AccountActionStore>();
        services.AddScoped<CVFlow.Application.Auth.AccountActionService>();
        services.AddScoped<CVFlow.Application.Auth.IAccountSessionStore, CVFlow.Infrastructure.Auth.AccountSessionStore>();
        services.AddScoped<CVFlow.Application.Auth.IAccountSessionValidator, CVFlow.Application.Auth.AccountSessionValidator>();
        services.AddScoped<CVFlow.Application.Interfaces.IAIProcessingJobRepository, CVFlow.Infrastructure.Persistence.Repositories.AIProcessingJobRepository>();
        services.AddScoped<CVFlow.Application.Interfaces.IJobRequirementPersistence, CVFlow.Infrastructure.Persistence.Repositories.JobRequirementPersistence>();
        services.AddScoped<CVFlow.Application.Interfaces.IResumePersistence, CVFlow.Infrastructure.Persistence.Repositories.ResumePersistence>();
        services.AddScoped<CVFlow.Application.Interfaces.IScreeningRunPersistence, CVFlow.Infrastructure.Persistence.Repositories.ScreeningRunPersistence>();
        services.AddScoped<CVFlow.Application.Interfaces.IScreeningProcessingReadStore, CVFlow.Infrastructure.Persistence.Repositories.ScreeningProcessingReadStore>();
        services.AddScoped<CVFlow.Application.Interfaces.ICandidateScreeningResultPersistence, CVFlow.Infrastructure.Persistence.Repositories.CandidateScreeningResultPersistence>();
        services.AddScoped<CVFlow.Application.Interfaces.ICandidateDecisionPersistence, CVFlow.Infrastructure.Persistence.Repositories.CandidateDecisionPersistence>();
        services.AddScoped<CVFlow.Application.Screening.ICandidateEligibilityService, CVFlow.Infrastructure.Persistence.Repositories.CandidateEligibilityService>();
        services.AddSingleton<CVFlow.Application.Interfaces.IFileStorage, CVFlow.Infrastructure.Storage.LocalFileStorage>();
        services.TryAddSingleton(new CVFlow.Infrastructure.AI.ProviderBudgetOptions());
        services.AddScoped<CVFlow.Infrastructure.AI.IProviderBudgetStore, CVFlow.Infrastructure.AI.ProviderBudgetStore>();
        services.AddTransient<CVFlow.Infrastructure.AI.ProviderBudgetHandler>();
        services.AddHttpClient<CVFlow.Application.AI.IAIService, CVFlow.Infrastructure.AI.GeminiAIService>()
            .AddHttpMessageHandler<CVFlow.Infrastructure.AI.ProviderBudgetHandler>()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            .RedactLoggedHeaders(new[] { "x-goog-api-key", "Authorization" });
        services.AddHttpClient<CVFlow.Application.AI.IEmbeddingService, CVFlow.Infrastructure.AI.GeminiEmbeddingService>()
            .AddHttpMessageHandler<CVFlow.Infrastructure.AI.ProviderBudgetHandler>()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            .RedactLoggedHeaders(new[] { "x-goog-api-key", "Authorization" });
        services.AddSingleton<CVFlow.Application.AI.IResumeTextChunker, CVFlow.Application.AI.ResumeTextChunker>();
        services.AddScoped<CVFlow.Application.Interfaces.IResumeEmbeddingPersistence, CVFlow.Infrastructure.Persistence.Repositories.ResumeEmbeddingPersistence>();
        services.AddScoped<CVFlow.Application.Interfaces.IResumeEmbeddingSimilarityQuery, CVFlow.Infrastructure.Persistence.Queries.ResumeEmbeddingSimilarityQuery>();
        services.AddScoped<CVFlow.Application.Interfaces.IRecruiterReviewQueryService, CVFlow.Infrastructure.Persistence.Queries.RecruiterReviewQueryService>();
        services.AddScoped<CVFlow.Application.Interfaces.ICopilotContextQueryService, CVFlow.Infrastructure.Persistence.Queries.CopilotContextQueryService>();
        services.AddScoped<CVFlow.Application.Copilot.Validation.ICopilotCitationValidator, CVFlow.Application.Copilot.Validation.CopilotCitationValidator>();
        services.AddScoped<CVFlow.Application.Copilot.Services.IRecruiterCopilotService, CVFlow.Application.Copilot.Services.RecruiterCopilotService>();
        services.AddScoped<CVFlow.Application.Screening.ISemanticMatchingEngine, CVFlow.Application.Screening.SemanticMatchingEngine>();
        services.AddScoped<CVFlow.Application.Screening.IHardFilterEngine, CVFlow.Application.Screening.HardFilterEngine>();
        services.AddScoped<CVFlow.Application.Screening.ICandidateScoringEngine, CVFlow.Application.Screening.CandidateScoringEngine>();
        services.AddScoped<CVFlow.Application.Screening.ICandidateRankingEngine, CVFlow.Application.Screening.CandidateRankingEngine>();
        
        services.AddScoped<CVFlow.Application.Resumes.IResumeTextExtractor, CVFlow.Infrastructure.Resumes.PdfResumeTextExtractor>();
        services.AddScoped<CVFlow.Application.Resumes.IResumeTextExtractor, CVFlow.Infrastructure.Resumes.DocxResumeTextExtractor>();

        services.AddScoped<CVFlow.Application.Interfaces.IInterviewPersistence, CVFlow.Infrastructure.Persistence.Repositories.InterviewPersistence>();
        services.AddScoped<CVFlow.Application.Interfaces.IInterviewTokenService, CVFlow.Application.Interviews.InterviewTokenService>();
        services.AddScoped<CVFlow.Application.Interfaces.IInterviewApplicationService, CVFlow.Application.Interviews.InterviewApplicationService>();

        services.AddHttpClient<CVFlow.Application.Interfaces.IN8nAdapter, CVFlow.Infrastructure.Automation.N8nAdapter>()
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            .RedactLoggedHeaders(new[] { "x-cvflow-signature" });
        services.AddTransient<CVFlow.Application.Interfaces.IInterviewAutomationService>(sp => sp.GetRequiredService<CVFlow.Application.Interfaces.IN8nAdapter>());

        return services;
    }
}
