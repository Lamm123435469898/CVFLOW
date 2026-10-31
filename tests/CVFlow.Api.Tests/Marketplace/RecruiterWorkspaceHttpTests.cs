using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using CVFlow.Api.Auth;
using CVFlow.Api.Controllers;
using CVFlow.Application.Auth;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Jobs;
using CVFlow.Application.Marketplace;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Queries;
using CVFlow.Domain.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Marketplace;

// Actual HTTP/JWT/MVC/authorizer/query chain; InMemory rows, no Program/secret store/DB/socket.
public class RecruiterWorkspaceHttpTests
{
    [Theory]
    [InlineData("Candidate", false, "resumes/page", 403)]
    [InlineData("Guest", false, "resumes/page", 401)]
    [InlineData("Recruiter", true, "resumes/page", 404)]
    [InlineData("Candidate", false, "screening-runs", 403)]
    [InlineData("Guest", false, "screening-runs", 401)]
    [InlineData("Recruiter", true, "screening-runs", 404)]
    public async Task PagedWorkspace_DeniesBeforePostgresSpecificQuery(string role, bool other, string resource, int expected)
    {
        using var server = await Server(Files()); using var client = Client(server, role, other ? Other : Owner);
        Assert.Equal(expected, (int)(await client.GetAsync($"/api/jobs/{JobId}/{resource}?page=2")).StatusCode);
    }

