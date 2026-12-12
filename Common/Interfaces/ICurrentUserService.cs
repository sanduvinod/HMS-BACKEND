using System;

namespace HMS.Application.Common.Interfaces;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Username { get; }
    Guid? HospitalId { get; }
    bool IsPlatformAdmin { get; }
    bool Has(string permission);
    string? IpAddress { get; }
}
