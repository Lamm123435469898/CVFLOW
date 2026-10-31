using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CVFlow.Infrastructure.AI;
using Microsoft.Extensions.Configuration;

// No application host, persistence, workers, arbitrary input files, or raw output.
internal static class Program
{
    internal const string Model = "gemini-3.5-flash-lite";
    internal const string Cv = "SYNTHETIC TEST ONLY. FullName: Synthetic Example. Email: synthetic@example.invalid. Skills: C#, .NET, PostgreSQL. Experience: built fictional ASP.NET APIs for two years.";
    internal const string Criterion = "Experience developing C# ASP.NET APIs.";
    private static async Task<int> Main(string[] args)
    {
        if (args.SequenceEqual(new[] { "--offline" })) return await Offline();
        if (args.SequenceEqual(new[] { "--web-offline" })) return await SmokeWeb.Run(false);
        if (args.SequenceEqual(new[] { "--web", "--budget-approved" })) return await SmokeWeb.Run(true);
        if (!args.SequenceEqual(new[] { "--live", "--budget-approved" }))
        { Console.WriteLine("BLOCKED: explicit mode and request-budget approval required."); return 2; }
        var key = Environment.GetEnvironmentVariable("Gemini__ApiKey");
        var model = Environment.GetEnvironmentVariable("Gemini__Model");
        if (string.IsNullOrWhiteSpace(key) || model != Model)
        { Console.WriteLine("BLOCKED: key missing or model does not match fixed contract."); return 2; }
        using var transport = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false };
        using var gate = new BudgetHandler(transport);
        using var client = new HttpClient(gate) { Timeout = TimeSpan.FromSeconds(45) };
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(120));
        string result;
        try
        {
            await Pipeline(client, key, deadline.Token);
            result = gate.Attempts == 4 && gate.LastStatus == 200 ? "ADAPTER_SMOKE_PASS" : "INCONCLUSIVE";
        }
        catch (OperationCanceledException) { result = "TIMEOUT_OR_CANCELLED_OUTCOME_UNCERTAIN"; }
        catch (FormatException) { result = "INVALID_PROVIDER_SCHEMA"; }
        catch { result = "PROVIDER_OR_VALIDATION_FAILURE"; }
        // Never include exceptions, response bodies, extracted text, vectors, key or environment.
        Console.WriteLine(JsonSerializer.Serialize(new { result, requestsAttempted = gate.Attempts,
            lastHttpStatus = gate.LastStatus, model = Model, embeddingModel = "gemini-embedding-2",
            observedUtc = DateTimeOffset.UtcNow, syntheticOnly = true, databaseUsed = false,
            qualityReviewed = false, persisted = false }));
        return result == "ADAPTER_SMOKE_PASS" ? 0 : 1;
    }

    private static async Task Pipeline(HttpClient client, string key, CancellationToken ct)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["Gemini:ApiKey"] = key, ["Gemini:Model"] = Model }).Build();
        var ai = new GeminiAIService(client, config);
        var embeddings = new GeminiEmbeddingService(client, config);
        var requirements = await ai.ExtractJobRequirementsAsync(
            "SYNTHETIC JD ONLY: fictional API developer. The single requirement is experience developing C# ASP.NET APIs. Extract only this requirement.", ct);
        if (requirements.Requirements.Count != 1) throw new FormatException();
        // The operator preselects the fixed fictional criterion; model text is not trusted as authorization.
        var profile = await ai.ExtractCandidateProfileAsync(Cv, ct);
        if (profile.Email != "synthetic@example.invalid" || profile.Skills.Count == 0) throw new FormatException();
        var a = await embeddings.GenerateEmbeddingAsync(Cv, ct);
        var b = await embeddings.GenerateEmbeddingAsync(Criterion, ct);
        if (a.Length != 768 || b.Length != 768) throw new FormatException();
    }

    private static async Task<int> Offline()
    {
        int pass = 0, fail = 0;
        async Task Check(string name, Func<Task> body)
        {
            try { await body(); pass++; Console.WriteLine("PASS " + name); }
            catch { fail++; Console.WriteLine("FAIL " + name); }
        }
        async Task Denied(string url)
        {
            var sink = new FakeHandler(); using var gate = new BudgetHandler(sink);
            using var client = new HttpClient(gate);
            try { await client.PostAsync(url, new StringContent("{}")); throw new Exception(); }
            catch (InvalidOperationException) { if (sink.Calls != 0) throw new Exception(); }
        }
        await Check("actual adapters complete four-call synthetic pipeline", async () => {
            var sink = new FakeHandler(); using var gate = new BudgetHandler(sink); using var client = new HttpClient(gate);
            await Pipeline(client, "DUMMY-NOT-A-REAL-KEY", CancellationToken.None);
            if (gate.Attempts != 4 || sink.Calls != 4 || !sink.SawTokenCap) throw new Exception();
            try { await client.PostAsync("https://generativelanguage.googleapis.com/v1beta/models/gemini-embedding-2:embedContent", new StringContent("{}")); throw new Exception(); }
            catch (InvalidOperationException) { if (sink.Calls != 4) throw new Exception(); }
        });
        await Check("foreign host rejected before transport", () => Denied("https://example.invalid/v1beta/models/" + Model + ":generateContent"));
        await Check("http rejected before transport", () => Denied("http://generativelanguage.googleapis.com/v1beta/models/" + Model + ":generateContent"));
        await Check("query rejected before transport", () => Denied("https://generativelanguage.googleapis.com/v1beta/models/" + Model + ":generateContent?key=DUMMY"));
        await Check("wrong model rejected before transport", () => Denied("https://generativelanguage.googleapis.com/v1beta/models/other:generateContent"));
        await Check("embedding cannot precede generation", () => Denied("https://generativelanguage.googleapis.com/v1beta/models/gemini-embedding-2:embedContent"));
        await Check("quota response causes one attempt without retry", async () => {
            var sink = new FakeHandler { Status = HttpStatusCode.TooManyRequests }; using var gate = new BudgetHandler(sink); using var client = new HttpClient(gate);
            try { await Pipeline(client, "DUMMY", CancellationToken.None); throw new Exception(); }
            catch (CVFlow.Application.AI.Exceptions.AIEngineException) { if (sink.Calls != 1 || gate.LastStatus != 429) throw new Exception(); }
        });
        await Check("web fixture complete review and actual scoring", async () => {
            var sink = new FakeHandler(); using var session = new SmokeSession(sink, "DUMMY", false);
            await session.Act("create"); await session.Act("analyze");
            if (session.Stage != "Review" || sink.Calls != 1) throw new Exception();
            await session.Act("confirm"); await session.Act("check");
            if (session.Stage != "Complete" || session.Result?.OverallScore != 100m || sink.Calls != 4 || session.Result.Requirements[0].Evidence != Program.Cv) throw new Exception();
            await session.Act("check");
            if (sink.Calls != 4) throw new Exception();
        });
        await Check("web cannot check without human confirmation", async () => {
            var sink = new FakeHandler(); using var session = new SmokeSession(sink, "DUMMY", false);
            await session.Act("create"); await session.Act("analyze"); await session.Act("check");
            if (session.Stage != "Review" || sink.Calls != 1) throw new Exception();
        });
        await Check("web repeated analyze cannot consume additional budget", async () => {
            var sink = new FakeHandler(); using var session = new SmokeSession(sink, "DUMMY", false);
            await session.Act("create"); await session.Act("analyze"); await session.Act("analyze");
            if (sink.Calls != 1 || session.Stage != "Review") throw new Exception();
        });
        await Check("web provider failure is terminal and not retryable", async () => {
            var sink = new FakeHandler { Status = HttpStatusCode.ServiceUnavailable }; using var session = new SmokeSession(sink, "DUMMY", false);
            await session.Act("create"); await session.Act("analyze"); await session.Act("analyze");
            if (sink.Calls != 1 || session.Stage != "Failed") throw new Exception();
        });
        Console.WriteLine($"OFFLINE PASS={pass} FAIL={fail}; LIVE=NOT_EXECUTED");
        return fail == 0 ? 0 : 1;
    }
}

