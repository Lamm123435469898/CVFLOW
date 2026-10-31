using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using CVFlow.Application.Jobs;
using CVFlow.Api.Models;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Domain.Enums;
using CVFlow.Domain.Entities;

namespace CVFlow.Api.Tests.Controllers;

public class JobsControllerTests : IClassFixture<SafeWebApplicationFactory>
{
    private readonly HttpClient _client;
    private readonly FakeJobRepository _repository;
    private readonly FakeAIProcessingJobRepository _aiRepository;
    private readonly Guid _actorId = Guid.NewGuid();

    public JobsControllerTests(SafeWebApplicationFactory factory)
    {
        _repository = new FakeJobRepository();
        _aiRepository = new FakeAIProcessingJobRepository();

        var customizedFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=localhost;Database=dummy");
            // JWT settings required so the app starts without throwing on missing secret
            builder.UseSetting("JwtSettings:Secret", "test-only-fake-secret-not-for-production-use-min-32bytes");
            builder.UseSetting("JwtSettings:Issuer", "CVFlow");
            builder.UseSetting("JwtSettings:Audience", "CVFlow");
            builder.UseSetting("JwtSettings:ExpirationMinutes", "60");

            builder.ConfigureServices(services =>
            {
                // Override the real repositories with fakes for HTTP tests
                services.AddScoped<IJobRepository>(sp => _repository);
                services.AddScoped<CVFlow.Application.Auth.IJobAccessMetadataReader>(sp => new MetadataReader(_repository));
                services.AddScoped<CVFlow.Application.Interfaces.IAIProcessingJobRepository>(sp => _aiRepository);
                
                // Add TestAuthHandler
                services.AddAuthentication(TestAuthHandler.SchemeName)
                    .AddScheme<TestAuthHandlerOptions, TestAuthHandler>(TestAuthHandler.SchemeName, options => 
                    {
                        options.UserId = _actorId;
                        options.Role = "Recruiter";
                    });
            });
        });

        _client = customizedFactory.CreateClient();
        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(TestAuthHandler.SchemeName);
    }

    [Fact]
    public async Task CreateJob_ValidRequest_Returns201CreatedAndJobResponse()
    {
        var request = new CreateJobRequest { Title = "Software Engineer", Department = "Tech", Description = "Desc" };
        var response = await _client.PostAsJsonAsync("/api/jobs", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var content = await response.Content.ReadFromJsonAsync<JobResponse>();
        Assert.NotNull(content);
        Assert.NotEqual(Guid.Empty, content.Id);
        Assert.Equal("Software Engineer", content.Title);
        Assert.Equal("Draft", content.Status);
        
        Assert.NotNull(response.Headers.Location);
    }

    [Fact]
    public async Task CreateJob_InvalidRequest_Returns400BadRequest()
    {
        // Missing Title
        var request = new { Department = "Tech", Description = "Desc" };
        var response = await _client.PostAsJsonAsync("/api/jobs", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetJob_Existing_Returns200OK()
    {
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Tester") { CreatedBy = _actorId };
        await _repository.AddAsync(job, default);

        var response = await _client.GetAsync($"/api/jobs/{jobId}");
        
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadFromJsonAsync<JobResponse>();
        Assert.NotNull(content);
        Assert.Equal("Tester", content.Title);
    }

    [Fact]
    public async Task GetJob_Missing_Returns404NotFound()
    {
        var response = await _client.GetAsync($"/api/jobs/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateJob_Existing_Returns200OK()
    {
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Old Title") { CreatedBy = _actorId };
        await _repository.AddAsync(job, default);

        var request = new UpdateJobRequest { Title = "New Title", Department = "HR", Description = "Desc" };
        var response = await _client.PutAsJsonAsync($"/api/jobs/{jobId}", request);
        
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadFromJsonAsync<JobResponse>();
        Assert.NotNull(content);
        Assert.Equal("New Title", content.Title);
    }

    [Fact]
    public async Task UpdateJob_Missing_Returns404NotFound()
    {
        var request = new UpdateJobRequest { Title = "Title" };
        var response = await _client.PutAsJsonAsync($"/api/jobs/{Guid.NewGuid()}", request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_ValidStatus_Returns200OK()
    {
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Tester") { Status = JobStatus.Draft, CreatedBy = _actorId };
        await _repository.AddAsync(job, default);

        var request = new ChangeJobStatusRequest { Status = "Published" };
        var response = await _client.PatchAsJsonAsync($"/api/jobs/{jobId}/status", request);
        
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadFromJsonAsync<JobResponse>();
        Assert.NotNull(content);
        Assert.Equal("Published", content.Status);
    }

    [Fact]
    public async Task ChangeStatus_InvalidStatusString_Returns400BadRequest()
    {
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Tester") { CreatedBy = _actorId };
        await _repository.AddAsync(job, default);

        var request = new ChangeJobStatusRequest { Status = "InvalidStatus" };
        var response = await _client.PatchAsJsonAsync($"/api/jobs/{jobId}/status", request);
        
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_EmptyStatus_Returns400BadRequest()
    {
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Tester") { CreatedBy = _actorId };
        await _repository.AddAsync(job, default);

        var request = new ChangeJobStatusRequest { Status = "" };
        var response = await _client.PatchAsJsonAsync($"/api/jobs/{jobId}/status", request);
        
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_NumericStringStatus_Returns400BadRequest()
    {
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Tester") { CreatedBy = _actorId };
        await _repository.AddAsync(job, default);

        var request = new ChangeJobStatusRequest { Status = "1" };
        var response = await _client.PatchAsJsonAsync($"/api/jobs/{jobId}/status", request);
        
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_NumericJsonToken_Returns400BadRequest()
    {
        var jobId = Guid.NewGuid();
        var job = new Job(jobId, "Tester") { CreatedBy = _actorId };
        await _repository.AddAsync(job, default);

        // Intentionally sending numeric JSON token
        var requestBody = new { Status = 1 };
        var response = await _client.PatchAsJsonAsync($"/api/jobs/{jobId}/status", requestBody);
        
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ChangeStatus_MissingJob_Returns404NotFound()
    {
        var request = new ChangeJobStatusRequest { Status = "Published" };
        var response = await _client.PatchAsJsonAsync($"/api/jobs/{Guid.NewGuid()}/status", request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
    private sealed class MetadataReader(FakeJobRepository repository) : CVFlow.Application.Auth.IJobAccessMetadataReader
    {
        public async Task<CVFlow.Application.Auth.JobAccessMetadata?> GetJobAsync(Guid id, System.Threading.CancellationToken ct)
        {
            var job = await repository.GetByIdAsync(id, ct);
            return job == null ? null : new(job.Id, job.CreatedBy);
        }
        public Task<CVFlow.Application.Auth.JobParentMetadata?> GetRunJobIdAsync(Guid id, System.Threading.CancellationToken ct) => throw new NotSupportedException();
        public Task<CVFlow.Application.Auth.JobParentMetadata?> GetInterviewJobIdAsync(Guid id, System.Threading.CancellationToken ct) => throw new NotSupportedException();
    }
}
