using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using HMS.Application.Common;
using HMS.Application.Security;

namespace HMS.API.Security;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowDuringPasswordChangeAttribute : Attribute { }

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AllowWhenSubscriptionExpiredAttribute : Attribute { }

public sealed class AccessGateMiddleware
{
    private readonly RequestDelegate _next;
    public AccessGateMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, RequestAccess access)
    {
        var snapshot = access.Current;
        if (snapshot != null)
        {
            var endpoint = context.GetEndpoint();
            if (snapshot.MustChangePassword && endpoint?.Metadata.GetMetadata<AllowDuringPasswordChangeAttribute>() == null)
            {
                await Write(context, 403, "PASSWORD_CHANGE_REQUIRED", "Change your temporary password before continuing.");
                return;
            }
            if (snapshot.SubscriptionExpired && endpoint?.Metadata.GetMetadata<AllowWhenSubscriptionExpiredAttribute>() == null)
            {
                await Write(context, 403, SubscriptionRules.ExpiredCode, SubscriptionRules.ExpiredMessage);
                return;
            }
        }
        await _next(context);
    }

    internal static Task Write(HttpContext context, int status, string code, string message)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        return context.Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(new { code, message }));
    }
}

public sealed class AppExceptionMiddleware
{
    private static readonly System.Text.Json.JsonSerializerOptions Json = new(System.Text.Json.JsonSerializerDefaults.Web);
    private readonly RequestDelegate _next;
    private readonly ILogger<AppExceptionMiddleware> _logger;

    public AppExceptionMiddleware(RequestDelegate next, ILogger<AppExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (AppException ex) when (!context.Response.HasStarted)
        {
            if (ex.Payload == null)
            {
                await AccessGateMiddleware.Write(context, ex.StatusCode, ex.Code, ex.Message);
                return;
            }
            var body = System.Text.Json.JsonSerializer.SerializeToNode(ex.Payload, Json)!.AsObject();
            body["code"] = ex.Code;
            body["message"] = ex.Message;
            context.Response.StatusCode = ex.StatusCode;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(body, Json));
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException) when (!context.Response.HasStarted)
        {
            await AccessGateMiddleware.Write(context, 409, "CONCURRENT_CHANGE", "This record was changed by someone else at the same moment. Reload it and try again.");
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException ex) when (!context.Response.HasStarted
            && ex.InnerException is Npgsql.PostgresException { SqlState: "23505" or "23503" } pg)
        {
            _logger.LogWarning("Constraint {Constraint} rejected {Method} {Path}", pg.ConstraintName, context.Request.Method, context.Request.Path);
            if (pg.SqlState == "23505")
                await AccessGateMiddleware.Write(context, 409, "DUPLICATE", "A record with the same number or code already exists.");
            else
                await AccessGateMiddleware.Write(context, 409, "REFERENCE_INVALID", "A referenced record does not exist in this hospital, or the record is still in use.");
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException ex) when (!context.Response.HasStarted
            && ex.InnerException is Npgsql.PostgresException { SqlState: "23514", ConstraintName: "CK_Employees_IdentityAndBankRequired" })
        {
            await AccessGateMiddleware.Write(context, 400, "STAFF_DETAILS_REQUIRED",
                "This staff member's Aadhaar, PAN and bank details are incomplete. Open Employees → Edit, complete them, then try again.");
        }
        catch (Exception ex) when (!context.Response.HasStarted && ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Unhandled error for {Method} {Path}", context.Request.Method, context.Request.Path);
            await AccessGateMiddleware.Write(context, 500, "SERVER_ERROR", "Something went wrong. Try again or contact support.");
        }
    }
}
