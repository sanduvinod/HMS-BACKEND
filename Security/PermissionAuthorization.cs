using System.Linq;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using HMS.Application.Security;

namespace HMS.API.Security;

public sealed class PermissionRequirement : IAuthorizationRequirement
{
    public PermissionRequirement(string code) => Code = code;
    public string Code { get; }
}

public sealed class PlatformAdminRequirement : IAuthorizationRequirement { }

public sealed class AnyPermissionRequirement : IAuthorizationRequirement
{
    public AnyPermissionRequirement(IReadOnlyList<string> codes) => Codes = codes;
    public IReadOnlyList<string> Codes { get; }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequirePermissionAnyAttribute : AuthorizeAttribute, IAuthorizationRequirementData
{
    public RequirePermissionAnyAttribute(params string[] codes)
    {
        if (codes.Length == 0) throw new ArgumentException("List at least one permission.", nameof(codes));
        foreach (var code in codes)
            if (!PermissionCatalog.Contains(code))
                throw new ArgumentException($"'{code}' is not in the permission catalogue.", nameof(codes));
        Codes = codes;
    }

    public IReadOnlyList<string> Codes { get; }

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => new[] { new AnyPermissionRequirement(Codes) };
}

public sealed class AnyPermissionHandler : AuthorizationHandler<AnyPermissionRequirement>
{
    private readonly RequestAccess _access;
    public AnyPermissionHandler(RequestAccess access) => _access = access;

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AnyPermissionRequirement requirement)
    {
        if (requirement.Codes.Any(c => _access.Current?.Has(c) == true))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute : AuthorizeAttribute, IAuthorizationRequirementData
{
    public RequirePermissionAttribute(string code)
    {
        if (!PermissionCatalog.Contains(code))
            throw new ArgumentException($"'{code}' is not in the permission catalogue.", nameof(code));
        Code = code;
    }

    public string Code { get; }

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => new[] { new PermissionRequirement(Code) };
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequirePlatformAdminAttribute : AuthorizeAttribute, IAuthorizationRequirementData
{
    public IEnumerable<IAuthorizationRequirement> GetRequirements() => new[] { new PlatformAdminRequirement() };
}

public sealed class PlatformPermissionRequirement : IAuthorizationRequirement
{
    public PlatformPermissionRequirement(IReadOnlyList<string> codes) => Codes = codes;
    public IReadOnlyList<string> Codes { get; }
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequirePlatformPermissionAttribute : AuthorizeAttribute, IAuthorizationRequirementData
{
    public RequirePlatformPermissionAttribute(params string[] codes)
    {
        if (codes.Length == 0) throw new ArgumentException("List at least one platform permission.", nameof(codes));
        foreach (var code in codes)
            if (!PlatformPermissions.IsKnownPermission(code))
                throw new ArgumentException($"'{code}' is not a platform permission.", nameof(codes));
        Codes = codes;
    }

    public IReadOnlyList<string> Codes { get; }

    public IEnumerable<IAuthorizationRequirement> GetRequirements() => new[] { new PlatformPermissionRequirement(Codes) };
}

public sealed class PlatformPermissionHandler : AuthorizationHandler<PlatformPermissionRequirement>
{
    private readonly RequestAccess _access;
    public PlatformPermissionHandler(RequestAccess access) => _access = access;

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PlatformPermissionRequirement requirement)
    {
        if (requirement.Codes.Any(c => _access.Current?.HasPlatform(c) == true))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    private readonly RequestAccess _access;
    public PermissionHandler(RequestAccess access) => _access = access;

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (_access.Current?.Has(requirement.Code) == true)
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

public sealed class PlatformAdminHandler : AuthorizationHandler<PlatformAdminRequirement>
{
    private readonly RequestAccess _access;
    public PlatformAdminHandler(RequestAccess access) => _access = access;

    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PlatformAdminRequirement requirement)
    {
        if (_access.Current?.IsPlatformAdmin == true)
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
