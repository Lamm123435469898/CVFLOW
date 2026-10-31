using System.Security.Claims;
using CVFlow.Api.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace CVFlow.Api.Tests.Auth;

// No factory/Program execution: these tests only construct in-memory HTTP/claim objects.
public class HttpContextCurrentUserTests
{
    private const string Actor = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
    private const string Other = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";

    [Fact]
    public void MissingContextConstructsButIdentityAndRoleFailClosed()
    {
        var sut = new HttpContextCurrentUser(new HttpContextAccessor());
        Assert.False(sut.IsAuthenticated);
        Assert.False(sut.IsInRole("Admin"));
        Assert.Throws<InvalidOperationException>(() => sut.UserId);
    }

    [Theory]
    [InlineData(null, null, true, false)]
    [InlineData("bad", null, true, false)]
    [InlineData("00000000-0000-0000-0000-000000000000", null, true, false)]
    [InlineData("", Other, true, false)]
    [InlineData("bad", Other, true, false)]
    [InlineData(Actor, Other, true, true)]
    [InlineData(null, Actor, true, true)]
    [InlineData(Actor, null, true, true)]
    [InlineData(Actor, null, false, false)]
    public async Task AdapterAndBearerHookShareIdentitySemantics(string? sub, string? mapped, bool authenticated, bool valid)
    {
        var http = Context(sub, mapped, authenticated, "Recruiter");
        var sut = new HttpContextCurrentUser(new HttpContextAccessor { HttpContext = http });
        Assert.Equal(valid, sut.IsAuthenticated);
        Assert.Equal(valid, sut.IsInRole("Recruiter"));
        if (valid) Assert.Equal(Guid.Parse(Actor), sut.UserId);
        else Assert.Throws<InvalidOperationException>(() => sut.UserId);

        var validated = new TokenValidatedContext(http,
            new AuthenticationScheme("Bearer", null, typeof(JwtBearerHandler)), new JwtBearerOptions())
        { Principal = http.User };
        await HttpContextCurrentUser.ValidateBearerIdentityAsync(validated);
        if (valid) Assert.Null(validated.Result);
        else Assert.NotNull(validated.Result?.Failure);
    }

    [Theory]
    [InlineData("Recruiter", true, false)]
    [InlineData("Admin", false, true)]
    [InlineData("Candidate", false, false)]
    [InlineData("", false, false)]
    public void RolesComeOnlyFromAuthenticatedPrincipal(string role, bool recruiter, bool admin)
    {
        var http = Context(Actor, null, true, role);
        http.Request.Headers["X-Role"] = "Admin";
        http.Request.Headers["X-UserId"] = Other;
        http.Request.QueryString = new QueryString("?role=Admin&userId=" + Other);
        http.Request.Body = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("{\"role\":\"Admin\",\"userId\":\"" + Other + "\"}"));
        http.Items["Role"] = "Admin";
        var sut = new HttpContextCurrentUser(new HttpContextAccessor { HttpContext = http });
        Assert.Equal(Guid.Parse(Actor), sut.UserId);
        Assert.Equal(recruiter, sut.IsInRole("Recruiter"));
        Assert.Equal(admin, sut.IsInRole("Admin"));
        Assert.False(sut.IsInRole(" "));
    }

    [Fact]
    public void AdapterDoesNotCacheChangedPrincipal()
    {
        var accessor = new HttpContextAccessor { HttpContext = Context(Actor, null, true, "Admin") };
        var sut = new HttpContextCurrentUser(accessor);
        Assert.True(sut.IsInRole("Admin"));
        accessor.HttpContext = Context(Other, null, true, "Recruiter");
        Assert.Equal(Guid.Parse(Other), sut.UserId);
        Assert.False(sut.IsInRole("Admin"));
        accessor.HttpContext = null;
        Assert.False(sut.IsAuthenticated);
    }

    private static DefaultHttpContext Context(string? sub, string? mapped, bool authenticated, string role)
    {
        var claims = new List<Claim> { new(ClaimTypes.Role, role) };
        if (sub != null) claims.Add(new("sub", sub));
        if (mapped != null) claims.Add(new(ClaimTypes.NameIdentifier, mapped));
        return new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, authenticated ? "Synthetic" : null)) };
    }
}
