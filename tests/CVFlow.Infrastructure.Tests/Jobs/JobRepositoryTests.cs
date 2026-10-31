using System;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Domain.Entities;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Jobs;
using CVFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Jobs;

/// <summary>
/// Job repository integration tests.
/// Runs sequentially with other PostgreSQL integration tests via [Collection].
/// Each test gets a clean database state via IAsyncLifetime.InitializeAsync().
/// </summary>
[Collection("PostgreSQL Integration")]
public class JobRepositoryTests : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        // Reset all application data before each test.
        await Persistence.PostgreSqlTestDatabase.ResetAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private CVFlowDbContext CreateContext()
    {
        // Reuse the single shared NpgsqlDataSource — prevents ManyServiceProvidersCreatedWarning
        var options = new DbContextOptionsBuilder<CVFlowDbContext>()
            .UseNpgsql(Persistence.TestConnectionHelper.SharedDataSource, o => o.UseVector())
            .Options;

        return new CVFlowDbContext(options);
    }

    [Fact]
    public async Task AddAsync_ValidJob_PersistsToDatabase()
    {
        using var context = CreateContext();
        var repo = new JobRepository(context);

        var job = new Job(Guid.NewGuid(), "Data Scientist");

        await repo.AddAsync(job, CancellationToken.None);
        await context.SaveChangesAsync();

        using var readContext = CreateContext();
        var savedJob = await readContext.Jobs.FindAsync(job.Id);

        Assert.NotNull(savedJob);
        Assert.Equal("Data Scientist", savedJob.Title);
    }

    [Fact]
    public async Task GetByIdAsync_ExistingJob_ReturnsJob()
    {
        using var context = CreateContext();
        var repo = new JobRepository(context);

        var job = new Job(Guid.NewGuid(), "Frontend Engineer");
        context.Jobs.Add(job);
        await context.SaveChangesAsync();

        var retrievedJob = await repo.GetByIdAsync(job.Id, CancellationToken.None);

        Assert.NotNull(retrievedJob);
        Assert.Equal(job.Id, retrievedJob.Id);
        Assert.Equal("Frontend Engineer", retrievedJob.Title);
    }

    [Fact]
    public async Task UpdateAsync_ExistingJob_UpdatesJob()
    {
        using var context = CreateContext();
        var repo = new JobRepository(context);

        var job = new Job(Guid.NewGuid(), "Backend Engineer");
        context.Jobs.Add(job);
        await context.SaveChangesAsync();

        job.Title = "Senior Backend Engineer";

        await repo.UpdateAsync(job, CancellationToken.None);
        await context.SaveChangesAsync();

        using var readContext = CreateContext();
        var updatedJob = await readContext.Jobs.FindAsync(job.Id);

        Assert.NotNull(updatedJob);
        Assert.Equal("Senior Backend Engineer", updatedJob.Title);
    }
}
