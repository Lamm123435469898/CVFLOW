using System.Text.Json;
using CVFlow.Api.Controllers;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Application.Marketplace;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Infrastructure.Marketplace;
using CVFlow.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CVFlow.Api.Tests.Marketplace;

public sealed class MarketplaceDataTests
{
    private TestCVFlowDbContext Context() => new(new DbContextOptionsBuilder<CVFlowDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static JobPublication Publication(Job j, bool visible = true)
    {
        var snapshot = new PublicJob(j.Id, j.Title, "Public department", "Public description", 1, 1,
            DateTimeOffset.UtcNow, Array.Empty<PublicRequirement>());
        return new() { Id = Guid.NewGuid(), JobId = j.Id, IsPublic = visible, Revision = 1,
            PublishedAt = snapshot.PublishedAt, SnapshotJson = JsonSerializer.Serialize(snapshot) };
    }
    [Fact] public async Task PublicCatalog_ExcludesUnpublishedDraftClosedAndInternalOnlyJobs()
    {
        using var db = Context();
        var visible = new Job(Guid.NewGuid(), "Visible") { Status = JobStatus.Published, CreatedBy = Guid.NewGuid() };
        var privateJob = new Job(Guid.NewGuid(), "Private") { Status = JobStatus.Published };
        var closed = new Job(Guid.NewGuid(), "Closed") { Status = JobStatus.Closed };
        var draft = new Job(Guid.NewGuid(), "Draft");
        var internalOnly = new Job(Guid.NewGuid(), "Internal") { Status = JobStatus.Published };
        db.AddRange(visible, privateJob, closed, draft, internalOnly);
        db.AddRange(Publication(visible), Publication(privateJob, false), Publication(closed), Publication(draft));
        await db.SaveChangesAsync();
        var store = new MarketplaceStore(db);
        Assert.Equal(visible.Id, Assert.Single((await store.ListAsync(null, 1, default)).Items).Id);
        Assert.Null(await store.PublicJobAsync(privateJob.Id, default));
        Assert.Null(await store.PublicJobAsync(closed.Id, default));
        Assert.Null(await store.PublicJobAsync(draft.Id, default));
        Assert.Null(await store.PublicJobAsync(internalOnly.Id, default));
    }
    [Fact] public async Task PublicCatalog_IsPagedAndSearchesOnlyPublishedSnapshots()
    {
        using var db = Context();
        for (var i = 0; i < 25; i++)
        {
            var j = new Job(Guid.NewGuid(), "Public Job " + i) { Status = JobStatus.Published };
            db.AddRange(j, Publication(j));
        }
        await db.SaveChangesAsync();
        var store = new MarketplaceStore(db);
        var first = await store.ListAsync(null, 1, default);
        var second = await store.ListAsync(null, 2, default);
        Assert.Equal(20, first.Items.Count); Assert.True(first.HasMore);
        Assert.Equal(5, second.Items.Count); Assert.False(second.HasMore);
        Assert.Empty(first.Items.Select(j => j.Id).Intersect(second.Items.Select(j => j.Id)));
        Assert.Empty((await store.ListAsync("not-a-public-keyword", 1, default)).Items);
    }
    [Fact] public async Task PrivateStore_OtherUserCannotFetchOrListCheck()
    {
        using var db = Context();
        var owner = Guid.NewGuid(); var other = Guid.NewGuid();
        var check = new PrivateCvCheck { Id = Guid.NewGuid(), UserId = owner, JobId = Guid.NewGuid(),
            PublicationRevision = 1, FileName = "synthetic.pdf", StorageKey = "not-returned",
            ResultJson = "{}", CreatedAt = DateTimeOffset.UtcNow };
        db.Add(check); await db.SaveChangesAsync();
        var store = new MarketplaceStore(db);
        Assert.Null(await store.CheckAsync(check.Id, other, default));
        Assert.Empty(await store.ChecksAsync(other, default));
        Assert.Equal(check.Id, Assert.Single(await store.ChecksAsync(owner, default)).Id);
    }
    [Theory]
    [InlineData(nameof(MarketplaceController.Check), "Candidate")]
    [InlineData(nameof(MarketplaceController.Checks), "Candidate")]
    [InlineData(nameof(MarketplaceController.Apply), "Candidate")]
    [InlineData(nameof(MarketplaceController.Applications), "Candidate")]
    [InlineData(nameof(MarketplaceController.Publish), "Recruiter,Admin")]
    [InlineData(nameof(MarketplaceController.Unpublish), "Recruiter,Admin")]
    [InlineData(nameof(MarketplaceController.Clone), "Recruiter,Admin")]
    [InlineData(nameof(MarketplaceController.RecruiterApplications), "Recruiter,Admin")]
    public void PrivateEndpointMetadata_UsesExplicitRoleAndNoAnonymousOverride(string method, string role)
    {
        var action = typeof(MarketplaceController).GetMethod(method)!;
        Assert.Equal(role, Assert.Single(action.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>()).Roles);
        Assert.Empty(action.GetCustomAttributes(typeof(AllowAnonymousAttribute), true));
        Assert.Empty(typeof(MarketplaceController).GetCustomAttributes(typeof(AllowAnonymousAttribute), true));
    }
    [Fact] public void CandidateRole_CannotBeSubmittedThroughRegistrationDto()
    {
        Assert.Equal(new[] { "Email", "Password" },
            typeof(CandidateRegistration).GetProperties().Select(p => p.Name).ToArray());
    }
}

