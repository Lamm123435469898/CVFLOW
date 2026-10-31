using CVFlow.Application.AI.Exceptions;
using CVFlow.Infrastructure.AI;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using Xunit;

namespace CVFlow.Infrastructure.Tests.AI;

public sealed class ProviderBudgetHandlerTests
{
    private sealed class State
    {
        public readonly object Gate = new(); public int Used, Sends, Reservations, Rendezvous;
        public bool FailStore, FailNetwork, LoseReservationAcknowledgement, FailScopeDisposal, WaitForDeadline;
        public bool ReturnSuccessAfterDeadline;
        public bool DisposeAfterDeadline;
        public CancellationToken AcquisitionToken;
        public CancellationTokenSource? CancelAfterReservation;
        public TaskCompletionSource? Barrier;
    }
    private sealed class FakeStore(State state) : IProviderBudgetStore, IAsyncDisposable
    {
        public async Task<bool> TryReserveAsync(int cap, CancellationToken ct)
        {
            state.AcquisitionToken = ct;
            Task ready;
            lock (state.Gate)
            {
                state.Reservations++;
                if (state.Reservations == state.Rendezvous) state.Barrier?.TrySetResult();
                ready = state.Barrier?.Task ?? Task.CompletedTask;
            }
            await ready.WaitAsync(ct);
            if (state.ReturnSuccessAfterDeadline)
            {
                try { await Task.Delay(Timeout.Infinite, ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                { lock (state.Gate) state.Used++; return true; }
            }
            if (state.WaitForDeadline) await Task.Delay(Timeout.Infinite, ct);
            lock (state.Gate)
            {
                if (state.FailStore) throw new IOException("synthetic database failure");
                if (state.Used >= cap) return false;
                state.Used++;
                if (state.LoseReservationAcknowledgement) throw new IOException("synthetic lost commit acknowledgement");
                state.CancelAfterReservation?.Cancel();
                return true;
            }
        }
        public async ValueTask DisposeAsync()
        {
            if (state.FailScopeDisposal) throw new IOException("synthetic disposal outcome uncertain");
            if (state.DisposeAfterDeadline)
            {
                try { await Task.Delay(Timeout.Infinite, state.AcquisitionToken); }
                catch (OperationCanceledException) when (state.AcquisitionToken.IsCancellationRequested) { }
            }
        }
    }
    private sealed class Sink(State state) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref state.Sends);
            if (state.FailNetwork) throw new HttpRequestException("synthetic unknown provider outcome");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
    private static HttpClient Client(IServiceProvider root, State state, int cap, bool enabled = true) =>
        new(new ProviderBudgetHandler(root.GetRequiredService<IServiceScopeFactory>(), new() { Enabled = enabled, MaxRequestsPerUtcDay = cap }) { InnerHandler = new Sink(state) });
    private static ServiceProvider Services(State state) => new ServiceCollection().AddScoped<IProviderBudgetStore>(_ => new FakeStore(state)).BuildServiceProvider();

