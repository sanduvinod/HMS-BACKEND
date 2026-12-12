using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace HMS.Application.Security;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, string? requiredPortal = null, CancellationToken ct = default);
    Task<LoginResponse> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default);
    Task<RefreshResponse> RefreshAsync(System.Security.Claims.ClaimsPrincipal principal, CancellationToken ct = default);
    Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default);
    Task<ResetPasswordResponse> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);
    Task<PlatformBrandingDto> GetPlatformBrandingAsync(CancellationToken ct = default);
    AccessProfileDto CurrentProfile();
}

public sealed class AuthService : IAuthService
{
    public const int MinimumPasswordLength = PasswordPolicy.MinimumLength;
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutPeriod = TimeSpan.FromMinutes(15);

    private sealed class FailedLogins { public int Count; public DateTime? LockedUntilUtc; }
    private readonly IMemoryCache _cache;
    private static string? _dummyHash;

    private readonly IAppDbContext _db;
    private readonly IPasswordService _passwords;
    private readonly IJwtService _jwt;
    private readonly IAccessSnapshotLoader _loader;
    private readonly RequestAccess _requestAccess;
    private readonly IAuditLog _audit;
    private readonly IEmailService _email;

    public AuthService(IAppDbContext db, IPasswordService passwords, IJwtService jwt, IAccessSnapshotLoader loader,
        RequestAccess requestAccess, IAuditLog audit, IEmailService email, IMemoryCache cache)
    {
        _db = db;
        _passwords = passwords;
        _jwt = jwt;
        _loader = loader;
        _requestAccess = requestAccess;
        _audit = audit;
        _email = email;
        _cache = cache;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, string? requiredPortal = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            throw AppException.Invalid("Username and password are required.");

        var username = request.Username.Trim().ToLowerInvariant();
        var lockKey = "login-fail:" + username;
        var user = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.Username.ToLower() == username, ct);

