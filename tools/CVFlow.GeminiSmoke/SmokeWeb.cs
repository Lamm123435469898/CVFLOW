using System.Net;
using System.Security.Cryptography;
using CVFlow.Application.AI;
using CVFlow.Application.Marketplace;
using CVFlow.Application.Screening;
using CVFlow.Infrastructure.AI;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

internal static class SmokeWeb
{
    internal static async Task<int> Run(bool live)
    {
        var key = live ? Environment.GetEnvironmentVariable("Gemini__ApiKey") : "DUMMY";
        if (string.IsNullOrWhiteSpace(key) || (live && Environment.GetEnvironmentVariable("Gemini__Model") != Program.Model))
        { Console.WriteLine("BLOCKED: key missing or model mismatch."); return 2; }
        using var session = new SmokeSession(live ? new HttpClientHandler
            { AllowAutoRedirect = false, UseCookies = false, UseProxy = false } : new FakeHandler(), key, live);
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [], EnvironmentName = "Production" });
        builder.Configuration.Sources.Clear();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => {
            options.Listen(IPAddress.Loopback, 5088);
            options.Limits.MaxRequestBodySize = 0;
            options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(10);
        });
        await using var app = builder.Build();
        var capability = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        app.Use(async (context, next) => {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers["Content-Security-Policy"] = "default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            if (context.Request.Host.Value != "127.0.0.1:5088" ||
                context.Request.QueryString.HasValue ||
                (context.Request.Headers["Sec-Fetch-Site"].ToString() is "cross-site"))
            { context.Response.StatusCode = 403; return; }
            if (context.Request.Method == "POST" &&
                (context.Request.Headers.Origin != "http://127.0.0.1:5088" ||
                 context.Request.Headers["X-Smoke-Session"] != capability ||
                 context.Request.ContentLength is > 0 || context.Request.Headers.ContainsKey("Transfer-Encoding")))
            { context.Response.StatusCode = 403; return; }
            await next();
        });
        app.MapGet("/", () => Results.Content(Page, "text/html; charset=utf-8"));
        app.MapGet("/ui.js", () => Results.Content(Script, "text/javascript; charset=utf-8"));
        app.MapGet("/ui.css", () => Results.Content(Style, "text/css; charset=utf-8"));
        app.MapGet("/session", () => Results.Json(new { capability, live, model = Program.Model, jd = SmokeSession.Jd, cv = Program.Cv }));
        app.MapGet("/state", async () => Results.Json(await session.Read()));
        app.MapPost("/action/{action}", async (string action) => Results.Json(await session.Act(action)));
        Console.WriteLine($"SYNTHETIC REVIEW UI http://127.0.0.1:5088 ; provider={(live ? "LIVE" : "FAKE")} ; maximum 4 sends ; no database ; Ctrl+C to stop.");
        try { await app.RunAsync(); return 0; }
        catch { Console.WriteLine("WEB_STOPPED_OR_FAILED: no automatic recovery."); return 1; }
    }

    private const string Page = """
<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>CVFlow · AI acceptance</title><link rel="stylesheet" href="/ui.css"><script src="/ui.js" defer></script></head>
<body><main><p class="tag">CVFLOW / LOCAL AI ACCEPTANCE</p><h1>Từ JD đến minh chứng CV</h1><p>Phiên nghiệm thu riêng. JD và CV giả cố định; không đăng tin, không nộp hồ sơ, không lưu database. Đây không phải tài khoản Recruiter/Candidate thật.</p><p id="provider"></p><section><h2>1. Tạo JD mẫu</h2><pre id="jd"></pre><button id="create">Tạo bản nháp trong RAM</button><button id="analyze" disabled>Phân tích JD bằng AI</button></section>
<section><h2>2. Recruiter duyệt tiêu chí</h2><p id="requirement">Chưa phân tích.</p><p>Tiêu chí được duyệt là tiêu chí mềm cho lượt thử này. AI không quyết định tuyển dụng.</p><button id="confirm" disabled>Tôi duyệt tiêu chí này</button></section>
<section><h2>3. Kiểm tra CV giả</h2><pre id="cv"></pre><p>Không tải CV thật vào trang này. Nội dung mẫu có sẵn thay cho upload/parser.</p><button id="check" disabled>Kiểm tra CV mẫu · tối đa 3 request</button></section>
<section aria-live="polite"><h2>Kết quả</h2><p id="status">Đang tải…</p><p id="score"></p><p id="evidence"></p><p>Điểm /100 là độ tương đồng ngữ nghĩa, không phải % đáp ứng tiêu chí hay xác suất được tuyển.</p><pre id="receipt"></pre></section><p>Không tự retry. Reload không tạo thêm ngân sách; khởi động lại công cụ là một phiên có phí mới. Dừng bằng Ctrl+C ở terminal.</p></main></body></html>
""";
    private const string Script = """
'use strict';
let session; const buttons=['create','analyze','confirm','check'];
const el=id=>document.getElementById(id);
function render(s){
  const stages={create:'Ready',analyze:'Draft',confirm:'Review',check:'Confirmed'};
  for(const id of buttons) el(id).disabled=s.stage!==stages[id];
  el('status').textContent=`Trạng thái: ${s.stage} · Request: ${s.requestsAttempted}/4 · HTTP: ${s.lastHttpStatus??'—'} · ${s.outcome}`;
  el('requirement').textContent=s.requirement||'Chưa phân tích.';
  el('score').textContent=s.result?`Điểm tương đồng: ${s.result.overallScore??'Không có'}/100`:'';
  el('evidence').textContent=s.result?.requirements?.[0]?.evidence?`Minh chứng CV: ${s.result.requirements[0].evidence}`:'';
  el('receipt').textContent=JSON.stringify({stage:s.stage,requestsAttempted:s.requestsAttempted,lastHttpStatus:s.lastHttpStatus,outcome:s.outcome,syntheticOnly:true,databaseUsed:false,qualityReviewed:false,persisted:false,observedUtc:s.observedUtc},null,2);
}
async function act(action){
  for(const id of buttons) el(id).disabled=true;
  el('status').textContent='Đang xử lý; không bấm lại hoặc chạy phiên khác…';
  try{const r=await fetch('/action/'+action,{method:'POST',headers:{'X-Smoke-Session':session.capability}});if(!r.ok)throw Error();render(await r.json());}
  catch{el('status').textContent='Không xác nhận được kết quả. Không tự retry; tải lại trang chỉ để xem trạng thái.';}
}
async function init(){
  try{session=await (await fetch('/session')).json();el('provider').textContent=`Provider: ${session.live?'GEMINI THẬT · CÓ THỂ PHÁT SINH PHÍ':'FAKE / OFFLINE'} · ${session.model}`;el('jd').textContent=session.jd;el('cv').textContent=session.cv;
  render(await (await fetch('/state')).json());for(const id of buttons)el(id).addEventListener('click',()=>act(id));}
  catch{el('status').textContent='Không tải được phiên. Dừng và kiểm tra terminal.';}
}init();
""";
    private const string Style = """
:root{font-family:system-ui,sans-serif;color:#17302b;background:#f1f5f2}body{margin:0}main{max-width:850px;margin:48px auto;padding:0 22px}h1{font-size:clamp(30px,5vw,46px);letter-spacing:-1px}.tag{letter-spacing:2px;font-size:12px;color:#426f60}section{background:white;border:1px solid #d8e5df;border-radius:16px;padding:24px;margin:20px 0}h2{font-size:20px;margin-top:0}p{line-height:1.6;overflow-wrap:anywhere}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:#f3f7f5;padding:16px;border-radius:8px;font-size:13px}button{font:inherit;background:#195a46;color:white;border:0;border-radius:8px;padding:12px 16px;margin:6px 6px 0 0;cursor:pointer}button:disabled{background:#e1e9e5;color:#687b72;cursor:default}#score{font-size:26px;font-weight:700}#provider{font-weight:600}
""";
}

