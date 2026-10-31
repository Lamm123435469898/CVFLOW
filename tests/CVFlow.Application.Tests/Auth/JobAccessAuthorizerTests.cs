using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;
using Xunit;

namespace CVFlow.Application.Tests.Auth;

public class JobAccessAuthorizerTests
{
    private static readonly Guid A = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid B = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Alpha = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid Beta = Guid.Parse("10000000-0000-0000-0000-000000000002");
    private static readonly Guid Legacy = Guid.Parse("10000000-0000-0000-0000-000000000003");
    private static readonly Guid Missing = Guid.Parse("10000000-0000-0000-0000-000000000004");
    private static readonly Guid Resource = Guid.Parse("20000000-0000-0000-0000-000000000001");

    [Theory]
    [InlineData("A", "Recruiter", "Alpha", true)]
    [InlineData("A", "Recruiter", "Beta", false)]
    [InlineData("B", "Recruiter", "Alpha", false)]
    [InlineData("B", "Recruiter", "Beta", true)]
    [InlineData("A", "Recruiter", "Legacy", false)]
    [InlineData("B", "Recruiter", "Legacy", false)]
    [InlineData("A", "Admin", "Alpha", true)]
    [InlineData("A", "Admin", "Beta", true)]
    [InlineData("A", "Admin", "Legacy", true)]
    [InlineData("A", "Admin", "Missing", false)]
    [InlineData("A", "Recruiter", "Missing", false)]
    public async Task JobPolicy(string actor, string role, string job, bool allowed)
    {
        var user = new User { UserId = actor == "A" ? A : B, Roles = [role] };
        var reader = Reader();
        var sut = new JobAccessAuthorizer(user, reader);
        var jobId = job switch { "Alpha" => Alpha, "Beta" => Beta, "Legacy" => Legacy, _ => Missing };
        if (allowed) await sut.RequireJobAccessAsync(jobId);
        else await Denied(() => sut.RequireJobAccessAsync(jobId), RecruitmentAccessFailure.ResourceNotFound);
        Assert.Equal(new[] { "Job" }, reader.Calls);
    }

    [Theory]
    [InlineData("Job", "Unauthenticated")]
    [InlineData("Run", "Unauthenticated")]
    [InlineData("Interview", "Unauthenticated")]
    [InlineData("Job", "EmptyId")]
    [InlineData("Run", "EmptyId")]
    [InlineData("Interview", "EmptyId")]
    [InlineData("Job", "Unsupported")]
    [InlineData("Run", "Unsupported")]
    [InlineData("Interview", "Unsupported")]
    [InlineData("Job", "InvalidAdmin")]
    [InlineData("Run", "InvalidAdmin")]
    [InlineData("Interview", "InvalidAdmin")]
    public async Task IdentityAndRoleDenyBeforeAnyMetadata(string route, string invalid)
    {
        var user = new User
        {
            IsAuthenticated = invalid != "Unauthenticated",
            UserId = invalid is "EmptyId" or "InvalidAdmin" ? Guid.Empty : A,
            Roles = [invalid == "InvalidAdmin" ? "Admin" : invalid == "Unsupported" ? "Candidate" : "Recruiter"],
            ThrowOnIdentityRead = invalid == "Unauthenticated"
        };
        var reader = Reader();
        var sut = new JobAccessAuthorizer(user, reader);
        await Denied(() => Invoke(sut, route, Alpha), invalid == "Unsupported"
            ? RecruitmentAccessFailure.UnsupportedRole : RecruitmentAccessFailure.Unauthenticated);
        Assert.Empty(reader.Calls);
        Assert.Equal(invalid == "Unsupported" ? 2 : 0, user.RoleReads);
    }

    [Theory]
    [InlineData("Run", "Alpha", true)]
    [InlineData("Run", "Beta", false)]
    [InlineData("Interview", "Alpha", true)]
    [InlineData("Interview", "Beta", false)]
    [InlineData("Run", "MissingParent", false)]
    [InlineData("Interview", "MissingParent", false)]
    [InlineData("Run", "NullParent", false)]
    [InlineData("Interview", "NullParent", false)]
    [InlineData("Run", "EmptyParent", false)]
    [InlineData("Interview", "EmptyParent", false)]
    public async Task IndirectResourcesUseAuthoritativeParent(string route, string parent, bool allowed)
    {
        var reader = Reader();
        Guid? jobId = parent switch { "Alpha" => Alpha, "Beta" => Beta, "MissingParent" => Missing,
            "EmptyParent" => Guid.Empty, _ => null };
        if (route == "Run") reader.Runs[Resource] = jobId;
        else reader.Interviews[Resource] = jobId;
        var sut = new JobAccessAuthorizer(new User { UserId = A }, reader);
        if (allowed)
        {
            var resolved = route == "Run" ? await sut.RequireRunAccessAsync(Resource) : await sut.RequireInterviewAccessAsync(Resource);
            Assert.Equal(Alpha, resolved);
        }
        else await Denied(() => Invoke(sut, route, Resource), RecruitmentAccessFailure.ResourceNotFound);
        Assert.Equal(jobId.HasValue && jobId != Guid.Empty ? new[] { route, "Job" } : new[] { route }, reader.Calls);
    }

