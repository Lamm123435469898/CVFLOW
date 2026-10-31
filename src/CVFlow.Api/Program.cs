using System;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using CVFlow.Application.Jobs;
using CVFlow.Application.Auth;
using CVFlow.Api.Auth;
using CVFlow.Api.Configuration;
using CVFlow.Infrastructure;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers(options => options.Filters.Add<RecruitmentAccessExceptionFilter>());
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddSingleton(builder.Configuration.GetSection("Marketplace").Get<CVFlow.Application.Marketplace.MarketplaceOptions>()
    ?? new CVFlow.Application.Marketplace.MarketplaceOptions());
builder.Services.AddScoped<CVFlow.Api.Controllers.MarketplaceErrorFilter>();
builder.Services.AddSingleton(builder.Configuration.GetSection("AccountActions").Get<AccountActionOptions>() ?? new AccountActionOptions());
var providerBudget = builder.Configuration.GetSection("ProviderBudget").Get<CVFlow.Infrastructure.AI.ProviderBudgetOptions>() ?? new CVFlow.Infrastructure.AI.ProviderBudgetOptions();
providerBudget.ValidateRollout(builder.Configuration.GetValue("Workers:Enabled", true));
builder.Services.AddSingleton(providerBudget);
builder.Services.AddRateLimiter(CVFlow.Api.Marketplace.MarketplaceRateLimiting.Configure);

// Infrastructure and Application DI
var connectionString = DatabaseConnectionStringResolver.Resolve(builder.Configuration);
builder.Services.AddInfrastructure(connectionString);
builder.Services.Configure<CVFlow.Infrastructure.Storage.StorageSettings>(builder.Configuration.GetSection("Storage"));
var interviewTokenOptions = builder.Configuration.GetSection("InterviewToken").Get<CVFlow.Application.Interviews.InterviewTokenOptions>() 
    ?? new CVFlow.Application.Interviews.InterviewTokenOptions();
builder.Services.AddSingleton(interviewTokenOptions);
builder.Services.AddScoped<JobService>();
builder.Services.AddScoped<CVFlow.Application.Jobs.Analysis.AnalyzeJobDescriptionService>();
builder.Services.AddScoped<CVFlow.Application.Jobs.Requirements.IJobRequirementService, CVFlow.Application.Jobs.Requirements.JobRequirementService>();
builder.Services.AddScoped<CVFlow.Application.Resumes.IUploadResumeService, CVFlow.Application.Resumes.UploadResumeService>();
builder.Services.AddScoped<CVFlow.Application.Screening.IStartScreeningService, CVFlow.Application.Screening.StartScreeningService>();
builder.Services.AddScoped<CVFlow.Application.Interfaces.ICandidateDecisionService, CVFlow.Application.Decisions.CandidateDecisionService>();

builder.Services.Configure<CVFlow.Infrastructure.Automation.N8nOptions>(builder.Configuration.GetSection(CVFlow.Infrastructure.Automation.N8nOptions.SectionName));
builder.Services.Configure<CVFlow.Application.Interviews.InterviewDispatchOptions>(builder.Configuration.GetSection(CVFlow.Application.Interviews.InterviewDispatchOptions.SectionName));

// Explicit local acceptance can inspect APIs without consuming existing queues.
// Default preserves the pre-extension runtime contract; local setup must opt out.
if (builder.Configuration.GetValue("Workers:Enabled", true))
{
    builder.Services.AddHostedService<CVFlow.Api.Workers.AIProcessingWorker>();
    builder.Services.AddHostedService<CVFlow.Api.Workers.ResumeProcessingWorker>();
    builder.Services.AddHostedService<CVFlow.Api.Workers.ScreeningProcessingWorker>();
    builder.Services.AddHostedService<CVFlow.Api.Workers.InterviewOutboxDispatcherWorker>();
    builder.Services.AddHostedService<CVFlow.Api.Workers.WebhookRetentionWorker>();
}

// ─── Authentication: JWT Settings ─────────────────────────────────────────
// Configuration key: JwtSettings:Secret
// Must be supplied via environment variable or user secrets — never committed.
// Application fails clearly at startup if missing or too short (enforced by JwtTokenGenerator constructor).
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection(JwtSettings.SectionName));

// ─── Current User ──────────────────────────────────────────────────────────
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();

// ─── JWT Bearer Middleware ─────────────────────────────────────────────────
var jwtSection = builder.Configuration.GetSection(JwtSettings.SectionName);
var secret = jwtSection["Secret"];
var issuer = jwtSection["Issuer"];
var audience = jwtSection["Audience"];

if (string.IsNullOrWhiteSpace(secret))
    throw new InvalidOperationException(
        "JWT signing secret is not configured. Set 'JwtSettings:Secret' via environment variable or user secrets.");

if (Encoding.UTF8.GetByteCount(secret) < 32)
    throw new InvalidOperationException(
        "JWT signing secret is too short. It must be at least 32 bytes for HMAC-SHA256.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false; // Preserve raw JWT claim names, including "sub"
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = AccountBearerValidation.ValidateAsync
        };
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),

            ValidateIssuer = true,
            ValidIssuer = issuer,

            ValidateAudience = true,
            ValidAudience = audience,

            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30), // Minimal clock skew — do not disable lifetime validation

            // Canonical sub claim — preserved as "sub" because MapInboundClaims = false
            NameClaimType = "sub",
            RoleClaimType = System.Security.Claims.ClaimTypes.Role
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();
app.UseMiddleware<CVFlow.Api.Security.ApiSecurityHeaders>();
app.UseDefaultFiles();
app.UseStaticFiles();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseExceptionHandler(errorApp =>
    {
        errorApp.Run(async context =>
        {
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("An internal server error occurred.");
        });
    });
}

app.UseHttpsRedirection();
// Fail closed before controller activation/storage/provider resolution on an uninstalled extension.
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    var marketplacePath = path.StartsWithSegments("/api/public/jobs") || path.StartsWithSegments("/api/candidate") ||
        path.StartsWithSegments("/api/marketplace") || path.Equals("/api/auth/register-candidate");
    if (marketplacePath && !context.RequestServices.GetRequiredService<CVFlow.Application.Marketplace.MarketplaceOptions>().Enabled)
    {
        context.Response.StatusCode = 503;
        await context.Response.WriteAsJsonAsync(new { error = "Marketplace chưa được bật." });
        return;
    }
    await next();
});

// ─── Middleware order: Authentication BEFORE Authorization ─────────────────
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));
app.MapFallback("{*path:nonfile}", async (HttpContext context) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }

    context.Response.ContentType = "text/html; charset=utf-8";
    await context.Response.SendFileAsync(
        Path.Combine(app.Environment.WebRootPath ?? "wwwroot", "index.html"),
        context.RequestAborted);
});

app.Run();

// Required for WebApplicationFactory integration testing
public partial class Program { }
