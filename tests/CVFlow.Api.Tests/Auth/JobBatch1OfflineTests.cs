using System.Text.Json;
using CVFlow.Api.Auth;
using CVFlow.Api.Controllers;
using CVFlow.Api.Models;
using CVFlow.Application.Auth;
using CVFlow.Application.Jobs;
using CVFlow.Domain.Entities;
using CVFlow.Infrastructure;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Queries;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Auth;

// Direct components only: no WebApplicationFactory, Program, configuration files,
// worker startup, sockets or PostgreSQL fixture. InMemory writes are synthetic only.
public class JobBatch1OfflineTests
{
    private static readonly Guid Actor = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Other = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task Production_reader_preserves_missing_null_and_parent_relationships()
    {
        using var db = MemoryContext();
        var legacy = new Job(Guid.NewGuid(), "Legacy");
        var owned = new Job(Guid.NewGuid(), "Owned") { CreatedBy = Actor };
        var run = new ScreeningRun(Guid.NewGuid(), owned.Id, 1);
        var interview = new Interview(Guid.NewGuid(), Guid.NewGuid(), owned.Id);
        db.AddRange(legacy, owned, run, interview);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var reader = new JobAccessMetadataReader(db);
        Assert.Null(await reader.GetJobAsync(Guid.NewGuid(), default));
        Assert.Equal(new JobAccessMetadata(legacy.Id, null), await reader.GetJobAsync(legacy.Id, default));
        Assert.Equal(new JobAccessMetadata(owned.Id, Actor), await reader.GetJobAsync(owned.Id, default));
        Assert.Equal(new JobParentMetadata(owned.Id), await reader.GetRunJobIdAsync(run.Id, default));
        Assert.Equal(new JobParentMetadata(owned.Id), await reader.GetInterviewJobIdAsync(interview.Id, default));
        Assert.Null(await reader.GetRunJobIdAsync(Guid.NewGuid(), default));
        Assert.Null(await reader.GetInterviewJobIdAsync(Guid.NewGuid(), default));
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Full_update_does_not_persist_replacement_creator()
    {
        using var db = MemoryContext();
        var id = Guid.NewGuid();
        db.Jobs.Add(new Job(id, "Before") { CreatedBy = Actor });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        db.Jobs.Update(new Job(id, "After") { CreatedBy = Other });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var actual = await db.Jobs.SingleAsync(j => j.Id == id);
        Assert.Equal(Actor, actual.CreatedBy);
        Assert.Equal("After", actual.Title);
    }

    [Fact]
    public void Relational_model_maps_nullable_uuid_with_insert_only_creator()
    {
        // Building the provider model opens no connection.
        using var db = new CVFlowDbContext(new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql("Host=localhost;Database=synthetic_unused;Username=synthetic_unused", o => o.UseVector()).Options);
        var entity = db.Model.FindEntityType(typeof(Job))!;
        var property = entity.FindProperty(nameof(Job.CreatedBy))!;
        Assert.True(property.IsNullable);
        Assert.Equal("uuid", property.GetColumnType());
        Assert.Equal("created_by", property.GetColumnName(StoreObjectIdentifier.Table("jobs", null)));
        Assert.Equal(PropertySaveBehavior.Save, property.GetBeforeSaveBehavior());
        Assert.Equal(PropertySaveBehavior.Ignore, property.GetAfterSaveBehavior());
    }

    [Fact]
    public void Production_di_requires_real_reader_and_authorizer()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ICurrentUser>(User("Recruiter"));
        services.AddInfrastructure("Host=localhost;Database=synthetic_unused;Username=synthetic_unused");
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.IsType<JobAccessMetadataReader>(scope.ServiceProvider.GetRequiredService<IJobAccessMetadataReader>());
        Assert.IsType<JobAccessAuthorizer>(scope.ServiceProvider.GetRequiredService<IJobAccessAuthorizer>());
        var sut = ActivatorUtilities.CreateInstance<JobService>(scope.ServiceProvider);
        Assert.NotNull(sut);
    }