    [Theory]
    [InlineData("Run")]
    [InlineData("Interview")]
    public async Task MissingIndirectResourceDoesNotReadJob(string route)
    {
        var reader = Reader();
        await Denied(() => Invoke(new JobAccessAuthorizer(new User { UserId = A }, reader), route, Resource),
            RecruitmentAccessFailure.ResourceNotFound);
        Assert.Equal(new[] { route }, reader.Calls);
    }

    [Theory]
    [InlineData("Job")]
    [InlineData("Run")]
    [InlineData("Interview")]
    public async Task EmptyResourceFailsWithoutMetadata(string route)
    {
        var reader = Reader();
        await Denied(() => Invoke(new JobAccessAuthorizer(new User { UserId = A }, reader), route, Guid.Empty),
            RecruitmentAccessFailure.ResourceNotFound);
        Assert.Empty(reader.Calls);
    }

    [Theory]
    [InlineData("Run")]
    [InlineData("Interview")]
    public async Task AdminIndirectLegacyAndMissingParent(string route)
    {
        var reader = Reader();
        var parents = route == "Run" ? reader.Runs : reader.Interviews;
        parents[Resource] = Legacy;
        var sut = new JobAccessAuthorizer(new User { UserId = A, Roles = ["Admin"] }, reader);
        Assert.Equal(Legacy, route == "Run" ? await sut.RequireRunAccessAsync(Resource) : await sut.RequireInterviewAccessAsync(Resource));
        parents[Resource] = Missing;
        await Denied(() => Invoke(sut, route, Resource), RecruitmentAccessFailure.ResourceNotFound);
        Assert.Equal(new[] { route, "Job", route, "Job" }, reader.Calls);
    }

    [Fact]
    public async Task MismatchedMetadataRecordAndEmptyCreatorFailClosed()
    {
        var reader = Reader();
        var sut = new JobAccessAuthorizer(new User { UserId = A }, reader);
        reader.Jobs[Alpha] = new(Beta, A);
        await Denied(() => sut.RequireJobAccessAsync(Alpha), RecruitmentAccessFailure.ResourceNotFound);
        reader.Jobs[Alpha] = new(Alpha, Guid.Empty);
        await Denied(() => sut.RequireJobAccessAsync(Alpha), RecruitmentAccessFailure.ResourceNotFound);
    }

    [Fact]
    public async Task RepeatedCallsRecheckIdentityRoleOwnershipAndParent()
    {
        var user = new User { UserId = A };
        var reader = Reader();
        reader.Runs[Resource] = Alpha;
        var sut = new JobAccessAuthorizer(user, reader);
        await sut.RequireRunAccessAsync(Resource);
        reader.Runs[Resource] = Beta;
        await Denied(() => sut.RequireRunAccessAsync(Resource), RecruitmentAccessFailure.ResourceNotFound);
        reader.Jobs[Beta] = new(Beta, A);
        await sut.RequireRunAccessAsync(Resource);
        user.UserId = B;
        await Denied(() => sut.RequireRunAccessAsync(Resource), RecruitmentAccessFailure.ResourceNotFound);
        user.Roles = ["Candidate"];
        await Denied(() => sut.RequireRunAccessAsync(Resource), RecruitmentAccessFailure.UnsupportedRole);
        user.IsAuthenticated = false;
        await Denied(() => sut.RequireRunAccessAsync(Resource), RecruitmentAccessFailure.Unauthenticated);
        Assert.Equal(new[] { "Run", "Job", "Run", "Job", "Run", "Job", "Run", "Job" }, reader.Calls);
    }

