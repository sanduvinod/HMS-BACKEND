using HMS.API.Common;
using HMS.API.Hubs;
using HMS.API.Security;
using HMS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

if (args.Length > 0 && args[0] == "migrate")
    return await DatabaseMigrator.RunAsync();

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDatabase(builder.Configuration);

builder.Services.AddApplicationServices();

builder.Services.AddJwtAuthentication(builder.Configuration);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
        if (origins == null || origins.Length == 0) origins = new[] { "http://localhost:4200", "http://127.0.0.1:4200" };
        policy.WithOrigins(origins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services.AddMemoryCache();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    var maxConcurrent = builder.Configuration.GetValue("Overload:MaxConcurrentRequests", 0);
    if (maxConcurrent > 0)
    {
        var queue = builder.Configuration.GetValue("Overload:QueueLimit", maxConcurrent);
        o.GlobalLimiter = System.Threading.RateLimiting.PartitionedRateLimiter.Create<Microsoft.AspNetCore.Http.HttpContext, string>(ctx =>
            ctx.Request.Path.StartsWithSegments("/health")
                ? System.Threading.RateLimiting.RateLimitPartition.GetNoLimiter("health")
                : System.Threading.RateLimiting.RateLimitPartition.GetConcurrencyLimiter("requests", _ => new System.Threading.RateLimiting.ConcurrencyLimiterOptions
                { PermitLimit = maxConcurrent, QueueLimit = queue, QueueProcessingOrder = System.Threading.RateLimiting.QueueProcessingOrder.OldestFirst }));
    }
    o.OnRejected = async (ctx, ct) =>
    {
        if (ctx.Lease.TryGetMetadata(System.Threading.RateLimiting.MetadataName.RetryAfter, out var retry)) ctx.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retry.TotalSeconds)).ToString();
        else ctx.HttpContext.Response.Headers.RetryAfter = "2";
        var authPolicy = ctx.HttpContext.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>()?.PolicyName == "auth";
        if (!authPolicy) ctx.HttpContext.Response.StatusCode = 503;
        ctx.HttpContext.Response.ContentType = "application/json";
        await ctx.HttpContext.Response.WriteAsync("{\"code\":\"SERVER_BUSY\",\"message\":\"The server is busy. Please try again in a moment.\"}", ct);
    };
    var perMinute = builder.Configuration.GetValue("RateLimit:AuthPerMinute", 60);
    o.AddPolicy("auth", ctx => System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new System.Threading.RateLimiting.FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
if (builder.Configuration.GetValue<bool>("Proxy:TrustForwardedHeaders"))
    builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
        o.KnownNetworks.Clear(); o.KnownProxies.Clear();
    });

builder.Services.AddSingleton<DatabaseReadyCheck>();
builder.Services.AddHealthChecks().Add(new HealthCheckRegistration("database",
    sp => sp.GetRequiredService<DatabaseReadyCheck>(), HealthStatus.Unhealthy, new[] { "ready" }));

builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter()));
builder.Services.AddSwaggerDocumentation();

var app = builder.Build();
if (app.Configuration.GetValue<bool>("Proxy:TrustForwardedHeaders")) app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment() && app.Configuration.GetValue("Email:DevLogOnly", true))
    app.Logger.LogWarning("Email:DevLogOnly is on: emails are NOT sent. Set Email:DevLogOnly=false and configure Email:Smtp to deliver password-reset and temporary-password emails.");

if (!app.Environment.IsDevelopment() && (app.Configuration["AllowedHosts"] ?? "*").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Contains("*"))
    app.Logger.LogWarning("AllowedHosts is \"*\": any Host header is accepted. Set AllowedHosts to your API domain(s), separated by semicolons.");

await app.InitializeDatabaseAsync();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled", false))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.Use(async (context, next) =>
{
    if (context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpResponseBodyFeature>() is { } feature && !feature.Writer.CanGetUnflushedBytes)
    {
        context.Features.Set<Microsoft.AspNetCore.Http.Features.IHttpResponseBodyFeature>(
            new Microsoft.AspNetCore.Http.StreamResponseBodyFeature(context.Response.Body));
    }
    await next();
});

app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        var h = context.Response.Headers;
        h["X-Content-Type-Options"] = "nosniff";
        h["X-Frame-Options"] = "DENY";
        h["Referrer-Policy"] = "strict-origin-when-cross-origin";
        h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        if (context.Request.IsHttps) h["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
        if (!context.Request.Path.StartsWithSegments("/swagger")) h["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
        return Task.CompletedTask;
    });
    await next();
});

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<AppExceptionMiddleware>();
app.UseRouting();
app.UseCors("AllowFrontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<AccessGateMiddleware>();
app.UseAuthorization();

app.MapControllers();
static Task WriteHealthStatus(HttpContext context, HealthReport report)
{
    context.Response.ContentType = "application/json";
    context.Response.Headers["Cache-Control"] = "no-store";
    return context.Response.WriteAsync("{\"status\":\"" + report.Status + "\"}");
}
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false, ResponseWriter = WriteHealthStatus }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = r => r.Tags.Contains("ready"), ResponseWriter = WriteHealthStatus }).AllowAnonymous();
app.MapHub<QueueHub>("/hubs/queue");
app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous();

app.Run();
return 0;

public partial class Program { }
