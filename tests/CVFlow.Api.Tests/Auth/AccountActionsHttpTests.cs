using System.Net;
using System.Net.Http.Json;
using CVFlow.Api.Tests.Helpers;
using CVFlow.Application.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace CVFlow.Api.Tests.Auth;

public sealed class AccountActionsHttpTests : IClassFixture<SafeWebApplicationFactory>
{
    private readonly SafeWebApplicationFactory factory;
    public AccountActionsHttpTests(SafeWebApplicationFactory factory) => this.factory = factory;
    private sealed class CapturingMail : IAccountActionMail
    {
        public bool IsAvailable { get; set; } = true; public bool Fail;
        public readonly List<AccountActionMail> Messages = new();
        public Task SendAsync(AccountActionMail value, CancellationToken ct)
        { Messages.Add(value); if (Fail) throw new IOException("synthetic-delivery-failure"); return Task.CompletedTask; }
    }
    private HttpClient Client(Mock<IAccountActionStore> store, CapturingMail mail, bool enabled = true) =>
        factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:DefaultConnection", "Host=localhost;Database=dummy");
            b.UseSetting("JwtSettings:Secret", JwtTestHelper.TestSecret);
            b.UseSetting("JwtSettings:Issuer", JwtTestHelper.TestIssuer); b.UseSetting("JwtSettings:Audience", JwtTestHelper.TestAudience);
            b.ConfigureServices(s =>
            {
                s.AddSingleton(new AccountActionOptions { Enabled = enabled, PublicOrigin = "https://cvflow.example.invalid" });
                s.AddSingleton(store.Object); s.AddSingleton<IAccountActionMail>(mail);
            });
        }).CreateClient();
    private static Mock<IAccountActionStore> Store(bool eligible)
    {
        var store = new Mock<IAccountActionStore>(MockBehavior.Strict);
        store.Setup(s => s.IssueAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<AccountActionPurpose>(),
            It.IsAny<byte[]>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(eligible ? new AccountActionDelivery(Guid.NewGuid(), "synthetic@example.invalid") : null);
        return store;
    }

    [Theory]
    [InlineData("email-verification")]
    [InlineData("password-reset")]
    public async Task KnownUnknownAndDeliveryFailure_HaveIdenticalPublicAcknowledgement(string action)
    {
        var bodies = new List<string>();
        foreach (var scenario in new[] { "known", "unknown", "delivery-failure" })
        {
            var mail = new CapturingMail { Fail = scenario == "delivery-failure" };
            using var client = Client(Store(scenario != "unknown"), mail);
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/" + action + "/request")
                { Content = JsonContent.Create(new { email = "synthetic@example.invalid" }) };
            request.Headers.Host = "attacker.example.invalid";
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode); Assert.True(response.Headers.CacheControl!.NoStore);
            Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
            var body = await response.Content.ReadAsStringAsync(); bodies.Add(body);
            Assert.True(!body.Contains("synthetic@example.invalid") && !body.Contains("accessToken") && !body.Contains("synthetic-delivery-failure"), "Public acknowledgement leaked data");
            if (mail.Messages.Count > 0)
            { var link = mail.Messages[0].Link; Assert.Equal("cvflow.example.invalid", link.Host); Assert.Empty(link.Query); Assert.True(!body.Contains(link.Fragment), "Action link leaked into response"); }
        }
        Assert.True(bodies.Distinct().Count() == 1, "Account existence changed acknowledgement");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DisabledOrUnavailable_DeniesWithoutStoreLookup(bool disabled)
    {
        var store = new Mock<IAccountActionStore>(MockBehavior.Strict);
        using var client = Client(store, new CapturingMail { IsAvailable = disabled }, enabled: !disabled);
        using var response = await client.PostAsJsonAsync("/api/auth/password-reset/request", new { email = "synthetic@example.invalid" });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode); store.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("email-verification", AccountActionPurpose.VerifyEmail)]
    [InlineData("password-reset", AccountActionPurpose.ResetPassword)]
    public async Task Confirmation_UsesPurposeBoundDigest_NeverAutoLogsIn_RejectsReplay(string action, AccountActionPurpose purpose)
    {
        var token = Guid.NewGuid().ToString("N") + "." + new string('a', 43); var digest = AccountActionService.Digest(purpose, token);
        var store = new Mock<IAccountActionStore>(MockBehavior.Strict);
        store.SetupSequence(s => s.ConsumeAsync(It.IsAny<Guid>(), purpose, It.Is<byte[]>(d => d.SequenceEqual(digest)),
            It.IsAny<string?>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(true).ReturnsAsync(false);
        using var client = Client(store, new CapturingMail());
        var body = new { token, password = purpose == AccountActionPurpose.ResetPassword ? "synthetic-only-password" : null };
        using var accepted = await client.PostAsJsonAsync("/api/auth/" + action + "/confirm", body);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode); Assert.Empty(await accepted.Content.ReadAsStringAsync());
        Assert.True(accepted.Headers.CacheControl!.NoStore);
        using var replay = await client.PostAsJsonAsync("/api/auth/" + action + "/confirm", body);
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
    }

    [Fact]
    public async Task ActionRequests_ShareObservedIpQuotaWithLogin()
    {
        using var client = Client(Store(false), new CapturingMail());
        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.Accepted,
            (await client.PostAsJsonAsync("/api/auth/password-reset/request", new { email = "synthetic@example.invalid" })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/auth/email-verification/request", new { email = "synthetic@example.invalid" })).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/auth/login", new { email = "synthetic@example.invalid", password = "synthetic-only-password" })).StatusCode);
    }
}