    [Theory]
    [InlineData("Job")]
    [InlineData("Run")]
    [InlineData("Interview")]
    public async Task CancellationIsHonoredBeforeMetadata(string route)
    {
        var reader = Reader();
        var sut = new JobAccessAuthorizer(new User { UserId = A }, reader);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Invoke(sut, route, Alpha, new CancellationToken(true)));
        Assert.Empty(reader.Calls);
    }

    [Fact]
    public async Task CancellationTokenIsPassedToBothMetadataReads()
    {
        var reader = Reader();
        reader.Runs[Resource] = Alpha;
        using var source = new CancellationTokenSource();
        await new JobAccessAuthorizer(new User { UserId = A }, reader).RequireRunAccessAsync(Resource, source.Token);
        Assert.Equal(new[] { source.Token, source.Token }, reader.Tokens);
    }

    [Fact]
    public void ActorAndSupportedDependencySurfaceHasNoCallerPermitOrProtectedMetadata()
    {
        var user = new User { UserId = A, Roles = ["Recruiter", "Admin"] };
        Assert.Equal(A, new JobAccessAuthorizer(user, Reader()).RequireRecruitmentActor());
        Assert.Equal(new[] { typeof(ICurrentUser), typeof(IJobAccessMetadataReader) },
            typeof(JobAccessAuthorizer).GetConstructors().Single().GetParameters().Select(p => p.ParameterType));
        foreach (var method in typeof(IJobAccessAuthorizer).GetMethods())
            Assert.All(method.GetParameters(), p => Assert.True(p.ParameterType == typeof(Guid) || p.ParameterType == typeof(CancellationToken)));
        Assert.Equal(new[] { "CreatedBy", "JobId" }, typeof(JobAccessMetadata).GetProperties().Select(p => p.Name).OrderBy(n => n));
        Assert.Equal(new[] { "JobId" }, typeof(JobParentMetadata).GetProperties().Select(p => p.Name));
    }

    [Fact]
    public async Task ForeignAndMissingFailuresAreIdenticalAndSanitized()
    {
        var sut = new JobAccessAuthorizer(new User { UserId = A }, Reader());
        var foreign = await Denied(() => sut.RequireJobAccessAsync(Beta), RecruitmentAccessFailure.ResourceNotFound);
        var missing = await Denied(() => sut.RequireJobAccessAsync(Missing), RecruitmentAccessFailure.ResourceNotFound);
        Assert.Equal(foreign.Message, missing.Message);
        Assert.DoesNotContain(Beta.ToString(), foreign.Message);
        Assert.DoesNotContain(B.ToString(), foreign.Message);
    }

    private static async Task<RecruitmentAccessException> Denied(Func<Task> operation, RecruitmentAccessFailure expected)
    {
        var error = await Assert.ThrowsAsync<RecruitmentAccessException>(operation);
        Assert.Equal(expected, error.Failure);
        Assert.Equal("Recruitment access denied.", error.Message);
        return error;
    }

    private static Task Invoke(JobAccessAuthorizer sut, string route, Guid id, CancellationToken token = default) => route switch
    {
        "Run" => sut.RequireRunAccessAsync(id, token),
        "Interview" => sut.RequireInterviewAccessAsync(id, token),
        _ => sut.RequireJobAccessAsync(id, token)
    };

    private static Metadata Reader() => new()
    {
        Jobs = { [Alpha] = new(Alpha, A), [Beta] = new(Beta, B), [Legacy] = new(Legacy, null) }
    };

    private sealed class User : ICurrentUser
    {
        private Guid _id;
        public bool IsAuthenticated { get; set; } = true;
        public bool ThrowOnIdentityRead { get; init; }
        public Guid UserId { get => ThrowOnIdentityRead ? throw new InvalidOperationException("Should not read unauthenticated identity") : _id; set => _id = value; }
        public string[] Roles { get; set; } = ["Recruiter"];
        public int RoleReads { get; private set; }
        public bool IsInRole(string role) { RoleReads++; return Roles.Contains(role); }
    }

    private sealed class Metadata : IJobAccessMetadataReader
    {
        public Dictionary<Guid, JobAccessMetadata> Jobs { get; } = new();
        public Dictionary<Guid, Guid?> Runs { get; } = new();
        public Dictionary<Guid, Guid?> Interviews { get; } = new();
        public List<string> Calls { get; } = new();
        public List<CancellationToken> Tokens { get; } = new();
        public Task<JobAccessMetadata?> GetJobAsync(Guid id, CancellationToken token)
        { Calls.Add("Job"); Tokens.Add(token); return Task.FromResult(Jobs.GetValueOrDefault(id)); }
        public Task<JobParentMetadata?> GetRunJobIdAsync(Guid id, CancellationToken token)
        { Calls.Add("Run"); Tokens.Add(token); return Task.FromResult(Runs.TryGetValue(id, out var parent) ? new JobParentMetadata(parent) : null); }
        public Task<JobParentMetadata?> GetInterviewJobIdAsync(Guid id, CancellationToken token)
        { Calls.Add("Interview"); Tokens.Add(token); return Task.FromResult(Interviews.TryGetValue(id, out var parent) ? new JobParentMetadata(parent) : null); }
    }
}
