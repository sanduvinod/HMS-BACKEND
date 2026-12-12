using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using HMS.API.Security;
using HMS.Application.DTOs;
using HMS.Application.Security;

namespace HMS.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;

    public AuthController(IAuthService auth) => _auth = auth;

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken ct) =>
        Ok(await _auth.LoginAsync(request, "hospital", ct));

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("superadmin/login")]
    public async Task<ActionResult<LoginResponse>> SuperAdminLogin([FromBody] LoginRequest request, CancellationToken ct) =>
        Ok(await _auth.LoginAsync(request, "superadmin", ct));

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("forgot-password")]
    public async Task<ActionResult<ForgotPasswordResponse>> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct) =>
        Ok(await _auth.ForgotPasswordAsync(request, ct));

    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [HttpPost("reset-password")]
    public async Task<ActionResult<ResetPasswordResponse>> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct) =>
        Ok(await _auth.ResetPasswordAsync(request, ct));

    [Authorize]
    [AllowDuringPasswordChange]
    [AllowWhenSubscriptionExpired]
    [HttpPost("refresh")]
    public async Task<ActionResult<RefreshResponse>> Refresh(CancellationToken ct) => Ok(await _auth.RefreshAsync(User, ct));

    [Authorize]
    [AllowDuringPasswordChange]
    [AllowWhenSubscriptionExpired]
    [HttpPost("change-password")]
    public async Task<ActionResult<LoginResponse>> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct) =>
        Ok(await _auth.ChangePasswordAsync(request, ct));

    [Authorize]
    [AllowDuringPasswordChange]
    [AllowWhenSubscriptionExpired]
    [HttpGet("me")]
    public ActionResult<AccessProfileDto> Me() => Ok(_auth.CurrentProfile());

    [Authorize]
    [AllowDuringPasswordChange]
    [AllowWhenSubscriptionExpired]
    [HttpGet("navigation")]
    public ActionResult<System.Collections.Generic.List<NavigationMenuItemDto>> Navigation() =>
        Ok(_auth.CurrentProfile().NavigationMenu);

    [AllowAnonymous]
    [HttpGet("platform-branding")]
    public async Task<ActionResult<PlatformBrandingDto>> PlatformBranding(CancellationToken ct) =>
        Ok(await _auth.GetPlatformBrandingAsync(ct));

    [AllowAnonymous]
    [HttpGet("platform-logo")]
    public async Task<IActionResult> PlatformLogo(
        [FromServices] HMS.Application.Common.Interfaces.IAppDbContext db,
        [FromServices] HMS.Application.Common.Interfaces.IStorageService storage,
        CancellationToken ct)
    {
        var key = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstOrDefaultAsync(
            System.Linq.Queryable.Select(db.PlatformSettings, p => p.LogoKey), ct);
        if (string.IsNullOrWhiteSpace(key) || !key.StartsWith("platform/", System.StringComparison.Ordinal)) return NotFound();
        var stream = await storage.OpenReadAsync(key, ct);
        if (stream == null) return NotFound();
        var ext = System.IO.Path.GetExtension(key).ToLowerInvariant();
        var type = ext switch { ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".webp" => "image/webp", _ => "application/octet-stream" };
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Cache-Control"] = "public, max-age=86400";
        return File(stream, type);
    }
}