        // A real account's lockout lives in the database (shared by every API instance, survives restarts).
        // A name that does not exist is counted in memory only, so the answer looks the same either way.
        DateTime? lockedUntil = user != null
            ? user.LockedUntilUtc
            : (_cache.TryGetValue(lockKey, out FailedLogins? known) ? known!.LockedUntilUtc : null);
        if (lockedUntil is { } until && until > DateTime.UtcNow)
        {
            var mins = Math.Max(1, (int)Math.Ceiling((until - DateTime.UtcNow).TotalMinutes));
            throw new AppException(429, "ACCOUNT_LOCKED", $"Too many failed sign-in attempts. Try again in {mins} minute{(mins == 1 ? "" : "s")}.");
        }
        if (user is { LockedUntilUtc: not null })
        {
            // The lockout has run out: start counting again from zero.
            var id = user.Id;
            await _db.Users.IgnoreQueryFilters().Where(u => u.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.FailedLoginCount, 0).SetProperty(u => u.LockedUntilUtc, (DateTime?)null), ct);
            user.FailedLoginCount = 0; user.LockedUntilUtc = null;
        }

        var hashToCheck = user?.PasswordHash ?? (_dummyHash ??= _passwords.HashPassword(Guid.NewGuid().ToString("N")));
        var passwordOk = _passwords.VerifyPassword(request.Password, hashToCheck);
        if (user == null || !passwordOk)
        {
            _audit.Record("auth.login_failed", nameof(User), user?.Id.ToString(), new { Username = username },
                hospitalId: user?.HospitalId, actorUserId: user?.Id);
            await _db.SaveChangesAsync(ct);
            bool nowLocked;
            if (user != null)
            {
                var id = user.Id;
                var lockUntil = DateTime.UtcNow.Add(LockoutPeriod);
                // One atomic statement: two parallel wrong passwords cannot both read the same count.
                await _db.Users.IgnoreQueryFilters().Where(u => u.Id == id)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(u => u.LockedUntilUtc, u => u.FailedLoginCount + 1 >= MaxFailedAttempts ? lockUntil : u.LockedUntilUtc)
                        .SetProperty(u => u.FailedLoginCount, u => u.FailedLoginCount + 1), ct);
                nowLocked = await _db.Users.IgnoreQueryFilters().AsNoTracking().AnyAsync(u => u.Id == id && u.LockedUntilUtc != null && u.LockedUntilUtc > DateTime.UtcNow, ct);
            }
            else
            {
                var fails = _cache.Get<FailedLogins>(lockKey) ?? new FailedLogins();
                fails.Count++;
                if (fails.Count >= MaxFailedAttempts) fails.LockedUntilUtc = DateTime.UtcNow.Add(LockoutPeriod);
                _cache.Set(lockKey, fails, LockoutPeriod);
                nowLocked = fails.LockedUntilUtc.HasValue;
            }
            if (nowLocked)
            {
                _audit.Record("auth.login_locked", nameof(User), user?.Id.ToString(), new { Username = username }, hospitalId: user?.HospitalId, actorUserId: user?.Id);
                await _db.SaveChangesAsync(ct);
            }
            throw new AppException(401, "INVALID_CREDENTIALS", "Invalid username or password.");
        }

        if (string.Equals(requiredPortal, "superadmin", StringComparison.OrdinalIgnoreCase) && !user.IsPlatformAdmin)
        {
            _audit.Record("auth.login_refused", nameof(User), user.Id.ToString(), new { Reason = "Non-platform user attempted Super Admin login." },
                hospitalId: user.HospitalId, actorUserId: user.Id);
            await _db.SaveChangesAsync(ct);
            throw new AppException(403, "PORTAL_FORBIDDEN", "Access restricted to Platform Administrators. Please sign in at the Hospital portal (/login).");
        }

        if (string.Equals(requiredPortal, "hospital", StringComparison.OrdinalIgnoreCase) && user.IsPlatformAdmin)
        {
            _audit.Record("auth.login_refused", nameof(User), user.Id.ToString(), new { Reason = "Platform admin attempted Hospital login." },
                hospitalId: user.HospitalId, actorUserId: user.Id);
            await _db.SaveChangesAsync(ct);
            throw new AppException(403, "PORTAL_FORBIDDEN", "Platform Administrators must sign in at the Super Admin portal (/superadmin/login).");
        }

        var access = await _loader.LoadAsync(user.Id, user.SecurityStamp, user.HospitalId?.ToString(), ct);
        if (!access.Succeeded)
        {
            _audit.Record("auth.login_refused", nameof(User), user.Id.ToString(), new { Reason = access.FailureReason },
                hospitalId: user.HospitalId, actorUserId: user.Id);
            await _db.SaveChangesAsync(ct);
            throw new AppException(401, "ACCOUNT_UNAVAILABLE", access.FailureReason ?? "Account is not available.");
        }

        _cache.Remove(lockKey);
        user.FailedLoginCount = 0;
        user.LockedUntilUtc = null;
        // Move older or weaker hashes to the current work factor now that the password is known to be right.
        if (_passwords.NeedsRehash(user.PasswordHash)) user.PasswordHash = _passwords.HashPassword(request.Password);
        user.LastLoginAtUtc = DateTime.UtcNow;
        _audit.Record("auth.login", nameof(User), user.Id.ToString(), null, hospitalId: user.HospitalId, actorUserId: user.Id);
        await _db.SaveChangesAsync(ct);

        return new LoginResponse { Token = _jwt.GenerateToken(user), Profile = ToProfile(access.Snapshot!) };
    }

    private static string HashResetToken(string token) =>
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token.Trim().ToUpperInvariant())));

    public async Task<RefreshResponse> RefreshAsync(System.Security.Claims.ClaimsPrincipal principal, CancellationToken ct = default)
    {
        var idText = principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(idText, out var userId)) throw new AppException(401, "SESSION_EXPIRED", "Sign in again.");
        if (!long.TryParse(principal.FindFirst("session_start")?.Value, out var startUnix)
            || DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(startUnix) > _jwt.MaxSession)
            throw new AppException(401, "SESSION_EXPIRED", "Your session has ended. Sign in again.");
        var user = await _db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => !u.IsDeleted && u.Id == userId, ct)
            ?? throw new AppException(401, "SESSION_EXPIRED", "Sign in again.");
        return new RefreshResponse { Token = _jwt.GenerateToken(user, startUnix) };
    }

    public async Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Identifier))
            throw AppException.Invalid("Username or registered email is required.");

        var id = request.Identifier.Trim().ToLowerInvariant();
        var user = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.IsActive && (u.Username.ToLower() == id || (u.Email != null && u.Email.ToLower() == id)), ct);

        if (user != null)
        {
            var resetToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            user.PasswordResetToken = HashResetToken(resetToken);
            user.PasswordResetTokenExpiresAtUtc = DateTime.UtcNow.AddMinutes(30);

            var recipientEmail = user.Email ?? id;
            var resetUrl = _email.AppUrl($"/reset-password?token={resetToken}&identifier={Uri.EscapeDataString(recipientEmail)}");

            await _email.SendPasswordResetTokenAsync(recipientEmail, user.Username, resetToken, resetUrl);
            _audit.Record("auth.password_reset_requested", nameof(User), user.Id.ToString(), new { user.Username }, hospitalId: user.HospitalId, actorUserId: user.Id);
            await _db.SaveChangesAsync(ct);
        }

        return new ForgotPasswordResponse
        {
            Success = true,
            Message = "If an active account matching the provided identifier exists, a secure password reset link and verification token have been dispatched to the registered email."
        };
    }

    public async Task<ResetPasswordResponse> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Identifier))
            throw AppException.Invalid("Username or registered email is required.");
        if (string.IsNullOrWhiteSpace(request.ResetToken))
            throw AppException.Invalid("Password reset token is required.");
        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < MinimumPasswordLength)
            throw AppException.Invalid($"New password must be at least {MinimumPasswordLength} characters long.");
        if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
            throw AppException.Invalid("Passwords do not match. Please verify your new password.");

        var id = request.Identifier.Trim().ToLowerInvariant();
        var user = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => !u.IsDeleted && u.IsActive && (u.Username.ToLower() == id || (u.Email != null && u.Email.ToLower() == id)), ct)
            ?? throw new AppException(400, "INVALID_RESET_TOKEN", "Invalid or expired password reset token.");

        var policy = PasswordPolicy.Check(request.NewPassword, user.Username, user.Email);
        if (policy != null) throw AppException.Invalid(policy);

        var token = request.ResetToken.Trim();
        if (string.IsNullOrEmpty(user.PasswordResetToken) ||
            !CryptographicOperations.FixedTimeEquals(System.Text.Encoding.ASCII.GetBytes(user.PasswordResetToken), System.Text.Encoding.ASCII.GetBytes(HashResetToken(token))) ||
            !user.PasswordResetTokenExpiresAtUtc.HasValue ||
            user.PasswordResetTokenExpiresAtUtc.Value < DateTime.UtcNow)
        {
            _audit.Record("auth.password_reset_failed", nameof(User), user.Id.ToString(), new { Reason = "Token expired or invalid" }, hospitalId: user.HospitalId, actorUserId: user.Id);
            await _db.SaveChangesAsync(ct);
            throw new AppException(400, "INVALID_RESET_TOKEN", "The password reset token is invalid or has expired. Please request a new link.");
        }

        user.PasswordHash = _passwords.HashPassword(request.NewPassword);
        user.PasswordResetToken = null;
        user.PasswordResetTokenExpiresAtUtc = null;
        user.MustChangePassword = false;
        user.PasswordChangedAtUtc = DateTime.UtcNow;
        user.SecurityStamp = Guid.NewGuid().ToString("N");

        _audit.Record("auth.password_reset_completed", nameof(User), user.Id.ToString(), null, hospitalId: user.HospitalId, actorUserId: user.Id);
        await _db.SaveChangesAsync(ct);

        return new ResetPasswordResponse
        {
            Success = true,
            Message = "Password reset successfully. You can now sign in with your new password."
        };
    }

    public async Task<LoginResponse> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default)
    {
        var current = _requestAccess.Current ?? throw new AppException(401, "UNAUTHENTICATED", "Sign in first.");
        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < MinimumPasswordLength)
            throw AppException.Invalid($"New password must be at least {MinimumPasswordLength} characters long.");

        var user = await _db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == current.UserId && !u.IsDeleted, ct)
                   ?? throw AppException.NotFound("User not found.");

        if (!_passwords.VerifyPassword(request.CurrentPassword ?? string.Empty, user.PasswordHash))
            throw AppException.Invalid("Current password does not match.");
        var weak = PasswordPolicy.Check(request.NewPassword, user.Username, user.Email);
        if (weak != null) throw AppException.Invalid(weak);
        if (_passwords.VerifyPassword(request.NewPassword, user.PasswordHash))
            throw AppException.Invalid("New password cannot be identical to the current password.");

        user.PasswordHash = _passwords.HashPassword(request.NewPassword);
        user.MustChangePassword = false;
        user.PasswordChangedAtUtc = DateTime.UtcNow;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        _audit.Record("auth.password_changed", nameof(User), user.Id.ToString(), null, hospitalId: user.HospitalId, actorUserId: user.Id);
        await _db.SaveChangesAsync(ct);

        var access = await _loader.LoadAsync(user.Id, user.SecurityStamp, user.HospitalId?.ToString(), ct);
        if (!access.Succeeded)
            throw new AppException(401, "ACCOUNT_UNAVAILABLE", access.FailureReason ?? "Account is not available.");
        return new LoginResponse { Token = _jwt.GenerateToken(user), Profile = ToProfile(access.Snapshot!) };
    }

    public async Task<PlatformBrandingDto> GetPlatformBrandingAsync(CancellationToken ct = default)
    {
        var row = await _db.PlatformSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (row == null) return new PlatformBrandingDto();
        return new PlatformBrandingDto
        {
            PlatformName = row.PlatformName,
            OrganizationName = row.OrganizationName,
            SupportEmail = row.SupportEmail,
            SupportPhone = row.SupportPhone,
            LogoUrl = string.IsNullOrWhiteSpace(row.LogoKey) ? string.Empty : "/api/v1/auth/platform-logo?v=" + Uri.EscapeDataString(row.LogoKey.Length > 12 ? row.LogoKey[^12..] : row.LogoKey)
        };
    }

    public AccessProfileDto CurrentProfile() =>
        ToProfile(_requestAccess.Current ?? throw new AppException(401, "UNAUTHENTICATED", "Sign in first."));

    public static AccessProfileDto ToProfile(AccessSnapshot s) => new()
    {
        UserId = s.UserId,
        Username = s.Username,
        Email = s.Email,
        IsPlatformAdmin = s.IsPlatformAdmin,
        MustChangePassword = s.MustChangePassword,
        Hospital = s.HospitalId.HasValue ? new HospitalSummaryDto { Id = s.HospitalId.Value, Code = s.HospitalCode, Name = s.HospitalName } : null,
        Subscription = s.Subscription == null ? null : new SubscriptionStatusDto
        {
            PlanName = s.Subscription.PlanName,
            Status = s.Subscription.Status,
            StartDateUtc = s.Subscription.StartDateUtc,
            EndDateUtc = s.Subscription.EndDateUtc,
            GracePeriodEndUtc = s.Subscription.GracePeriodEndUtc,
            IsExpired = s.Subscription.IsExpired
        },
        Department = s.Department,
        Roles = s.RoleNames.ToList(),
        Permissions = s.Permissions.OrderBy(p => p, StringComparer.Ordinal).ToList(),
        ReleasedModules = s.ReleasedModules.ToList(),
        NavigationMenu = s.NavigationMenu.Select(m => new NavigationMenuItemDto
        {
            Id = m.Id,
            Key = m.Key,
            Path = m.Path,
            Label = m.Label,
            Section = m.Section,
            Icon = m.Icon,
            SortOrder = m.SortOrder,
            ShowInSidebar = m.ShowInSidebar,
            RequiredPermissions = m.RequiredPermissions.ToList()
        }).ToList()
    };
}