internal sealed class SmokeSession : IDisposable
{
    internal const string Jd = "SYNTHETIC JD ONLY: fictional API developer. The single requirement is experience developing C# ASP.NET APIs. Extract only this requirement.";
    private readonly SemaphoreSlim mutex = new(1, 1);
    private readonly BudgetHandler gate;
    private readonly HttpClient client;
    private readonly GeminiAIService ai;
    private readonly PrivateCvEvaluator evaluator;
    private readonly bool live;
    internal string Stage { get; private set; } = "Ready";
    internal CvCheckResult? Result { get; private set; }
    private string? requirement;
    private string outcome = "NOT_STARTED";
    internal SmokeSession(HttpMessageHandler transport, string key, bool live)
    {
        this.live = live;
        gate = new BudgetHandler(transport);
        client = new HttpClient(gate) { Timeout = TimeSpan.FromSeconds(45) };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["Gemini:ApiKey"] = key, ["Gemini:Model"] = Program.Model }).Build();
        ai = new GeminiAIService(client, config);
        evaluator = new PrivateCvEvaluator(ai, new GeminiEmbeddingService(client, config),
            new ResumeTextChunker(), new HardFilterEngine(), new CandidateScoringEngine());
    }
    private object Snapshot() => new { stage = Stage, requirement, result = Result,
        requestsAttempted = gate.Attempts, lastHttpStatus = gate.LastStatus, outcome,
        live, observedUtc = DateTimeOffset.UtcNow };
    internal async Task<object> Read()
    { await mutex.WaitAsync(); try { return Snapshot(); } finally { mutex.Release(); } }
    internal async Task<object> Act(string action)
    {
        // Single session and serialized transitions: repeated/concurrent clicks cannot spend extra calls.
        await mutex.WaitAsync();
        try
        {
            using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(120));
            if (action == "create" && Stage == "Ready") { Stage = "Draft"; outcome = "SYNTHETIC_DRAFT_CREATED"; }
            else if (action == "analyze" && Stage == "Draft")
            {
                var extracted = await ai.ExtractJobRequirementsAsync(Jd, budget.Token);
                if (extracted.Requirements.Count != 1 || extracted.Requirements[0].Requirement.Length > 2000) throw new FormatException();
                requirement = extracted.Requirements[0].Requirement;
                Stage = "Review"; outcome = "HUMAN_REVIEW_REQUIRED";
            }
            else if (action == "confirm" && Stage == "Review") { Stage = "Confirmed"; outcome = "SOFT_CRITERION_CONFIRMED"; }
            else if (action == "check" && Stage == "Confirmed")
            {
                if (new ResumeTextChunker().ChunkText(Program.Cv).Count != 1) throw new FormatException();
                var job = new PublicJob(Guid.NewGuid(), "Fictional API developer", null, Jd, 1, 1, DateTimeOffset.UtcNow,
                    [new PublicRequirement(Guid.NewGuid(), "Technical", requirement!, false, null, null, null)]);
                Result = await evaluator.EvaluateAsync(Program.Cv, job, budget.Token);
                if (gate.Attempts != 4 || Result.Requirements.Count != 1 || Result.OverallScore is null) throw new FormatException();
                Stage = "Complete"; outcome = "SCORING_COMPLETE_QUALITY_UNREVIEWED";
                Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(new { result = outcome, requestsAttempted = gate.Attempts,
                    lastHttpStatus = gate.LastStatus, model = Program.Model, syntheticOnly = true, databaseUsed = false,
                    persisted = false, qualityReviewed = false, observedUtc = DateTimeOffset.UtcNow }));
            }
        }
        catch (OperationCanceledException) { Stage = "Failed"; outcome = "CANCELLED_OR_TIMEOUT_UNCERTAIN"; }
        catch (FormatException) { Stage = "Failed"; outcome = "INVALID_PROVIDER_SCHEMA"; }
        catch { Stage = "Failed"; outcome = "PROVIDER_OR_VALIDATION_FAILURE"; }
        finally { mutex.Release(); }
        return await Read();
    }
    public void Dispose() { client.Dispose(); mutex.Dispose(); }
}
