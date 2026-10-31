using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;
using CVFlow.Application.Jobs;
using CVFlow.Application.Jobs.Models;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Moq;
using Xunit;

namespace CVFlow.Application.Tests.Auth;

public class JobOperationsAuthorizationTests
{
    private static readonly Guid Actor = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Foreign = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Id = Guid.Parse("10000000-0000-0000-0000-000000000001");

    public static IEnumerable<object[]> AccessCases()
    {
        foreach (var operation in new[] { "Get", "Put", "Patch" })
        foreach (var role in new[] { "Recruiter", "Admin" })
        foreach (var resource in new[] { "Owned", "Foreign", "Legacy", "Missing" })
            yield return new object[] { operation, role, resource };
    }

    [Theory]
    [MemberData(nameof(AccessCases))]
    public async Task Access_precedes_full_read_and_preserves_owner(string operation, string role, string resource)
    {
        Guid? owner = resource == "Legacy" ? null : resource == "Foreign" ? Foreign : Actor;
        var job = new Job(Id, "Original") { CreatedBy = owner };
        var calls = new List<string>();
        var repo = new Mock<IJobRepository>(MockBehavior.Strict);
        var metadata = new Mock<IJobAccessMetadataReader>(MockBehavior.Strict);
        metadata.Setup(m => m.GetJobAsync(Id, It.IsAny<CancellationToken>()))
            .Callback(() => calls.Add("metadata"))
            .ReturnsAsync(resource == "Missing" ? null : new JobAccessMetadata(Id, owner));
        var allowed = resource != "Missing" && (role == "Admin" || resource == "Owned");
        if (allowed)
        {
            repo.Setup(r => r.GetByIdAsync(Id, It.IsAny<CancellationToken>()))
                .Callback(() => calls.Add("read")).ReturnsAsync(job);
            if (operation != "Get")
                repo.Setup(r => r.UpdateAsync(job, It.IsAny<CancellationToken>()))
                    .Callback(() => calls.Add("save")).Returns(Task.CompletedTask);
        }
        var sut = new JobService(repo.Object, new JobAccessAuthorizer(User(role), metadata.Object));
        if (allowed)
        {
            Assert.NotNull(await Invoke(sut, operation));
            Assert.Equal(operation == "Get" ? new[] { "metadata", "read" } : new[] { "metadata", "read", "save" }, calls);
            Assert.Equal(owner, job.CreatedBy);
            Assert.Equal(operation == "Put" ? "Updated" : "Original", job.Title);
        }
        else
        {
            var error = await Assert.ThrowsAsync<RecruitmentAccessException>(() => Invoke(sut, operation));
            Assert.Equal(RecruitmentAccessFailure.ResourceNotFound, error.Failure);
            Assert.Equal(new[] { "metadata" }, calls);
            repo.VerifyNoOtherCalls();
            Assert.Equal("Original", job.Title);
            Assert.Equal(JobStatus.Draft, job.Status);
            Assert.Equal(owner, job.CreatedBy);
        }
        // Patch requests Draft, already the current state: denied callers cannot obtain no-op success.
    }

    [Theory]
    [InlineData("Recruiter")]
    [InlineData("Admin")]
    public async Task Creation_stamps_trusted_actor(string role)
    {
        Job? added = null;
        var repo = new Mock<IJobRepository>(MockBehavior.Strict);
        repo.Setup(r => r.AddAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>()))
            .Callback<Job, CancellationToken>((j, _) => added = j).Returns(Task.CompletedTask);
        var metadata = new Mock<IJobAccessMetadataReader>(MockBehavior.Strict);
        var service = new JobService(repo.Object, new JobAccessAuthorizer(User(role), metadata.Object));
        var result = await service.CreateJobAsync(new CreateJobInput("Synthetic", null, null));
        Assert.NotNull(added);
        Assert.Equal(Actor, added.CreatedBy);
        Assert.Equal(added.Id, result.Id);
        metadata.VerifyNoOtherCalls();
        repo.Verify(r => r.AddAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.DoesNotContain(typeof(CreateJobInput).GetProperties(), p => p.Name == "CreatedBy");
    }

    [Theory]
    [InlineData("Create", "Invalid")]
    [InlineData("Get", "Invalid")]
    [InlineData("Put", "Invalid")]
    [InlineData("Patch", "Invalid")]
    [InlineData("Create", "Candidate")]
    [InlineData("Get", "Candidate")]
    [InlineData("Put", "Candidate")]
    [InlineData("Patch", "Candidate")]
    public async Task Actor_denial_has_no_metadata_or_repository_effect(string operation, string role)
    {
        var repo = new Mock<IJobRepository>(MockBehavior.Strict);
        var metadata = new Mock<IJobAccessMetadataReader>(MockBehavior.Strict);
        var user = User(role);
        var service = new JobService(repo.Object, new JobAccessAuthorizer(user, metadata.Object));
        var error = await Assert.ThrowsAsync<RecruitmentAccessException>(() => Invoke(service, operation));
        Assert.Equal(role == "Invalid" ? RecruitmentAccessFailure.Unauthenticated : RecruitmentAccessFailure.UnsupportedRole, error.Failure);
        repo.VerifyNoOtherCalls();
        metadata.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("Get")]
    [InlineData("Put")]
    [InlineData("Patch")]
    public async Task Disappeared_after_metadata_uses_same_not_found_failure(string operation)
    {
        var repo = new Mock<IJobRepository>(MockBehavior.Strict);
        repo.Setup(r => r.GetByIdAsync(Id, It.IsAny<CancellationToken>())).ReturnsAsync((Job?)null);
        var metadata = new Mock<IJobAccessMetadataReader>(MockBehavior.Strict);
        metadata.Setup(m => m.GetJobAsync(Id, It.IsAny<CancellationToken>())).ReturnsAsync(new JobAccessMetadata(Id, Actor));
        var service = new JobService(repo.Object, new JobAccessAuthorizer(User("Recruiter"), metadata.Object));
        var error = await Assert.ThrowsAsync<RecruitmentAccessException>(() => Invoke(service, operation));
        Assert.Equal(RecruitmentAccessFailure.ResourceNotFound, error.Failure);
        repo.Verify(r => r.UpdateAsync(It.IsAny<Job>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static ICurrentUser User(string role)
    {
        var user = new Mock<ICurrentUser>();
        user.SetupGet(u => u.IsAuthenticated).Returns(true);
        user.SetupGet(u => u.UserId).Returns(role == "Invalid" ? Guid.Empty : Actor);
        user.Setup(u => u.IsInRole(It.IsAny<string>())).Returns((string value) => value == role);
        return user.Object;
    }

    private static Task<JobResult?> Invoke(JobService service, string operation) => operation switch
    {
        "Get" => service.GetJobAsync(Id),
        "Put" => service.UpdateJobAsync(Id, new UpdateJobInput("Updated", null, null)),
        "Patch" => service.ChangeJobStatusAsync(Id, JobStatus.Draft),
        _ => Create(service)
    };

    private static async Task<JobResult?> Create(JobService service) =>
        await service.CreateJobAsync(new CreateJobInput("Synthetic", null, null));
}