    [Theory]
    [InlineData("Get")]
    [InlineData("Put")]
    [InlineData("Patch")]
    public async Task Controller_and_filter_make_foreign_missing_and_legacy_identical(string operation)
    {
        using var db = MemoryContext();
        var foreign = new Job(Guid.NewGuid(), "Protected") { CreatedBy = Other };
        var legacy = new Job(Guid.NewGuid(), "Legacy");
        db.AddRange(foreign, legacy);
        await db.SaveChangesAsync();
        var repo = new Mock<IJobRepository>(MockBehavior.Strict);
        var controller = new JobsController(new JobService(repo.Object,
            new JobAccessAuthorizer(User("Recruiter"), new JobAccessMetadataReader(db))));
        var results = new List<(int?, string)>();
        foreach (var id in new[] { foreign.Id, Guid.NewGuid(), legacy.Id })
        {
            var exception = await Record.ExceptionAsync(() => Invoke(controller, operation, id));
            Assert.NotNull(exception);
            var result = Filter(exception);
            Assert.Equal(404, result.StatusCode);
            results.Add((result.StatusCode, JsonSerializer.Serialize(result.Value)));
        }
        Assert.All(results, r => Assert.Equal(results[0], r));
        Assert.Equal("{\"error\":\"Resource not found.\"}", results[0].Item2);
        repo.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("Invalid", 401)]
    [InlineData("Candidate", 403)]
    public async Task Create_actor_failures_map_to_expected_http_status(string role, int status)
    {
        var repo = new Mock<IJobRepository>(MockBehavior.Strict);
        var metadata = new Mock<IJobAccessMetadataReader>(MockBehavior.Strict);
        var controller = new JobsController(new JobService(repo.Object, new JobAccessAuthorizer(User(role), metadata.Object)));
        var error = await Record.ExceptionAsync(() => controller.Create(new CreateJobRequest { Title = "Synthetic" }, default));
        Assert.NotNull(error);
        Assert.Equal(status, Filter(error).StatusCode);
        repo.VerifyNoOtherCalls();
        metadata.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Json_creator_spoof_cannot_override_trusted_creation()
    {
        var input = JsonSerializer.Deserialize<CreateJobRequest>(
            "{\"Title\":\"Synthetic\",\"CreatedBy\":\"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb\"}")!;
        Job? saved = null;
        var repo = new Mock<IJobRepository>(MockBehavior.Strict);
        repo.Setup(r => r.AddAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>()))
            .Callback<Job, CancellationToken>((job, _) => saved = job).Returns(Task.CompletedTask);
        var controller = new JobsController(new JobService(repo.Object,
            new JobAccessAuthorizer(User("Recruiter"), Mock.Of<IJobAccessMetadataReader>())));
        var response = await controller.Create(input, default);
        Assert.IsType<CreatedAtActionResult>(response.Result);
        Assert.NotNull(saved);
        Assert.Equal(Actor, saved.CreatedBy);
        Assert.DoesNotContain(typeof(JobResponse).GetProperties(), p => p.Name == "CreatedBy");
    }

    private static CVFlowDbContext MemoryContext() => new OwnershipTestContext(new DbContextOptionsBuilder<CVFlowDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    // Scope the synthetic provider to the reader's three entity types. Candidate
    // JSON/vector mappings require PostgreSQL; the production Job mapping is retained.
    private sealed class OwnershipTestContext(DbContextOptions<CVFlowDbContext> options) : CVFlowDbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var entity in modelBuilder.Model.GetEntityTypes().ToArray())
                if (entity.ClrType != typeof(Job) && entity.ClrType != typeof(ScreeningRun) && entity.ClrType != typeof(Interview))
                    modelBuilder.Ignore(entity.ClrType);
            modelBuilder.ApplyConfiguration(new CVFlow.Infrastructure.Persistence.Configurations.JobConfiguration());
        }
    }

    private static ICurrentUser User(string role)
    {
        var user = new Mock<ICurrentUser>();
        user.SetupGet(u => u.IsAuthenticated).Returns(true);
        user.SetupGet(u => u.UserId).Returns(role == "Invalid" ? Guid.Empty : Actor);
        user.Setup(u => u.IsInRole(It.IsAny<string>())).Returns((string r) => r == role);
        return user.Object;
    }

    private static JsonResult Filter(Exception error)
    {
        var action = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
        var context = new ExceptionContext(action, new List<IFilterMetadata>()) { Exception = error };
        new RecruitmentAccessExceptionFilter().OnException(context);
        Assert.True(context.ExceptionHandled);
        return Assert.IsType<JsonResult>(context.Result);
    }

    private static async Task Invoke(JobsController controller, string operation, Guid id)
    {
        if (operation == "Get") await controller.Get(id, default);
        else if (operation == "Put") await controller.Update(id, new UpdateJobRequest { Title = "Changed" }, default);
        else await controller.ChangeStatus(id, new ChangeJobStatusRequest { Status = "Draft" }, default);
    }
}