public static class HospitalAccessProvisioning
{
    public static async Task<Role> AddAdministratorAsync(IAppDbContext db, Guid hospitalId, Guid adminUserId, Guid? actorUserId, CancellationToken ct = default)
    {
        var role = new Role
        {
            Id = Guid.NewGuid(),
            HospitalId = hospitalId,
            Name = PermissionCatalog.HospitalAdministratorRoleName,
            NormalizedName = PermissionCatalog.HospitalAdministratorRoleName.ToUpperInvariant(),
            Description = "Full access to this hospital. Created with the hospital.",
            IsActive = true,
            IsSystem = true
        };
        db.Roles.Add(role);

        var codes = PermissionCatalog.All.Select(p => p.Code).ToList();
        var permissionIds = await db.Permissions.Where(p => codes.Contains(p.Code) && p.IsActive).Select(p => p.Id).ToListAsync(ct);
        if (permissionIds.Count != codes.Count)
            throw new InvalidOperationException("Permission catalogue is not seeded. Restart the API so it can sync permissions.");
        foreach (var id in permissionIds)
            db.RolePermissions.Add(new RolePermission { HospitalId = hospitalId, RoleId = role.Id, PermissionId = id, GrantedByUserId = actorUserId });

        db.UserRoles.Add(new UserRole { HospitalId = hospitalId, UserId = adminUserId, RoleId = role.Id, AssignedByUserId = actorUserId });
        return role;
    }
}
