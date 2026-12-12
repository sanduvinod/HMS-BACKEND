using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using HMS.Application.Common.Interfaces;
using HMS.Domain.Entities;

namespace HMS.Infrastructure.Services;

public class JwtService : IJwtService
{
    private readonly IConfiguration _configuration;

    public JwtService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public int AccessTokenMinutes => Math.Clamp(int.TryParse(_configuration["Jwt:AccessTokenMinutes"], out var m) ? m : 30, 5, 720);
    public TimeSpan MaxSession => TimeSpan.FromHours(Math.Clamp(int.TryParse(_configuration["Jwt:MaxSessionHours"], out var h) ? h : 12, 1, 24));

    public string GenerateToken(User user, long? sessionStartUnix = null)
    {
        var secret = _configuration["Jwt:Secret"] ?? "";
        if (string.IsNullOrWhiteSpace(secret) || Encoding.UTF8.GetByteCount(secret) < 32)
            throw new InvalidOperationException("Configure Jwt:Secret with at least 32 bytes.");
        var issuer = _configuration["Jwt:Issuer"] ?? "HMS";
        var audience = _configuration["Jwt:Audience"] ?? "HMS-Clients";

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Email, user.Email),
            new("security_stamp", user.SecurityStamp),
            new("session_start", (sessionStartUnix ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds()).ToString())
        };

        if (user.HospitalId.HasValue)
        {
            claims.Add(new Claim("hospital_id", user.HospitalId.Value.ToString()));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(AccessTokenMinutes),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
