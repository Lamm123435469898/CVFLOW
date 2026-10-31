extern alias Smoke;
using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CVFlow.Api.Auth;
using CVFlow.Api.Controllers;
using CVFlow.Api.Workers;
using CVFlow.Application.AI;
using CVFlow.Application.AI.Models;
using CVFlow.Application.Auth;
using CVFlow.Application.Copilot.Models;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs;
using CVFlow.Application.Jobs.Analysis;
using CVFlow.Application.Jobs.Requirements;
using CVFlow.Application.Marketplace;
using CVFlow.Application.Resumes;
using CVFlow.Application.Screening;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure;
using CVFlow.Infrastructure.Jobs;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Repositories;
using CVFlow.Infrastructure.Storage;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace CVFlow.Acceptance;

internal static class Program
{
    internal const string Model = "gemini-3.5-flash-lite";
    internal const string Jd = "SYNTHETIC JD ONLY: fictional API developer. The only soft (preferred, not mandatory) criterion is experience developing C# ASP.NET APIs. Extract exactly this one criterion and no others.";
    internal const string Cv = "SYNTHETIC TEST ONLY. FullName: Synthetic Example. Email: synthetic@example.invalid. Skills: C#, .NET, PostgreSQL. Experience: built fictional ASP.NET APIs for two years.";
    internal const string Password = "synthetic-only-fixture-password-2026";
    private static async Task<int> Main(string[] args)
    {
        bool live = args.SequenceEqual(new[] { "--live", "--budget-approved" });
        if (!live && !args.SequenceEqual(new[] { "--fake" })) { Console.WriteLine("BLOCKED: explicit mode required."); return 2; }
        try { return await Run(live); }
        catch { Console.WriteLine("PERSISTED_ACCEPTANCE_BLOCKED: details suppressed; no repair or automatic retry."); return 2; }
    }
    private static async Task<int> Run(bool live)
    {
        var conn = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("CVFLOW_ACCEPTANCE_CONNECTION"));
        const string marker = "cae2e0a47aa84e918782a13037d73883";
        if (conn.Host != "127.0.0.1" || conn.Port != 55432 || conn.Database != "cvflow_verify_mp_" + marker ||
            conn.Username != "cvflow_dev_app" || string.IsNullOrWhiteSpace(conn.Password)) throw new InvalidOperationException();
        conn.IncludeErrorDetail = false; conn.Timeout = 5; conn.CommandTimeout = 10;
        await using (var probe = new NpgsqlConnection(conn.ConnectionString))
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await probe.OpenAsync(deadline.Token);
            await using var command = new NpgsqlCommand("SELECT shobj_description(oid,'pg_database') FROM pg_database WHERE datname=current_database() AND current_user='cvflow_dev_app' AND pg_get_userbyid(datdba)='postgres' AND current_setting('server_version_num')::int/10000=16", probe);
            if ((await command.ExecuteScalarAsync(deadline.Token)) as string != "cvflow-verify-session:" + marker) throw new InvalidOperationException();
        }
        var key = live ? Environment.GetEnvironmentVariable("Gemini__ApiKey") : "DUMMY";
        if (string.IsNullOrWhiteSpace(key) || (live && Environment.GetEnvironmentVariable("Gemini__Model") != Model)) throw new InvalidOperationException();
        var state = new FixtureState(live);
        using var gate = new Smoke::BudgetHandler(live ? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false } : new Smoke::FakeHandler());
        using var client = new HttpClient(gate) { Timeout = TimeSpan.FromSeconds(45) };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:ApiKey"] = key, ["Gemini:Model"] = Model }).Build();
        var ai = new FixedAi(new Smoke::CVFlow.Infrastructure.AI.GeminiAIService(client, config), state);
        var embedding = new Smoke::CVFlow.Infrastructure.AI.GeminiEmbeddingService(client, config);
        var root = Path.Combine("D:\\CVFlow\\.tmp", "persisted-ai-" + state.Id);
        var signing = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(64));
        const string issuer = "cvflow-isolated-ai-acceptance";
        using var host = new WebHostBuilder().UseKestrel(o => { o.Listen(IPAddress.Loopback, 5090); o.Limits.MaxRequestBodySize = 1024 * 1024; })
        .ConfigureLogging(o => o.ClearProviders()).ConfigureServices(services => {
            services.AddLogging(); services.AddHttpContextAccessor(); services.AddSingleton<IConfiguration>(config);
            services.AddScoped<FixtureUploadFilter>();
            services.AddControllers(o => { o.Filters.Add<RecruitmentAccessExceptionFilter>(); o.Filters.Add<FixtureUploadFilter>(); }).AddApplicationPart(typeof(JobsController).Assembly);
            services.AddInfrastructure(conn.ConnectionString);
            services.AddSingleton(state); services.AddSingleton<IAIService>(ai); services.AddSingleton<IEmbeddingService>(embedding);
            services.AddScoped<IJobRepository>(sp => new FixtureJobs(sp.GetRequiredService<CVFlowDbContext>(), state));
            services.AddScoped<IAIProcessingJobRepository>(sp => new FixtureQueue(sp.GetRequiredService<CVFlowDbContext>(), state));
            services.AddScoped<IPrivateCvEvaluator>(sp => new OnceEvaluator(new PrivateCvEvaluator(ai, embedding,
                new ResumeTextChunker(), new HardFilterEngine(), new CandidateScoringEngine()), state));
            services.ConfigureAll<HttpClientFactoryOptions>(o => o.HttpMessageHandlerBuilderActions.Add(b => b.PrimaryHandler = new DenyHttp()));
            services.AddScoped<ICurrentUser, HttpContextCurrentUser>(); services.AddScoped<JobService>(); services.AddScoped<AnalyzeJobDescriptionService>();
            services.AddScoped<IJobRequirementService, JobRequirementService>(); services.AddScoped<IUploadResumeService, UploadResumeService>();
            services.AddScoped<IStartScreeningService, StartScreeningService>();
            services.AddScoped<MarketplaceErrorFilter>(); services.AddSingleton(new MarketplaceOptions { Enabled = true, EnableSelfChecks = true });
            services.AddSingleton<IOptions<JwtSettings>>(Options.Create(new JwtSettings { Secret = signing, Issuer = issuer, Audience = issuer, ExpirationMinutes = 30 }));
            services.Configure<StorageSettings>(s => s.RootPath = root);
            services.AddRateLimiter(CVFlow.Api.Marketplace.MarketplaceRateLimiting.Configure);
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o => {
                o.MapInboundClaims = false; o.Events = new() { OnTokenValidated = AccountBearerValidation.ValidateAsync };
                o.TokenValidationParameters = new() { ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = issuer,
                    ValidateLifetime = true, ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signing)),
                    ClockSkew = TimeSpan.Zero, NameClaimType = "sub", RoleClaimType = ClaimTypes.Role };
            }); services.AddAuthorization();
        }).Configure(app => {
            app.Use(async (ctx, next) => {
                ctx.Response.Headers.CacheControl = "no-store"; ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
                if (ctx.Request.Host.Value != "127.0.0.1:5090" || ctx.Request.Headers["Sec-Fetch-Site"] == "cross-site" ||
                    (ctx.Request.Method != "GET" && ctx.Request.Headers.Origin.Count > 0 && ctx.Request.Headers.Origin != "http://127.0.0.1:5090")) { ctx.Response.StatusCode = 403; return; }
                if (!state.Ready) { ctx.Response.StatusCode = 503; return; }
                try {
                    var path = ctx.Request.Path.Value!;
                    if (path == "/acceptance") { await ctx.Response.WriteAsync(state.Instructions()); return; }
                    if (path == "/acceptance/state") {
                        var sentinel = await ctx.RequestServices.GetRequiredService<CVFlowDbContext>().AIProcessingJobs.AsNoTracking().Where(j => j.Id == state.SentinelQueue).Select(j => j.Status).SingleAsync();
                        var analysisQueue = state.AnalysisQueueId == Guid.Empty ? null : await ctx.RequestServices.GetRequiredService<CVFlowDbContext>().AIProcessingJobs.AsNoTracking()
                            .Where(j => j.Id == state.AnalysisQueueId)
                            .Select(j => new { j.Status, j.ErrorMessage })
                            .SingleOrDefaultAsync(ctx.RequestAborted);
                        await ctx.Response.WriteAsJsonAsync(new {
                            provider = live ? "LIVE" : "FAKE", state.Id, state.JobId,
                            requestsAttempted = gate.Attempts, lastHttpStatus = gate.LastStatus,
                            aiAttempted = state.Analyzed, checkAttempted = state.Checked,
                            analysisQueueStatus = analysisQueue?.Status.ToString() ?? (state.Analyzed ? "UNKNOWN" : "NOT_REQUESTED"),
                            analysisFailureCategory = SafeFailureCategory(analysisQueue?.ErrorMessage),
                            analysisFixtureRejection = state.AnalysisFixtureRejection,
                            unrelatedQueueStatus = sentinel.ToString(), database = conn.Database, syntheticOnly = true
                        }); return;
                    }
                    if (path == "/acceptance/cv.docx") { ctx.Response.ContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"; ctx.Response.Headers.ContentDisposition = "attachment; filename=synthetic.docx"; await ctx.Response.Body.WriteAsync(state.Docx); return; }
                    if (path.StartsWith("/api/")) {
                        if (path == "/api/public/jobs" && ctx.Request.Method == "GET") {
                            var publication = state.JobId == Guid.Empty ? null : await ctx.RequestServices.GetRequiredService<IMarketplaceStore>().PublicJobAsync(state.JobId, ctx.RequestAborted);
                            await ctx.Response.WriteAsJsonAsync(new PublicJobPage(publication is null ? [] : [publication], 1, false)); return;
                        }
                        if (path.StartsWith("/api/public/jobs/") && path != "/api/public/jobs/" + state.JobId) { ctx.Response.StatusCode = 403; return; }
                        bool write = ctx.Request.Method != "GET";
                        bool allowed = path == "/api/auth/login" || (!write && path == "/api/jobs") ||
                            (ctx.Request.Method == "POST" && path == "/api/jobs") ||
                            (!write && path.StartsWith("/api/public/jobs")) ||
                            path.StartsWith("/api/candidate/checks") || (!write && path.StartsWith("/api/candidate/applications")) ||
                            (state.JobId != Guid.Empty && (path.StartsWith("/api/jobs/" + state.JobId) || path.StartsWith("/api/marketplace/jobs/" + state.JobId)));
                        if (!allowed || path.Contains("screening-runs") || path.Contains("/decision") ||
                            (write && path.Contains("/resumes")) || (write && path.Contains("/publish") && ctx.Request.Method != "POST"))
                        { ctx.Response.StatusCode = 403; return; }
                        if (write) await state.Mutation.WaitAsync(ctx.RequestAborted);
                        try {
                            await next();
                            if (ctx.Request.Method == "POST" && path == "/api/jobs/" + state.JobId + "/analyze" && ctx.Response.StatusCode == 202 && !state.Analyzed) {
                                state.Analyzed = true;
                                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                                using var worker = ActivatorUtilities.CreateInstance<AIProcessingWorker>(hostServices!);
                                var tick = typeof(AIProcessingWorker).GetMethod("TryProcessNextJobAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
                                await (Task<bool>)tick.Invoke(worker, [deadline.Token])!;
                            }
                        } finally { if (write) state.Mutation.Release(); }
                        return;
                    }
                    await next();
                } catch (Exception error) {
                    // Type and managed method names only; no exception message, arguments, provider body or inner exception.
                    Console.WriteLine("FIXTURE_FAILURE type=" + error.GetType().Name + "; method=" + new System.Diagnostics.StackTrace(error).GetFrame(0)?.GetMethod()?.Name);
                    if (!ctx.Response.HasStarted) { ctx.Response.StatusCode = 409; await ctx.Response.WriteAsJsonAsync(new { error = "Isolated acceptance refused or failed; do not retry automatically." }); }
                }
            });
            var files = new PhysicalFileProvider("D:\\CVFlow\\frontend\\dist");
            app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files }); app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
            app.UseRouting(); app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter(); app.UseEndpoints(e => e.MapControllers());
        }).Build();
        hostServices = host.Services;
        using (var scope = host.Services.CreateScope()) {
            var db = scope.ServiceProvider.GetRequiredService<CVFlowDbContext>(); var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            foreach (var (id, email, role) in state.Actors()) db.Users.Add(new User { Id = id, Email = email, Role = role, IsActive = true,
                PasswordHash = hasher.HashPassword(Password), CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
            db.Jobs.Add(new Job(state.SentinelJob, "Unrelated synthetic queue sentinel") { CreatedBy = state.Other, Description = "Do not process this synthetic sentinel." });
            db.AIProcessingJobs.Add(new AIProcessingJob(state.SentinelQueue, AIProcessingEntityType.Job, state.SentinelJob, "AnalyzeJobDescription", "{}"));
            await db.SaveChangesAsync();
        }
        state.Ready = true;
        Console.WriteLine(state.Instructions());
        await host.RunAsync();
        Console.WriteLine(JsonSerializer.Serialize(new { requestsAttempted = gate.Attempts, lastHttpStatus = gate.LastStatus, session = state.Id, jobId = state.JobId, syntheticOnly = true, databaseUsed = true, provider = live ? "LIVE" : "FAKE" }));
        return 0;
    }
    private static IServiceProvider? hostServices;

    private static string? SafeFailureCategory(string? error) => error switch
    {
        null => null,
        "AI_CONFIGURATION" or "AI_PROVIDER_TRANSIENT" or "AI_PROVIDER_FAILURE" or
        "PROCESSING_CANCELLED" or "CV_FILE_MISSING" or "INVALID_PROCESSING_DATA" or
        "PERSISTENCE_FAILURE" or "PROCESSING_CONFLICT" or "PROCESSING_FAILURE" => error,
        _ => "OTHER"
    };
}

