using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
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
using CVFlow.Application.Decisions;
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
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Storage;
using CVFlow.Infrastructure.Tests.Persistence;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace CVFlow.Api.Tests.PostgresAcceptance;

// Explicit opt-in isolated PostgreSQL only. No Program, hosted worker loops or external HTTP.
public partial class CoreDatabaseAcceptanceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecruiterAndCandidate_HttpGoldenPath_WithPersistedLogoutAndScopedWorkers(bool secondIndependentSession)
    {
        var connection = new Npgsql.NpgsqlConnectionStringBuilder(TestConnectionHelper.GetConnectionString());
        Assert.True(PostgreSqlTestDatabase.IsOwnedVerificationTarget(connection, Environment.GetEnvironmentVariable("CVFLOW_TEST_SESSION")));
        await Guard();
        var sentinelJob = await SeedJob(); var sentinelQueue = Queue(sentinelJob);
        await using (var seed = TestConnectionHelper.CreateContext())
        { seed.AIProcessingJobs.Add(sentinelQueue); await seed.SaveChangesAsync(); }
        var fixture = Guid.NewGuid().ToString("N"); var owned = new OwnedQueueScope();
        var root = Path.Combine("D:\\CVFlow\\.tmp", "core-db-acceptance-" + Guid.NewGuid().ToString("N"));
        var ai = new SyntheticAi(); var embeddings = new SyntheticEmbeddings();
        const string password = "synthetic-only-fixture-password-2026";
        var issuer = "synthetic-local-acceptance";
        var signing = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(64));
        using var server = new WebHostBuilder().UseKestrel(o => o.Listen(IPAddress.Loopback, 0))
        .ConfigureLogging(o => o.ClearProviders()).ConfigureServices(services =>
        {
            services.AddLogging(); services.AddHttpContextAccessor();
            services.AddControllers(o => o.Filters.Add<RecruitmentAccessExceptionFilter>()).AddApplicationPart(typeof(JobsController).Assembly);
            services.AddInfrastructure(connection.ConnectionString);
            services.AddSingleton(owned); services.AddScoped<IAIProcessingJobRepository, OwnedQueueRepository>();
            services.AddSingleton<IAIService>(ai); services.AddSingleton<IEmbeddingService>(embeddings);
            services.ConfigureAll<HttpClientFactoryOptions>(o => o.HttpMessageHandlerBuilderActions.Add(b => b.PrimaryHandler = new DenyExternalHttp()));
            services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
            services.AddScoped<JobService>(); services.AddScoped<AnalyzeJobDescriptionService>();
            services.AddScoped<IJobRequirementService, JobRequirementService>(); services.AddScoped<IUploadResumeService, UploadResumeService>();
            services.AddScoped<IStartScreeningService, StartScreeningService>(); services.AddScoped<ICandidateDecisionService, CandidateDecisionService>();
            services.AddScoped<MarketplaceErrorFilter>(); services.AddSingleton(new MarketplaceOptions { Enabled = true, EnableSelfChecks = true });
            services.AddSingleton<IOptions<JwtSettings>>(Options.Create(new JwtSettings { Secret = signing, Issuer = issuer, Audience = issuer, ExpirationMinutes = 5 }));
            services.Configure<StorageSettings>(s => s.RootPath = root);
            services.AddRateLimiter(o => { o.AddFixedWindowLimiter("marketplace", x => { x.PermitLimit = 1000; x.Window = TimeSpan.FromMinutes(1); });
                // This isolated golden path tests persistence/authorization, not quota thresholds.
                // Production quotas are exercised by separate HTTP policy tests.
                foreach (var policy in new[] { "cv-check", "auth-login", "recruiter-ai", "auth-session" })
                    o.AddFixedWindowLimiter(policy, x => { x.PermitLimit = 100; x.Window = TimeSpan.FromMinutes(1); }); });
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
            {
                o.MapInboundClaims = false; o.Events = new() { OnTokenValidated = AccountBearerValidation.ValidateAsync };
                o.TokenValidationParameters = new() { ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = issuer,
                    ValidateLifetime = true, ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signing)),
                    ClockSkew = TimeSpan.Zero, NameClaimType = "sub", RoleClaimType = ClaimTypes.Role };
            }); services.AddAuthorization();
        }).Configure(app => {
            if (secondIndependentSession)
            {
                var provider = new PhysicalFileProvider("D:\\CVFlow\\scratch\\release-account-frontend-recovery-2026-10-30");
                app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = provider });
                app.UseStaticFiles(new StaticFileOptions { FileProvider = provider });
            }
            app.UseRouting(); app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter(); app.UseEndpoints(e => e.MapControllers());
        }).Build();
        await server.StartAsync();
        try
        {
            using (var scope = server.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<CVFlowDbContext>();
                var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
                foreach (var email in new[] { "owner-" + fixture + "@example.invalid", "other-" + fixture + "@example.invalid" })
                    db.Users.Add(new User { Id = Guid.NewGuid(), Email = email, Role = UserRole.Recruiter, IsActive = true,
                        PasswordHash = hasher.HashPassword(password), CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow });
                await db.SaveChangesAsync();
            }
            using var owner = await Login(server, "owner-" + fixture + "@example.invalid", password);
            using var other = await Login(server, "other-" + fixture + "@example.invalid", password);
            using var candidate = Client(server); using var candidateB = Client(server);
            foreach (var (client, email) in new[] { (candidate, "candidate-" + fixture + "@example.invalid"), (candidateB, "candidate-b-" + fixture + "@example.invalid") })
            {
                Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/auth/register-candidate", new { email, password })).StatusCode);
                var login = await Read(await client.PostAsJsonAsync("/api/auth/login", new { email, password }));
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.GetProperty("accessToken").GetString());
            }
            var job = await Read(await owner.PostAsJsonAsync("/api/jobs", new { title = "Synthetic C# role", description = "Synthetic C# and PostgreSQL", department = "Test" }));
            var jobId = job.GetProperty("id").GetGuid(); owned.JobId = jobId; var basePath = "/api/jobs/" + jobId;
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(basePath)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await candidate.GetAsync("/api/jobs")).StatusCode);
            Assert.Equal(HttpStatusCode.Accepted, (await owner.PostAsync(basePath + "/analyze", null)).StatusCode);
            await Tick<AIProcessingWorker>(server);
            var requirements = await Read(await owner.GetAsync(basePath + "/requirements"));
            Assert.Equal(2, requirements.GetProperty("requirements").GetArrayLength()); Assert.False(requirements.GetProperty("isConfirmed").GetBoolean());
            await Read(await owner.PostAsJsonAsync(basePath + "/requirements/confirm", new { baseVersion = requirements.GetProperty("version").GetInt32() }));
            await Read(await owner.PatchAsJsonAsync(basePath + "/status", new { status = "Published" }));
            var publication = await Read(await owner.PostAsync("/api/marketplace/jobs/" + jobId + "/publish", null));
            Assert.Equal(jobId, publication.GetProperty("id").GetGuid());
            var publicJob = await Read(await candidate.GetAsync("/api/public/jobs/" + jobId)); Assert.Equal(jobId, publicJob.GetProperty("id").GetGuid());
            var bytes = Docx();
            using var checkBody = Multipart(bytes); checkBody.Add(new StringContent(jobId.ToString()), "jobId"); checkBody.Add(new StringContent("true"), "providerConsent");
            var check = await Read(await candidate.PostAsync("/api/candidate/checks", checkBody)); var checkId = check.GetProperty("id").GetGuid();
            Assert.Equal(100m, check.GetProperty("result").GetProperty("overallScore").GetDecimal());
            Assert.Equal(0, (await Read(await owner.GetAsync("/api/marketplace/jobs/" + jobId + "/applications"))).GetArrayLength());
            Assert.Equal(0, (await Read(await candidateB.GetAsync("/api/candidate/checks"))).GetArrayLength());
            Assert.Equal(HttpStatusCode.NotFound, (await candidateB.PostAsJsonAsync("/api/candidate/checks/" + checkId + "/apply", new { consentToShare = true })).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await candidate.PostAsJsonAsync("/api/candidate/checks/" + checkId + "/apply", new { consentToShare = false })).StatusCode);
            var application = await Read(await candidate.PostAsJsonAsync("/api/candidate/checks/" + checkId + "/apply", new { consentToShare = true }));
            var repeated = await Read(await candidate.PostAsJsonAsync("/api/candidate/checks/" + checkId + "/apply", new { consentToShare = true }));
            Assert.Equal(application.GetProperty("id").GetGuid(), repeated.GetProperty("id").GetGuid());
            var resumeId = application.GetProperty("resumeId").GetGuid();
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(basePath + "/resumes/" + resumeId + "/file")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await candidate.GetAsync(basePath + "/resumes/" + resumeId + "/file")).StatusCode);
            var download = await owner.GetAsync(basePath + "/resumes/" + resumeId + "/file"); Assert.Equal(bytes, await download.Content.ReadAsByteArrayAsync());
            Assert.True(download.Headers.CacheControl!.NoStore); Assert.Equal("attachment", download.Content.Headers.ContentDisposition!.DispositionType);
            var shared = await Read(await owner.GetAsync("/api/marketplace/jobs/" + jobId + "/applications"));
            Assert.DoesNotContain(checkId.ToString(), shared.GetRawText()); Assert.DoesNotContain("overallScore", shared.GetRawText());
            await Tick<ResumeProcessingWorker>(server);
            var resumes = await Read(await owner.GetAsync(basePath + "/resumes")); Assert.Equal("Parsed", resumes[0].GetProperty("parsingStatus").GetString());
            using (var pagedResponse = await owner.GetAsync(basePath + "/resumes/page?page=1"))
            {
                Assert.True(pagedResponse.Headers.CacheControl!.NoStore);
                var page = await Read(pagedResponse); Assert.Equal(resumeId, page.GetProperty("items")[0].GetProperty("id").GetGuid());
                Assert.False(page.GetProperty("hasMore").GetBoolean());
            }
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(basePath + "/resumes/page?page=2")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await candidate.GetAsync(basePath + "/screening-runs?page=1")).StatusCode);
            var ownChecks = await Read(await candidate.GetAsync("/api/candidate/checks/page?page=1"));
            Assert.Equal(checkId, ownChecks.GetProperty("items")[0].GetProperty("id").GetGuid());
            Assert.DoesNotContain("storageKey", ownChecks.GetRawText()); Assert.DoesNotContain("fileHash", ownChecks.GetRawText());
            Assert.Empty((await Read(await candidateB.GetAsync("/api/candidate/checks/page?page=1&userId=" + checkId))).GetProperty("items").EnumerateArray());
            var run = await Read(await owner.PostAsJsonAsync(basePath + "/screening-runs", new { })); var runId = run.GetProperty("screeningRunId").GetGuid();
            await Tick<ScreeningProcessingWorker>(server);
            var runsPage = await Read(await owner.GetAsync(basePath + "/screening-runs?page=1"));
            Assert.Equal(runId, runsPage.GetProperty("items")[0].GetProperty("id").GetGuid());
            Assert.Equal("Completed", runsPage.GetProperty("items")[0].GetProperty("status").GetString());
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(basePath + "/screening-runs?page=1")).StatusCode);
            var results = await Read(await owner.GetAsync("/api/screening-runs/" + runId + "/results"));
            Assert.Equal(1, results.GetArrayLength()); Assert.Equal(100m, results[0].GetProperty("overallScore").GetDecimal()); Assert.Equal(1, results[0].GetProperty("rank").GetInt32());
            var parsedCandidate = results[0].GetProperty("candidateId").GetGuid();
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/screening-runs/" + runId + "/results")).StatusCode);
            var detail = await Read(await owner.GetAsync("/api/screening-runs/" + runId + "/results/" + parsedCandidate));
            Assert.Equal(2, detail.GetProperty("requirements").GetArrayLength());
            using (var scope = server.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<CVFlowDbContext>();
                Assert.Equal(ScreeningRunStatus.Completed, (await db.ScreeningRuns.FindAsync(runId))!.Status);
                Assert.Equal(0, await db.CandidateDecisions.CountAsync(x => x.JobId == jobId)); // AI never selected/rejected the candidate.
                Assert.Equal(1, await db.JobApplications.CountAsync(x => x.JobId == jobId)); Assert.Equal(1, await db.PrivateCvChecks.CountAsync(x => x.JobId == jobId));
            }
            var decision = await Read(await owner.PostAsJsonAsync(basePath + "/candidates/" + parsedCandidate + "/decision", new { decision = "OnHold" }));
            Assert.Equal("OnHold", decision.GetProperty("decision").GetString());
            await Read(await owner.PatchAsJsonAsync(basePath + "/status", new { status = "Closed" }));
            using var upload = Multipart(bytes, "files"); Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsync(basePath + "/resumes", upload)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await candidate.GetAsync("/api/public/jobs/" + jobId)).StatusCode);
            Assert.Equal(1, ai.JdCalls); Assert.Equal(2, ai.ProfileCalls); Assert.True(embeddings.Calls > 0);
            // Same account on two independently issued JWTs; unrelated actor must survive revocation.
            using var secondDevice = await Login(server, "owner-" + fixture + "@example.invalid", password);
            Assert.Equal(HttpStatusCode.OK, (await secondDevice.GetAsync(basePath)).StatusCode);
            using var anonymous = Client(server);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync("/api/auth/logout-all", null)).StatusCode);
            Guid otherAccountId;
            using (var scope = server.Services.CreateScope())
                otherAccountId = await scope.ServiceProvider.GetRequiredService<CVFlowDbContext>().Users
                    .Where(x => x.Email == "other-" + fixture + "@example.invalid").Select(x => x.Id).SingleAsync();
            Assert.Equal(HttpStatusCode.NoContent, (await owner.PostAsJsonAsync("/api/auth/logout-all", new { userId = otherAccountId })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await owner.GetAsync(basePath)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await secondDevice.GetAsync(basePath)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await candidate.GetAsync("/api/candidate/checks")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(basePath)).StatusCode);
            using var freshLogin = await Login(server, "owner-" + fixture + "@example.invalid", password);
            Assert.Equal(HttpStatusCode.OK, (await freshLogin.GetAsync(basePath)).StatusCode);
            if (secondIndependentSession)
            {
                await CoreDatabaseBrowserAcceptance.RunAsync(server, owned, fixture, password, Docx());
                Assert.Equal(2, ai.JdCalls); Assert.Equal(5, ai.ProfileCalls);
            }
            await using var sentinelVerify = TestConnectionHelper.CreateContext();
            var untouched = await sentinelVerify.AIProcessingJobs.AsNoTracking().SingleAsync(x => x.Id == sentinelQueue.Id);
            Assert.Equal(AIProcessingJobStatus.Pending, untouched.Status); Assert.Equal(0, untouched.RetryCount);
            Assert.Null(untouched.ClaimToken); Assert.Null(untouched.ClaimedAt);
        }
        finally
        {
            // Retain only this fixture's synthetic files alongside its retained database rows.
            server.Dispose();
        }
    }

    private static HttpClient Client(IWebHost server) => new()
    {
        BaseAddress = new Uri(server.ServerFeatures.Get<IServerAddressesFeature>()!.Addresses.Single()),
        Timeout = TimeSpan.FromSeconds(20)
    };
    private static async Task<HttpClient> Login(IWebHost server, string email, string password)
    {
        var client = Client(server); using var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.True(response.Headers.CacheControl!.NoStore); var json = await Read(response);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.GetProperty("accessToken").GetString()); return client;
    }
    private static async Task<JsonElement> Read(HttpResponseMessage response)
    {
        // On failure show status only, never a body that might contain credential material.
        Assert.True(response.IsSuccessStatusCode, "Unexpected HTTP status " + (int)response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); return json.RootElement.Clone();
    }
    private static async Task Tick<T>(IWebHost server) where T : class
    {
        var worker = ActivatorUtilities.CreateInstance<T>(server.Services);
        try { var method = typeof(T).GetMethod("TryProcessNextJobAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15)); Assert.True(await (Task<bool>)method.Invoke(worker, new object[] { deadline.Token })!); }
        finally { (worker as IDisposable)?.Dispose(); }
    }
    private static MultipartFormDataContent Multipart(byte[] bytes, string field = "file")
    {
        var body = new MultipartFormDataContent(); var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.wordprocessingml.document");
        body.Add(content, field, "synthetic.docx"); return body;
    }
    private static byte[] Docx()
    {
        using var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, true))
        { var main = doc.AddMainDocumentPart(); main.Document = new Document(new Body(new Paragraph(new Run(new Text("Synthetic candidate has C# and PostgreSQL experience. No personal information."))))); }
        return stream.ToArray();
    }
    private sealed class SyntheticAi : IAIService
    {
        public int JdCalls; public int ProfileCalls;
        public Task<ExtractedJobRequirementsResult> ExtractJobRequirementsAsync(string text, CancellationToken ct)
        { JdCalls++; return Task.FromResult(new ExtractedJobRequirementsResult(new[] { new ExtractedJobRequirementDto("Skills", "C#", false), new ExtractedJobRequirementDto("Skills", "PostgreSQL", false) })); }
        public Task<ExtractedCandidateProfileResult> ExtractCandidateProfileAsync(string text, CancellationToken ct)
        { ProfileCalls++; return Task.FromResult(new ExtractedCandidateProfileResult("Synthetic candidate", "synthetic@example.invalid", null, Array.Empty<CandidateEducation>(), Array.Empty<CandidateExperience>(), new[] { "C#", "PostgreSQL" })); }
        public Task<CopilotAnalysisResult> GenerateCopilotResponseAsync(CopilotPromptContext context, string? question, CancellationToken ct = default) => throw new InvalidOperationException("Copilot not authorized in golden path");
    }
    private sealed class SyntheticEmbeddings : IEmbeddingService
    {
        public int Calls;
        public Task<ReadOnlyMemory<float>> GenerateEmbeddingAsync(string text, CancellationToken ct)
        { Calls++; var vector = new float[768]; vector[0] = 1; return Task.FromResult<ReadOnlyMemory<float>>(vector); }
    }
    private sealed class DenyExternalHttp : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => throw new InvalidOperationException("External provider HTTP is forbidden in isolated golden path"); }
}
