using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace HMS.API.Security;

public sealed partial class CorrelationIdMiddleware
{
    public const string Header = "X-Correlation-Id";
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    [GeneratedRegex("^[A-Za-z0-9._-]{8,64}$")]
    private static partial Regex Token();

    public static string Resolve(string? supplied) => supplied is not null && Token().IsMatch(supplied) ? supplied : Guid.NewGuid().ToString("N");

    public async Task InvokeAsync(HttpContext context)
    {
        var id = Resolve(context.Request.Headers[Header].ToString());
        context.TraceIdentifier = id;
        context.Response.OnStarting(() => { context.Response.Headers[Header] = id; return Task.CompletedTask; });
        using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = id }))
            await _next(context);
    }
}