    [Theory]
    [InlineData("checks/page")]
    [InlineData("applications/page")]
    public async Task CandidatePages_UseJwtIdentityAndClampPage_WithoutPrivateStorageFields(string resource)
    {
        using var server = await Server(Files()); using var client = Client(server, "Candidate", Owner);
        var store = Mock.Get(server.Services.GetRequiredService<IMarketplaceStore>());
        store.Setup(x => x.ChecksPageAsync(Owner, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PrivateCheckRecordsPage(Array.Empty<PrivateCvCheck>(), 1, false));
        store.Setup(x => x.ApplicationsPageAsync(Owner, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApplicationPage(Array.Empty<ApplicationView>(), 1, false));
        var response = await client.GetAsync("/api/candidate/" + resource + "?page=-5&userId=" + Other);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1, json.RootElement.GetProperty("page").GetInt32());
        Assert.Empty(json.RootElement.GetProperty("items").EnumerateArray());
        if (resource.StartsWith("checks")) store.Verify(x => x.ChecksPageAsync(Owner, 1, It.IsAny<CancellationToken>()), Times.Once);
        else store.Verify(x => x.ApplicationsPageAsync(Owner, 1, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("synthetic@example.invalid", "synthetic-fixture-password", 202)]
    [InlineData("not-an-email", "synthetic-fixture-password", 400)]
    [InlineData("synthetic@example.invalid", "short", 400)]
    public async Task CandidateRegistration_UsesActualMvcRecordValidation(string email, string password, int expected)
    {
        using var server = await Server(Files()); using var client = Client(server, "Guest", Owner);
        var response = await client.PostAsJsonAsync("/api/auth/register-candidate", new { email, password });
        Assert.Equal(expected, (int)response.StatusCode);
        var store = Mock.Get(server.Services.GetRequiredService<IMarketplaceStore>());
        store.Verify(x => x.RegisterCandidateAsync(It.Is<User>(u => u.Role == CVFlow.Domain.Enums.UserRole.Candidate),
            It.IsAny<CancellationToken>()), expected == 202 ? Times.Once() : Times.Never());
    }
    private static readonly Guid Owner = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Other = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid JobId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid OtherJobId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid ResumeId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private const string Key = "synthetic-only-jwt-signing-material-for-offline-http-tests-2026";

    [Theory]
    [InlineData("Guest", false, 401)]
    [InlineData("Candidate", false, 403)]
    [InlineData("Recruiter", true, 404)]
    [InlineData("Recruiter", false, 200)]
    [InlineData("Admin", true, 200)]
    public async Task Download_EnforcesJwtRoleAndCreatorBeforeFileRead(string role, bool other, int expected)
    {
        var files = Files();
        using var server = await Server(files);
        using var client = Client(server, role, other ? Other : Owner);
        using var response = await client.GetAsync($"/api/jobs/{JobId}/resumes/{ResumeId}/file");
        Assert.Equal(expected, (int)response.StatusCode);
        files.Verify(x => x.OpenReadAsync("owned-synthetic.pdf", It.IsAny<CancellationToken>()), expected == 200 ? Times.Once() : Times.Never());
        if (expected == 200)
        {
            Assert.Equal("%PDF-synthetic-only", await response.Content.ReadAsStringAsync());
            Assert.Equal("application/pdf", response.Content.Headers.ContentType!.MediaType);
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition!.DispositionType);
            Assert.True(response.Headers.CacheControl!.NoStore);
            Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
        }
    }

    [Fact] public async Task CrossJobResumeSubstitution_Returns404WithoutOpeningFile()
    {
        var files = Files(); using var server = await Server(files); using var client = Client(server, "Admin", Other);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/jobs/{OtherJobId}/resumes/{ResumeId}/file")).StatusCode);
        files.Verify(x => x.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never());
    }

    [Theory]
    [InlineData("Recruiter", false, 1)]
    [InlineData("Recruiter", true, 1)]
    [InlineData("Admin", true, 3)]
    public async Task PrivateJobList_IsServerFiltered_AndDoesNotExposeStorage(string role, bool other, int count)
    {
        using var server = await Server(Files()); using var client = Client(server, role, other ? Other : Owner);
        var response = await client.GetAsync("/api/jobs?page=1"); response.EnsureSuccessStatusCode();
        var text = await response.Content.ReadAsStringAsync(); using var json = JsonDocument.Parse(text);
        var items = json.RootElement.GetProperty("items"); Assert.Equal(count, items.GetArrayLength());
        Assert.DoesNotContain("storage", text, StringComparison.OrdinalIgnoreCase);
        if (role == "Recruiter") Assert.Equal(other ? OtherJobId : JobId, items[0].GetProperty("id").GetGuid());
    }

    [Fact] public async Task ResumeList_IsJobScopedAndOmitsParsedTextHashAndStorageKey()
    {
        using var server = await Server(Files()); using var client = Client(server, "Recruiter", Owner);
        var response = await client.GetAsync($"/api/jobs/{JobId}/resumes"); response.EnsureSuccessStatusCode();
        var text = await response.Content.ReadAsStringAsync(); using var json = JsonDocument.Parse(text);
        Assert.Equal(ResumeId, json.RootElement[0].GetProperty("id").GetGuid());
        Assert.DoesNotContain("owned-synthetic", text); Assert.DoesNotContain("synthetic-parsed-personal-data", text);
        Assert.DoesNotContain("synthetic-hash", text);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/jobs/{OtherJobId}/resumes")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/jobs/{OtherJobId}/processing")).StatusCode);
    }

    [Fact] public async Task MissingStoredFile_Returns404WithoutPhysicalPathDisclosure()
    {
        var files = Files(); files.Setup(x => x.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new FileNotFoundException("synthetic-private-path"));
        using var server = await Server(files); using var client = Client(server, "Recruiter", Owner);
        var response = await client.GetAsync($"/api/jobs/{JobId}/resumes/{ResumeId}/file");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("synthetic-private-path", await response.Content.ReadAsStringAsync());
    }

    private static Mock<IFileStorage> Files()
    {
        var files = new Mock<IFileStorage>(MockBehavior.Strict);
        files.Setup(x => x.OpenReadAsync("owned-synthetic.pdf", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream(Encoding.UTF8.GetBytes("%PDF-synthetic-only")));
        return files;
    }

    private static async Task<TestServer> Server(Mock<IFileStorage> files)
    {
        var database = Guid.NewGuid().ToString();
        var server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddLogging(); services.AddHttpContextAccessor();
            services.AddControllers(o => o.Filters.Add<RecruitmentAccessExceptionFilter>()).AddApplicationPart(typeof(RecruiterWorkspaceController).Assembly);
            services.AddScoped<CVFlowDbContext>(_ => new WorkspaceContext(
                new DbContextOptionsBuilder<CVFlowDbContext>().UseInMemoryDatabase(database).Options));
            services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
            services.AddScoped<IJobAccessMetadataReader, JobAccessMetadataReader>();
            services.AddScoped<IJobAccessAuthorizer, JobAccessAuthorizer>();
            services.AddScoped<IRecruiterWorkspaceStore, RecruiterWorkspaceStore>(); services.AddScoped<RecruiterWorkspaceService>();
            services.AddSingleton(files.Object);
            services.AddSingleton(new MarketplaceOptions { Enabled = true });
            services.AddScoped<MarketplaceService>(); services.AddScoped<MarketplaceErrorFilter>();
            var marketplace = new Mock<IMarketplaceStore>();
            marketplace.Setup(x => x.RegisterCandidateAsync(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
            services.AddSingleton(marketplace.Object); services.AddSingleton(Mock.Of<IPrivateCvEvaluator>());
            var hasher = new Mock<IPasswordHasher>(); hasher.Setup(x => x.HashPassword(It.IsAny<string>())).Returns("synthetic-unused-hash");
            services.AddSingleton(hasher.Object);
            services.AddRateLimiter(o => o.AddFixedWindowLimiter("marketplace", options =>
                { options.PermitLimit = 100; options.Window = TimeSpan.FromMinutes(1); }));
            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o => o.TokenValidationParameters = new()
            { ValidateIssuer = false, ValidateAudience = false, ValidateLifetime = true, ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), ClockSkew = TimeSpan.Zero });
            services.AddAuthorization();
        }).Configure(app => { app.UseRouting(); app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter(); app.UseEndpoints(e => e.MapControllers()); }));
        using var scope = server.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<CVFlowDbContext>();
        db.Jobs.AddRange(new Job(JobId, "Owned") { CreatedBy = Owner }, new Job(OtherJobId, "Other") { CreatedBy = Other }, new Job(Guid.NewGuid(), "Legacy"));
        db.Resumes.Add(new Resume(ResumeId, JobId, null, "synthetic.pdf", "owned-synthetic.pdf", "synthetic-hash") { ParsedText = "synthetic-parsed-personal-data" });
        await db.SaveChangesAsync(); return server;
    }

    private static HttpClient Client(TestServer server, string role, Guid actor)
    {
        var client = server.CreateClient();
        if (role != "Guest")
        {
            var jwt = new JwtSecurityToken(claims: new[] { new Claim("sub", actor.ToString()), new Claim(ClaimTypes.Role, role) },
                expires: DateTime.UtcNow.AddMinutes(2), signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(jwt));
        }
        return client;
    }

    // Retain production mappings for queried tables; unrelated jsonb/vector entities cannot use InMemory.
    private sealed class WorkspaceContext(DbContextOptions<CVFlowDbContext> options) : CVFlowDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder model)
        {
            foreach (var entity in model.Model.GetEntityTypes().ToArray())
                if (entity.ClrType != typeof(Job) && entity.ClrType != typeof(Resume)
                    && entity.ClrType != typeof(ScreeningRun) && entity.ClrType != typeof(Interview))
                    model.Ignore(entity.ClrType);
            model.ApplyConfiguration(new CVFlow.Infrastructure.Persistence.Configurations.JobConfiguration());
            model.ApplyConfiguration(new CVFlow.Infrastructure.Persistence.Configurations.ResumeConfiguration());
        }
    }
}
