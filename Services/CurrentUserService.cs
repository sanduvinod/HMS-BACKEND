using System;
using Microsoft.AspNetCore.Http;
using HMS.Application.Common.Interfaces;
using HMS.Application.Security;

namespace HMS.API.Services;

public class CurrentUserService : ICurrentUserService
{
    private readonly RequestAccess _access;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(RequestAccess access, IHttpContextAccessor httpContextAccessor)
    {
        _access = access;
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? UserId => _access.Current?.UserId;
    public string? Username => _access.Current?.Username;
    public Guid? HospitalId => _access.Current?.HospitalId;
    public bool IsPlatformAdmin => _access.Current?.IsPlatformAdmin == true;
    public bool Has(string permission) => _access.Current?.Has(permission) == true;
    public string? IpAddress => _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
}
