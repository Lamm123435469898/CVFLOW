using System.Net;
using System.Net.Http;
using System.Text;
using CVFlow.Application.Interviews;
using CVFlow.Infrastructure.Automation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace CVFlow.Api.Tests.Integration.Automation;

public class N8nAdapterSecurityTests
{
    private sealed class FixedResponseHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(response);
        }
    }

    [Fact]
    public void Signature_RejectsStaleFutureMissingAndTamperedTimestampOrBytes()
    {
        const string secret = "test-only-secret";
        var body = System.Text.Encoding.UTF8.GetBytes("{\"value\":\"original\"}");
        var time = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var signature = Convert.ToHexString(WebhookSecurity.Sign(time, body, secret));
        Assert.True(WebhookSecurity.Verify(time, signature, body, secret, 300));
        Assert.False(WebhookSecurity.Verify(time, signature, System.Text.Encoding.UTF8.GetBytes("{\"value\":\"changed\"}"), secret, 300));
        Assert.False(WebhookSecurity.Verify((long.Parse(time) + 1).ToString(), signature, body, secret, 300));
        Assert.False(WebhookSecurity.Verify("", signature, body, secret, 300));
        Assert.False(WebhookSecurity.Verify(time, "not-hex", body, secret, 300));
        Assert.False(WebhookSecurity.Verify(time, signature, body, null, 300));
        foreach (var offset in new[] { -600, 600 })
        {
            var outside = (long.Parse(time) + offset).ToString();
            var signedOutside = Convert.ToHexString(WebhookSecurity.Sign(outside, body, secret));
            Assert.False(WebhookSecurity.Verify(outside, signedOutside, body, secret, 300));
        }
    }

    [Theory]
    [InlineData("http://localhost.attacker.test/webhook")]
    [InlineData("http://example.test/localhost")]
    [InlineData("http://example.test/127.0.0.1")]
    [InlineData("ftp://localhost/webhook")]
    [InlineData("https://user:password@example.test/webhook")]
    public async Task UnsafeEndpoint_IsRejectedBeforeHttp(string url)
    {
        var handler = new RecordingHttpHandler();
        var adapter = new N8nAdapter(new HttpClient(handler), Options.Create(new N8nOptions
        { IsEnabled = true, WebhookUrl = url, WebhookSecret = "test-only-secret" }), NullLogger<N8nAdapter>.Instance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => adapter.SendEventAsync("event", "type", "{}", default));
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("https://example.test/webhook")]
    [InlineData("http://localhost/webhook")]
    [InlineData("http://127.0.0.1/webhook")]
    [InlineData("http://[::1]/webhook")]
    public async Task AllowedEndpoint_UsesFakeHttpAndTimestampSignature(string url)
    {
        var handler = new RecordingHttpHandler();
        var adapter = new N8nAdapter(new HttpClient(handler), Options.Create(new N8nOptions
        { IsEnabled = true, WebhookUrl = url, WebhookSecret = "test-only-secret" }), NullLogger<N8nAdapter>.Instance);
        Assert.True(await adapter.SendEventAsync("event", "type", "{}", default));
        Assert.Equal(1, handler.Calls);
        Assert.True(WebhookSecurity.Verify(handler.Headers[0].Timestamp, handler.Headers[0].Signature, handler.Bodies[0], "test-only-secret", 300));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"accepted\":false,\"eventId\":\"event-1\"}")]
    [InlineData("{\"accepted\":true,\"eventId\":\"different-event\"}")]
    [InlineData("not-json")]
    public async Task Http200WithoutMatchingAcceptanceIsRejected(string body)
    {
        var handler = new FixedResponseHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        });
        var adapter = new N8nAdapter(new HttpClient(handler), Options.Create(new N8nOptions
        { IsEnabled = true, WebhookUrl = "https://n8n.example.test/webhook", WebhookSecret = "test-only-secret" }), NullLogger<N8nAdapter>.Instance);

        await Assert.ThrowsAsync<AutomationOutcomeUncertainException>(() => adapter.SendEventAsync("event-1", "test", "{}", default));
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task Http200OversizedAcknowledgementIsRejected()
    {
        var body = "{\"accepted\":true,\"eventId\":\"event-1\",\"padding\":\"" + new string('x', 17 * 1024) + "\"}";
        var handler = new FixedResponseHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        });
        var adapter = new N8nAdapter(new HttpClient(handler), Options.Create(new N8nOptions
        { IsEnabled = true, WebhookUrl = "https://n8n.example.test/webhook", WebhookSecret = "test-only-secret" }), NullLogger<N8nAdapter>.Instance);

        await Assert.ThrowsAsync<AutomationOutcomeUncertainException>(() => adapter.SendEventAsync("event-1", "test", "{}", default));
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    public void TokenSecretMissingOrWeak_FailsClosed(string secret)
    {
        Assert.Throws<InvalidOperationException>(() => new InterviewTokenService(new InterviewTokenOptions { SecretKey = secret }));
    }

    [Fact]
    public void TokenTamperingAndExpiry_AreRejected()
    {
        const string secret = "test-only-token-secret-with-32-bytes";
        var service = new InterviewTokenService(new InterviewTokenOptions { SecretKey = secret, ExpiryDays = 1 });
        var id = Guid.NewGuid();
        var candidate = Guid.NewGuid();
        var token = service.GenerateInvitationToken(id, candidate);
        Assert.True(service.ValidateInvitationToken(token, out _, out _));
        var raw = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(token));
        var tampered = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(raw.Replace(candidate.ToString("N"), Guid.NewGuid().ToString("N"))));
        Assert.False(service.ValidateInvitationToken(tampered, out _, out _));
        var expiredPayload = $"{id:N}:{candidate:N}:{DateTimeOffset.UtcNow.AddMinutes(-1).ToUnixTimeSeconds()}";
        using var hmac = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes(secret));
        var signature = Convert.ToBase64String(hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes(expiredPayload))).Replace("+", "-").Replace("/", "_").Replace("=", "");
        var expired = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(expiredPayload + ":" + signature));
        Assert.False(service.ValidateInvitationToken(expired, out _, out _));
    }
}

