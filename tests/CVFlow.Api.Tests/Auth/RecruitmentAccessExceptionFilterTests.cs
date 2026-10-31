using System.Text.Json;
using CVFlow.Api.Auth;
using CVFlow.Application.Auth;
using CVFlow.Application.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Xunit;

namespace CVFlow.Api.Tests.Auth;

public class RecruitmentAccessExceptionFilterTests
{
    [Theory]
    [InlineData(RecruitmentAccessFailure.Unauthenticated, 401, "Authentication required.")]
    [InlineData(RecruitmentAccessFailure.UnsupportedRole, 403, "Access forbidden.")]
    [InlineData(RecruitmentAccessFailure.ResourceNotFound, 404, "Resource not found.")]
    public void TypedErrorsMapWithoutExceptionData(RecruitmentAccessFailure failure, int status, string message)
    {
        var exception = new RecruitmentAccessException(failure);
        exception.Data["creator"] = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
        exception.Data["resource"] = "protected-resource";
        var context = Map(exception);
        var result = Assert.IsType<JsonResult>(context.Result);
        Assert.Equal(status, result.StatusCode);
        Assert.True(context.ExceptionHandled);
        Assert.Equal("{\"error\":\"" + message + "\"}", JsonSerializer.Serialize(result.Value));
        Assert.DoesNotContain(exception.Message, JsonSerializer.Serialize(result.Value));
        Assert.DoesNotContain("protected-resource", JsonSerializer.Serialize(result.Value));
        Assert.DoesNotContain(exception.Data["creator"]!.ToString()!, JsonSerializer.Serialize(result.Value));
    }

    [Fact]
    public async Task RealAuthorizerForeignAndMissingMapToIdentical404()
    {
        var sut = new JobAccessAuthorizer(new Actor(), new Metadata());
        var foreign = await Assert.ThrowsAsync<RecruitmentAccessException>(() => sut.RequireJobAccessAsync(Metadata.Existing));
        var absent = await Assert.ThrowsAsync<RecruitmentAccessException>(() => sut.RequireJobAccessAsync(Guid.NewGuid()));
        var first = Assert.IsType<JsonResult>(Map(foreign).Result);
        var second = Assert.IsType<JsonResult>(Map(absent).Result);
        Assert.Equal(404, first.StatusCode);
        Assert.Equal(first.StatusCode, second.StatusCode);
        Assert.Equal(JsonSerializer.Serialize(first.Value), JsonSerializer.Serialize(second.Value));
        Assert.Equal("{\"error\":\"Resource not found.\"}", JsonSerializer.Serialize(first.Value));
    }

    [Theory]
    [InlineData(false, "Recruiter", 401)]
    [InlineData(true, "Candidate", 403)]
    public void RealAuthorizerIdentityFailuresMapCorrectly(bool authenticated, string role, int status)
    {
        var sut = new JobAccessAuthorizer(new Actor { IsAuthenticated = authenticated, Role = role }, new Metadata());
        var error = Assert.Throws<RecruitmentAccessException>(() => sut.RequireRecruitmentActor());
        Assert.Equal(status, Assert.IsType<JsonResult>(Map(error).Result).StatusCode);
    }

    [Theory]
    [InlineData("Business")]
    [InlineData("Invitation")]
    [InlineData("Webhook")]
    public void ExistingUntypedExceptionsRemainUnhandled(string boundary)
    {
        Exception error = boundary switch
        {
            "Invitation" => new UnauthorizedAccessException("Token does not match candidate."),
            "Webhook" => new ArgumentException("Invalid signature."),
            _ => new InvalidOperationException("Business validation.")
        };
        var context = Map(error);
        Assert.False(context.ExceptionHandled);
        Assert.Null(context.Result);
        Assert.Same(error, context.Exception);
    }

    [Fact]
    public void UnknownFailureKindCannotBeConstructed() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new RecruitmentAccessException((RecruitmentAccessFailure)999));

    private static ExceptionContext Map(Exception error)
    {
        var action = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
        var context = new ExceptionContext(action, new List<IFilterMetadata>()) { Exception = error };
        new RecruitmentAccessExceptionFilter().OnException(context);
        return context;
    }

    private sealed class Actor : ICurrentUser
    {
        public Guid UserId => Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        public bool IsAuthenticated { get; init; } = true;
        public string Role { get; init; } = "Recruiter";
        public bool IsInRole(string role) => role == Role;
    }

    private sealed class Metadata : IJobAccessMetadataReader
    {
        public static readonly Guid Existing = Guid.Parse("10000000-0000-0000-0000-000000000002");
        public Task<JobAccessMetadata?> GetJobAsync(Guid id, CancellationToken token) =>
            Task.FromResult(id == Existing ? new JobAccessMetadata(id, Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")) : null);
        public Task<JobParentMetadata?> GetRunJobIdAsync(Guid id, CancellationToken token) => throw new NotSupportedException();
        public Task<JobParentMetadata?> GetInterviewJobIdAsync(Guid id, CancellationToken token) => throw new NotSupportedException();
    }
}