internal sealed class FixtureState(bool live)
{
    public string Id { get; } = Guid.NewGuid().ToString("N");
    public Guid Owner { get; } = Guid.NewGuid(); public Guid Other { get; } = Guid.NewGuid();
    public Guid Candidate { get; } = Guid.NewGuid(); public Guid CandidateB { get; } = Guid.NewGuid();
    public Guid SentinelJob { get; } = Guid.NewGuid(); public Guid SentinelQueue { get; } = Guid.NewGuid();
    public Guid JobId; public Guid AnalysisQueueId; public bool Analyzed; public bool Checked; public bool Ready; public string? ExtractedRequirement; public string? AnalysisFixtureRejection;
    public SemaphoreSlim Mutation { get; } = new(1,1);
    public byte[] Docx { get; } = MakeDocx();
    public IEnumerable<(Guid, string, UserRole)> Actors() => [(Owner, "owner-"+Id+"@example.invalid", UserRole.Recruiter), (Other, "other-"+Id+"@example.invalid", UserRole.Recruiter), (Candidate, "candidate-"+Id+"@example.invalid", UserRole.Candidate), (CandidateB, "candidate-b-"+Id+"@example.invalid", UserRole.Candidate)];
    public string Instructions() => $"ISOLATED MAIN REACT UI http://127.0.0.1:5090 ; provider={(live ? "LIVE" : "FAKE")} ; no workers; max4 provider sends\nSession={Id}\nRecruiter=owner-{Id}@example.invalid\nCandidate=candidate-{Id}@example.invalid\nOther recruiter=other-{Id}@example.invalid\nCandidate B=candidate-b-{Id}@example.invalid\nSynthetic-only password={Program.Password}\nJD={Program.Jd}\nDownload exact synthetic CV: http://127.0.0.1:5090/acceptance/cv.docx\nInstructions/state: /acceptance and /acceptance/state\nNo real CV. No reset. Ctrl+C to stop; rows/files retained in owned test target.";
    private static byte[] MakeDocx() { using var stream = new MemoryStream(); using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true)) { var main = doc.AddMainDocumentPart(); main.Document = new Document(new Body(new Paragraph(new Run(new Text(Program.Cv))))); } return stream.ToArray(); }
}
internal sealed class FixedAi(IAIService inner, FixtureState state) : IAIService
{
    public async Task<ExtractedJobRequirementsResult> ExtractJobRequirementsAsync(string text, CancellationToken ct) {
        if (text != Program.Jd) { state.AnalysisFixtureRejection = "UNEXPECTED_JD"; throw new FormatException(); }
        ExtractedJobRequirementsResult result;
        try { result = await inner.ExtractJobRequirementsAsync(text, ct); }
        catch (FormatException) { state.AnalysisFixtureRejection = "AI_RESPONSE_FORMAT"; throw; }
        if (result.Requirements.Count != 1) { state.AnalysisFixtureRejection = "REQUIREMENT_COUNT_MISMATCH"; throw new FormatException(); }
        if (result.Requirements[0].IsHardRequirement) { state.AnalysisFixtureRejection = "REQUIREMENT_CLASSIFIED_HARD"; throw new FormatException(); }
        state.ExtractedRequirement = result.Requirements[0].Requirement; return result;
    }
    public Task<ExtractedCandidateProfileResult> ExtractCandidateProfileAsync(string text, CancellationToken ct) => text.Trim() == Program.Cv ? inner.ExtractCandidateProfileAsync(text, ct) : throw new FormatException();
    public Task<CopilotAnalysisResult> GenerateCopilotResponseAsync(CopilotPromptContext context, string? question, CancellationToken ct = default) => throw new InvalidOperationException();
}
internal sealed class OnceEvaluator(IPrivateCvEvaluator inner, FixtureState state) : IPrivateCvEvaluator
{
    public Task<CvCheckResult> EvaluateAsync(string text, PublicJob job, CancellationToken ct) {
        if (state.Checked || !state.Analyzed || job.Id != state.JobId || job.Description != Program.Jd || job.Requirements.Count != 1 || job.Requirements[0].IsHardRequirement || job.Requirements[0].Requirement != state.ExtractedRequirement ||
            new ResumeTextChunker().ChunkText(text).Count != 1 || text.Trim() != Program.Cv) throw new MarketplaceException(409, "Fixture requires one soft criterion, fixed CV and one check attempt.");
        state.Checked = true; return inner.EvaluateAsync(text, job, ct);
    }
}
internal sealed class FixtureJobs(CVFlowDbContext db, FixtureState state) : IJobRepository
{
    private readonly JobRepository inner = new(db);
    public async Task AddAsync(Job job, CancellationToken ct) {
        if (state.JobId != Guid.Empty || job.CreatedBy != state.Owner || job.Description != Program.Jd) throw new MarketplaceException(409, "Use the exact synthetic JD once as the fixture owner.");
        await inner.AddAsync(job, ct); state.JobId = job.Id;
    }
    public Task<Job?> GetByIdAsync(Guid id, CancellationToken ct) => inner.GetByIdAsync(id, ct);
    public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => inner.ExistsAsync(id, ct);
    public Task UpdateAsync(Job job, CancellationToken ct) => job.Id == state.JobId && job.Description == Program.Jd ? inner.UpdateAsync(job, ct) : throw new MarketplaceException(409, "Fixed synthetic JD only.");
}
internal sealed class FixtureQueue(CVFlowDbContext db, FixtureState state) : IAIProcessingJobRepository
{
    private readonly AIProcessingJobRepository inner = new(db);
    public async Task<Guid> EnqueueJobAnalysisAsync(AIProcessingJob job, string expectedDescription, CancellationToken ct) {
        if (expectedDescription != Program.Jd) throw new MarketplaceException(409, "Fixed synthetic JD only.");
        await EnqueueAsync(job, ct);
        return job.Id;
    }
    public Task EnqueueAsync(AIProcessingJob job, CancellationToken ct) {
        if (state.Analyzed || job.EntityId != state.JobId || job.EntityType != AIProcessingEntityType.Job || job.JobType != "AnalyzeJobDescription") throw new MarketplaceException(409, "Only one owned JD analysis is permitted.");
        return EnqueueOwnedAsync(job, ct);
    }
    private async Task EnqueueOwnedAsync(AIProcessingJob job, CancellationToken ct) { await inner.EnqueueAsync(job, ct); state.AnalysisQueueId = job.Id; }
    public async Task<AIProcessingJob?> ClaimNextJobAsync(string type, string entity, string token, CancellationToken ct) {
        if (state.JobId == Guid.Empty || type != "AnalyzeJobDescription" || entity != "Job" || string.IsNullOrWhiteSpace(token)) throw new InvalidOperationException();
        var rows = await db.AIProcessingJobs.FromSqlInterpolated($@"UPDATE ai_processing_jobs SET status='Processing',claim_token={token},claimed_at=NOW(),updated_at=NOW()
            WHERE id=(SELECT id FROM ai_processing_jobs WHERE status='Pending' AND job_type={type} AND entity_type={entity} AND entity_id={state.JobId}
            ORDER BY created_at,id FOR UPDATE SKIP LOCKED LIMIT 1) RETURNING *").AsNoTracking().ToListAsync(ct);
        return rows.SingleOrDefault();
    }
    public async Task FailJobAsync(Guid id, string token, string error, CancellationToken ct) {
        if (!await db.AIProcessingJobs.AnyAsync(j => j.Id == id && j.EntityId == state.JobId, ct)) throw new InvalidOperationException();
        await inner.FailJobAsync(id, token, error, ct);
    }
    public Task RecoverStaleJobsAsync(CancellationToken ct) => throw new InvalidOperationException("No broad recovery in fixture.");
}
internal sealed class DenyHttp : HttpMessageHandler
{ protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => throw new InvalidOperationException(); }

// Run after MVC's request-size authorization filter and model binding, never read the body early in middleware.
internal sealed class FixtureUploadFilter(FixtureState state) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.Request.Method == "POST" && context.HttpContext.Request.Path == "/api/candidate/checks") {
            if (!context.ActionArguments.TryGetValue("file", out var value) || value is not IFormFile file || file.Length != state.Docx.Length ||
                !context.ActionArguments.TryGetValue("jobId", out var id) || id is not Guid job || job != state.JobId) {
                context.Result = new BadRequestObjectResult(new { error = "Only this session's synthetic DOCX is accepted." }); return;
            }
            using var bytes = new MemoryStream(); await file.CopyToAsync(bytes, context.HttpContext.RequestAborted);
            if (!bytes.ToArray().AsSpan().SequenceEqual(state.Docx)) { context.Result = new BadRequestObjectResult(new { error = "Use the exact provided synthetic DOCX." }); return; }
        }
        await next();
    }
}
