using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class User : BaseEntity
{
    public Guid? HospitalId { get; set; }
    public string Username { get; set; }
    public string? FullName { get; set; }
    public string Email { get; set; }
    public string? Phone { get; set; }
    public string PasswordHash { get; set; }
    public string SecurityStamp { get; set; }
    public bool IsPlatformAdmin { get; set; }
    public string? PlatformRole { get; set; }
    public string? PlatformPermissionsJson { get; set; }
    public bool MustChangePassword { get; set; }
    public bool IsActive { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
    /// <summary>Consecutive failed sign-ins; kept in the database so the lockout survives restarts and is shared by every API instance.</summary>
    public int FailedLoginCount { get; set; }
    public DateTime? LockedUntilUtc { get; set; }
    public DateTime? PasswordChangedAtUtc { get; set; }
    public string? PasswordResetToken { get; set; }
    public DateTime? PasswordResetTokenExpiresAtUtc { get; set; }

    public Hospital? Hospital { get; set; }
    public Employee? Employee { get; set; }
    public System.Collections.Generic.ICollection<UserRole> Roles { get; set; }
}