    [Fact]
    public async Task IndependentHandlersAndScopes_ShareOneCap_WithConcurrentCalls()
    {
        var state = new State { Rendezvous = 30, Barrier = new(TaskCreationOptions.RunContinuationsAsynchronously) };
        await using var services = Services(state);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var a = Client(services, state, 7); using var b = Client(services, state, 7); using var c = Client(services, state, 7);
        var clients = new[] { a, b, c };
        var result = await Task.WhenAll(Enumerable.Range(0, 30).Select(async i =>
        {
            try { using var response = await clients[i % 3].PostAsync("https://synthetic.example.invalid", null, deadline.Token); return true; }
            catch (AIEngineException) { return false; }
        }));
        Assert.Equal(7, result.Count(x => x)); Assert.Equal(7, state.Sends); Assert.Equal(7, state.Used); Assert.Equal(30, state.Reservations);
    }
    [Fact]
    public async Task StoreFailure_DeniesBeforeSend_WithoutLeakingException()
    {
        var state = new State { FailStore = true }; await using var services = Services(state); using var client = Client(services, state, 7);
        var error = await Assert.ThrowsAsync<AIRequestBudgetException>(() => client.PostAsync("https://synthetic.example.invalid", null));
        Assert.True(error.Unconfirmed);
        Assert.Null(error.InnerException); Assert.True(!error.Message.Contains("synthetic database failure")); Assert.Equal(0, state.Sends);
    }
    [Fact]
    public async Task ReservationCommitUnconfirmed_NeverSendsOrRefunds_AndRetainedChargeDeniesNextAttempt()
    {
        var state = new State { LoseReservationAcknowledgement = true };
        await using var services = Services(state); using var client = Client(services, state, 1);
        var error = await Assert.ThrowsAsync<AIRequestBudgetException>(() => client.PostAsync("https://synthetic.example.invalid", null));
        Assert.True(error.Unconfirmed); Assert.Null(error.InnerException);
        Assert.Equal(1, state.Used); Assert.Equal(0, state.Sends);
        state.LoseReservationAcknowledgement = false;
        var denied = await Assert.ThrowsAsync<AIRequestBudgetException>(() => client.PostAsync("https://synthetic.example.invalid", null));
        Assert.False(denied.Unconfirmed); Assert.Equal(1, state.Used); Assert.Equal(0, state.Sends);
    }
    [Fact]
    public async Task CallerCanceledAfterAcknowledgedReservation_IsCheckedBeforeTheSendSink()
    {
        using var cancel = new CancellationTokenSource();
        var state = new State { CancelAfterReservation = cancel };
        await using var services = Services(state); using var client = Client(services, state, 1);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.PostAsync("https://synthetic.example.invalid", null, cancel.Token));
        Assert.Equal(1, state.Used); Assert.Equal(0, state.Sends);
    }
    [Fact]
    public async Task ScopeDisposalFailure_AfterReservation_DeniesBeforeSendWithoutRefund()
    {
        var state = new State { FailScopeDisposal = true };
        await using var services = Services(state); using var client = Client(services, state, 1);
        var error = await Assert.ThrowsAsync<AIRequestBudgetException>(() => client.PostAsync("https://synthetic.example.invalid", null));
        Assert.True(error.Unconfirmed); Assert.Null(error.InnerException);
        Assert.Equal(1, state.Used); Assert.Equal(0, state.Sends);
    }
    [Fact]
    public async Task CooperativeStore_IsCanceledByAcquisitionDeadline_WithoutSending()
    {
        var state = new State { WaitForDeadline = true };
        await using var services = Services(state); using var client = Client(services, state, 1);
        var error = await Assert.ThrowsAsync<AIRequestBudgetException>(() =>
            client.PostAsync("https://synthetic.example.invalid", null).WaitAsync(TimeSpan.FromSeconds(15)));
        Assert.True(error.Unconfirmed); Assert.Equal(0, state.Used); Assert.Equal(0, state.Sends);
    }
    [Fact]
    public async Task UncertainNetworkFailure_RemainsCharged_AndNextAttemptIsDenied()
    {
        var state = new State { FailNetwork = true }; await using var services = Services(state); using var client = Client(services, state, 1);
        await Assert.ThrowsAsync<HttpRequestException>(() => client.PostAsync("https://synthetic.example.invalid", null));
        var denied = await Assert.ThrowsAsync<AIRequestBudgetException>(() => client.PostAsync("https://synthetic.example.invalid", null));
        Assert.False(denied.Unconfirmed);
        Assert.Equal(1, state.Used); Assert.Equal(1, state.Sends);
    }
    [Fact]
    public async Task StoreSuccessAfterAcquisitionDeadline_DoesNotAuthorizeProviderSend()
    {
        var state = new State { ReturnSuccessAfterDeadline = true };
        await using var services = Services(state); using var client = Client(services, state, 1);
        var error = await Assert.ThrowsAsync<AIRequestBudgetException>(() =>
            client.PostAsync("https://synthetic.example.invalid", null).WaitAsync(TimeSpan.FromSeconds(15)));
        Assert.True(error.Unconfirmed); Assert.Equal(1, state.Used); Assert.Equal(0, state.Sends);
    }
    [Fact]
    public async Task ScopeDisposalSuccessAfterAcquisitionDeadline_DoesNotAuthorizeProviderSend()
    {
        var state = new State { DisposeAfterDeadline = true };
        await using var services = Services(state); using var client = Client(services, state, 1);
        var error = await Assert.ThrowsAsync<AIRequestBudgetException>(() =>
            client.PostAsync("https://synthetic.example.invalid", null).WaitAsync(TimeSpan.FromSeconds(15)));
        Assert.True(error.Unconfirmed); Assert.Equal(1, state.Used); Assert.Equal(0, state.Sends);
    }
    [Fact]
    public async Task EnabledWithoutLimit_DeniesBeforeStoreOrSend()
    {
        var state = new State(); await using var services = Services(state); using var client = Client(services, state, 0);
        await Assert.ThrowsAsync<AIConfigurationException>(() => client.PostAsync("https://synthetic.example.invalid", null));
        Assert.Equal(0, state.Reservations); Assert.Equal(0, state.Sends);
    }
    [Fact]
    public async Task DisabledRollout_DoesNotAccessUninstalledTable()
    {
        var state = new State { FailStore = true }; await using var services = Services(state); using var client = Client(services, state, 0, false);
        using var response = await client.PostAsync("https://synthetic.example.invalid", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Equal(0, state.Reservations); Assert.Equal(1, state.Sends);
    }

    [Theory]
    [InlineData(true, true, 7, false)]
    [InlineData(true, false, 7, true)]
    [InlineData(true, false, 0, false)]
    [InlineData(false, true, 0, true)]
    public void Rollout_RefusesUnverifiedBudgetWorkerCombination(bool enabled, bool workers, int cap, bool allowed)
    {
        var options = new ProviderBudgetOptions { Enabled = enabled, MaxRequestsPerUtcDay = cap };
        if (allowed) options.ValidateRollout(workers);
        else Assert.Throws<InvalidOperationException>(() => options.ValidateRollout(workers));
    }
}