public sealed class BudgetHandler(HttpMessageHandler transport) : DelegatingHandler(transport)
{
    private int attempts;
    public int Attempts => attempts;
    public int? LastStatus { get; private set; }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var uri = request.RequestUri ?? throw new InvalidOperationException();
        var expected = attempts < 2 ? Program.Model + ":generateContent" : "gemini-embedding-2:embedContent";
        if (attempts >= 4 || request.Method != HttpMethod.Post || uri.Scheme != "https" ||
            uri.Host != "generativelanguage.googleapis.com" || uri.Port != 443 ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            uri.AbsolutePath != "/v1beta/models/" + expected) throw new InvalidOperationException();
        if (attempts < 2)
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!;
            var generation = body["generationConfig"] ??= new JsonObject();
            generation["maxOutputTokens"] = 2048;
            generation["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = "low" };
            var original = request.Content;
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
            original.Dispose();
        }
        attempts++; // Count uncertain/failing sends too; never retry.
        var response = await base.SendAsync(request, ct);
        LastStatus = (int)response.StatusCode;
        return response;
    }
}

public sealed class FakeHandler : HttpMessageHandler
{
    public int Calls { get; private set; }
    public bool SawTokenCap { get; private set; }
    public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Calls++;
        var body = await request.Content!.ReadAsStringAsync(ct);
        if (Calls <= 2)
        {
            var generation = JsonNode.Parse(body)!["generationConfig"]!;
            SawTokenCap = generation["maxOutputTokens"]!.GetValue<int>() == 2048
                && generation["thinkingConfig"]!["thinkingLevel"]!.GetValue<string>() == "low"
                && generation["thinkingConfig"]!["thinkingBudget"] is null;
            if (!SawTokenCap) throw new InvalidOperationException();
        }
        var output = Calls == 1 ? "[{\"Category\":\"Technical\",\"Requirement\":\"C# ASP.NET APIs\",\"IsHardRequirement\":false}]"
            : "{\"FullName\":\"Synthetic Example\",\"Email\":\"synthetic@example.invalid\",\"Skills\":[\"C#\"]}";
        var json = Calls <= 2 ? JsonSerializer.Serialize(new { candidates = new[] { new { content = new { parts = new[] { new { text = output } } } } } })
            : JsonSerializer.Serialize(new { embedding = new { values = Enumerable.Repeat(0.1f, 768) } });
        return new HttpResponseMessage(Status) { Content = new StringContent(json) };
    }
}
