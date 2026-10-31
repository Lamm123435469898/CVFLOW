using System.Text.Json;
using CVFlow.Application.Marketplace;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Marketplace;
using CVFlow.Infrastructure.Persistence;
using CVFlow.Infrastructure.Persistence.Queries;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace CVFlow.Infrastructure.Tests.Persistence;

[Collection("PostgreSQL Integration")]
public class MarketplacePagingIntegrationTests : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        Assert.True(PostgreSqlTestDatabase.IsOwnedVerificationTarget(new NpgsqlConnectionStringBuilder(TestConnectionHelper.GetConnectionString()),
            Environment.GetEnvironmentVariable("CVFLOW_TEST_SESSION")));
        await PostgreSqlTestDatabase.ResetAsync();
    }
    public Task DisposeAsync() => Task.CompletedTask;
    private static CVFlowDbContext Context() => TestConnectionHelper.CreateContext();
    private static Guid Id(int value) => Guid.Parse($"00000000-0000-0000-0000-{value:000000000000}");

    [Fact]
    public async Task ResumePages_ReachBeyondLegacy200_WithoutPrivateColumnsOrOtherJobs()
    {
        var job = Id(1); var other = Id(2);
        await using (var seed = Context())
        {
            seed.Jobs.AddRange(new Job(job, "Synthetic paging"), new Job(other, "Other synthetic")); await seed.SaveChangesAsync();
            seed.Resumes.AddRange(Enumerable.Range(1, 205).Select(i => new Resume(Id(1000 + i), job, null, "synthetic-" + i + ".pdf",
                "private-storage-" + i, i.ToString("x64")) { ParsedText = "private-parsed-sentinel" }));
            seed.Resumes.Add(new Resume(Id(9999), other, null, "other-job-sentinel.pdf", "other-storage", "other-hash"));
            await seed.SaveChangesAsync();
            // Same timestamp deliberately exercises the UUID tie-breaker across page boundaries.
            await seed.Database.ExecuteSqlInterpolatedAsync($"UPDATE public.resumes SET created_at = TIMESTAMPTZ '2026-01-01 00:00:00+00' WHERE job_id={job}");
        }
        var ids = new List<Guid>();
        for (var page = 1; page <= 11; page++)
        {
            await using var read = Context(); var result = await new RecruiterWorkspaceStore(read).ResumePageAsync(job, page, CancellationToken.None);
            Assert.Equal(page, result.Page); Assert.Equal(page < 11, result.HasMore); Assert.Equal(page == 11 ? 5 : 20, result.Items.Count);
            ids.AddRange(result.Items.Select(r => r.Id));
            var json = JsonSerializer.Serialize(result);
            Assert.DoesNotContain("private-storage", json); Assert.DoesNotContain("private-parsed", json); Assert.DoesNotContain("other-job", json);
        }
        Assert.Equal(205, ids.Distinct().Count()); Assert.Equal(Id(1205), ids.First()); Assert.Equal(Id(1001), ids.Last());
        await using var empty = Context(); Assert.Empty((await new RecruiterWorkspaceStore(empty).ResumePageAsync(job, 12, CancellationToken.None)).Items);
    }

    [Fact]
    public async Task RunPages_ReachBeyondLegacy50_AndUseCreationBeforeVersionOrUuid()
    {
        var job = Id(1); var other = Id(2);
        await using (var seed = Context())
        {
            seed.Jobs.AddRange(new Job(job, "Synthetic runs"), new Job(other, "Other runs")); await seed.SaveChangesAsync();
            seed.ScreeningRuns.AddRange(Enumerable.Range(1, 65).Select(i => new ScreeningRun(Id(2000 + i), job, 100)));
            seed.ScreeningRuns.Add(new ScreeningRun(Id(9999), other, 1000));
            // Newest creation has a smaller UUID and version, so old sorting would miss it.
            seed.ScreeningRuns.Add(new ScreeningRun(Id(100), job, 1)); await seed.SaveChangesAsync();
            await seed.Database.ExecuteSqlInterpolatedAsync($"UPDATE public.screening_runs SET created_at=TIMESTAMPTZ '2026-01-01 00:00:00+00' WHERE job_id={job}");
            await seed.Database.ExecuteSqlInterpolatedAsync($"UPDATE public.screening_runs SET created_at=TIMESTAMPTZ '2026-01-02 00:00:00+00' WHERE id={Id(100)}");
        }
        var ids = new List<Guid>();
        for (var page = 1; page <= 4; page++)
        {
            await using var read = Context(); var result = await new RecruiterWorkspaceStore(read).RunPageAsync(job, page, CancellationToken.None);
            Assert.Equal(page < 4, result.HasMore); Assert.Equal(page == 4 ? 6 : 20, result.Items.Count);
            ids.AddRange(result.Items.Select(r => r.Id));
        }
        Assert.Equal(Id(100), ids.First()); Assert.Equal(Id(2001), ids.Last()); Assert.Equal(66, ids.Distinct().Count()); Assert.DoesNotContain(Id(9999), ids);
    }

    [Fact]
    public async Task PrivateChecksAndApplications_ReachBeyond100_AndStayUserScoped()
    {
        var candidate = Id(10); var other = Id(11);
        var timestamp = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        await using (var seed = Context())
        {
            seed.Users.AddRange(new User { Id = candidate, Email = "candidate@example.invalid", PasswordHash = "not-a-credential", Role = UserRole.Candidate },
                new User { Id = other, Email = "other@example.invalid", PasswordHash = "not-a-credential", Role = UserRole.Candidate });
            await seed.SaveChangesAsync();
            seed.Jobs.AddRange(Enumerable.Range(1, 106).Select(i => new Job(Id(3000 + i), "Synthetic history " + i))); await seed.SaveChangesAsync();
            for (var i = 1; i <= 106; i++)
            {
                seed.Resumes.Add(new Resume(Id(4000 + i), Id(3000 + i), null, "synthetic.pdf", "private-storage-" + i, i.ToString("x64")));
                seed.PrivateCvChecks.Add(new PrivateCvCheck { Id = Id(5000 + i), JobId = Id(3000 + i), UserId = i == 106 ? other : candidate,
                    PublicationRevision = 1, FileName = "synthetic.pdf", StorageKey = "private-storage-" + i, FileHash = i.ToString("x64"), ResultJson = "{}", CreatedAt = timestamp });
            }
            await seed.SaveChangesAsync();
            seed.JobApplications.AddRange(Enumerable.Range(1, 106).Select(i => new JobApplication { Id = Id(6000 + i), JobId = Id(3000 + i),
                UserId = i == 106 ? other : candidate, CheckId = Id(5000 + i), ResumeId = Id(4000 + i), PublicationRevision = 1, ConsentedAt = timestamp }));
            await seed.SaveChangesAsync();
        }
        var checks = new List<Guid>(); var applications = new List<Guid>();
        for (var page = 1; page <= 6; page++)
        {
            await using var read = Context(); var store = new MarketplaceStore(read);
            var c = await store.ChecksPageAsync(candidate, page, CancellationToken.None);
            var a = await store.ApplicationsPageAsync(candidate, page, CancellationToken.None);
            Assert.Equal(page < 6, c.HasMore); Assert.Equal(page < 6, a.HasMore);
            Assert.Equal(page == 6 ? 5 : 20, c.Items.Count); Assert.Equal(c.Items.Count, a.Items.Count);
            Assert.All(c.Items, x => Assert.Equal(candidate, x.UserId));
            checks.AddRange(c.Items.Select(x => x.Id)); applications.AddRange(a.Items.Select(x => x.Id));
        }
        Assert.Equal(105, checks.Distinct().Count()); Assert.Equal(Id(5105), checks.First()); Assert.Equal(Id(5001), checks.Last());
        Assert.Equal(105, applications.Distinct().Count()); Assert.DoesNotContain(Id(6106), applications);
        await using var outsider = Context(); var outsiderStore = new MarketplaceStore(outsider);
        Assert.Single((await outsiderStore.ChecksPageAsync(other, 1, CancellationToken.None)).Items);
        Assert.Single((await outsiderStore.ApplicationsPageAsync(other, 1, CancellationToken.None)).Items);
    }
}
