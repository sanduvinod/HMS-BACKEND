using System;

namespace HMS.Application.Common;

public class AppException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }

    public AppException(int statusCode, string code, string message) : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public object? Payload { get; }

    private AppException(int statusCode, string code, string message, object? payload) : this(statusCode, code, message)
        => Payload = payload;

    public static AppException Http(int statusCode, object? body = null)
    {
        string? Read(string name) => body?.GetType().GetProperty(name)?.GetValue(body)?.ToString();
        var code = Read("code") ?? statusCode switch
        {
            400 => "VALIDATION_FAILED",
            401 => "UNAUTHENTICATED",
            403 => "FORBIDDEN",
            404 => "NOT_FOUND",
            409 => "CONFLICT",
            _ => "ERROR"
        };
        var message = Read("message") ?? (statusCode == 403 ? "You do not have access to this action." : "The request could not be completed.");
        return new AppException(statusCode, code, message, body);
    }

    public static AppException NotFound(string message) => new(404, "NOT_FOUND", message);
    public static AppException Invalid(string message) => new(400, "VALIDATION_FAILED", message);
    public static AppException Conflict(string code, string message) => new(409, code, message);
    public static AppException Forbidden(string message) => new(403, "FORBIDDEN", message);
}
