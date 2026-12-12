using System.Net;
using System.Security.Cryptography;
using HMS.Application.Services;
using HMS.Tests.Infrastructure;
using Npgsql;
using Xunit;

namespace HMS.Tests;

public sealed class PasswordHashingTests
{
    private readonly PasswordService _service = new();

    [Fact]
    public void New_hashes_carry_a_version_and_the_current_work_factor()
    {
        var hash = _service.HashPassword("Correct-Horse-9");
        Assert.StartsWith($"v2${PasswordService.CurrentIterations}$", hash);
        Assert.True(_service.VerifyPassword("Correct-Horse-9", hash));
        Assert.False(_service.VerifyPassword("Correct-Horse-8", hash));
        Assert.False(_service.NeedsRehash(hash));
    }

    [Fact]
    public void Two_hashes_of_one_password_differ()
    {
        Assert.NotEqual(_service.HashPassword("Same-Passw0rd"), _service.HashPassword("Same-Passw0rd"));
    }

    [Fact]
    public void Old_format_hashes_still_verify_and_are_flagged_for_upgrade()
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var old = Convert.ToBase64String(salt) + "." + Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2("Old-Passw0rd-1", salt, 50_000, HashAlgorithmName.SHA256, 32));
        Assert.True(_service.VerifyPassword("Old-Passw0rd-1", old));
        Assert.False(_service.VerifyPassword("Old-Passw0rd-2", old));
        Assert.True(_service.NeedsRehash(old));
    }

    [Fact]
    public void A_lower_work_factor_in_the_new_format_is_flagged_and_still_verifies()
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var weak = $"v2$100000${Convert.ToBase64String(salt)}${Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2("Mid-Passw0rd-1", salt, 100_000, HashAlgorithmName.SHA256, 32))}";
        Assert.True(_service.VerifyPassword("Mid-Passw0rd-1", weak));
        Assert.True(_service.NeedsRehash(weak));
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("v2$abc$x$y")]
    [InlineData("v2$600000$AAAA")]
    [InlineData("v2$1$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=")]
    public void Malformed_or_downgraded_hashes_never_verify(string stored)
    {
        Assert.False(_service.VerifyPassword("anything", stored));
        Assert.True(_service.NeedsRehash(stored));
    }
}

[Collection("api")]
public sealed class LoginLockoutTests
{
    private readonly TestEnvironment _env;
    public LoginLockoutTests(TestEnvironment env) => _env = env;

    private async Task<object?> Scalar(string sql)
    {
        await using var conn = new NpgsqlConnection(_env.ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        return await cmd.ExecuteScalarAsync();
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_in_the_database_and_the_right_one_is_then_refused()
    {
        var h = await _env.CreateHospitalAsync("Lock");
        for (var i = 0; i < 5; i++)
        {
            var (s, _) = await _env.Client().SendAsync(HttpMethod.Post, "/api/v1/auth/login", new { username = h.AdminUsername, password = "Wrong-Passw0rd-" + i });
            Assert.Equal(HttpStatusCode.Unauthorized, s);
        }
        Assert.Equal(5, Convert.ToInt32(await Scalar($"SELECT \"FailedLoginCount\" FROM \"Users\" WHERE \"Id\" = '{h.AdminUserId}'")));
        Assert.NotNull(await Scalar($"SELECT \"LockedUntilUtc\" FROM \"Users\" WHERE \"Id\" = '{h.AdminUserId}' AND \"LockedUntilUtc\" > now()"));

        var (locked, body) = await _env.Client().SendAsync(HttpMethod.Post, "/api/v1/auth/login", new { username = h.AdminUsername, password = h.AdminPassword });
        Assert.Equal(HttpStatusCode.TooManyRequests, locked);
        Assert.Contains("ACCOUNT_LOCKED", body);
    }

    [Fact]
    public async Task A_lock_that_has_run_out_lets_the_right_password_in_and_clears_the_count()
    {
        var h = await _env.CreateHospitalAsync("LockEnd");
        for (var i = 0; i < 5; i++)
            await _env.Client().SendAsync(HttpMethod.Post, "/api/v1/auth/login", new { username = h.AdminUsername, password = "Wrong-Passw0rd-" + i });
        await Scalar($"UPDATE \"Users\" SET \"LockedUntilUtc\" = now() - interval '1 minute' WHERE \"Id\" = '{h.AdminUserId}'");

        var (ok, _) = await _env.Client().SendAsync(HttpMethod.Post, "/api/v1/auth/login", new { username = h.AdminUsername, password = h.AdminPassword });
        Assert.Equal(HttpStatusCode.OK, ok);
        Assert.Equal(0, Convert.ToInt32(await Scalar($"SELECT \"FailedLoginCount\" FROM \"Users\" WHERE \"Id\" = '{h.AdminUserId}'")));
        Assert.True(await Scalar($"SELECT \"LockedUntilUtc\" FROM \"Users\" WHERE \"Id\" = '{h.AdminUserId}'") is null or DBNull);
    }

    [Fact]
    public async Task An_old_format_hash_is_upgraded_at_the_next_successful_sign_in()
    {
        var h = await _env.CreateHospitalAsync("Rehash");
        var salt = RandomNumberGenerator.GetBytes(16);
        var old = Convert.ToBase64String(salt) + "." + Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(h.AdminPassword, salt, 50_000, HashAlgorithmName.SHA256, 32));
        await Scalar($"UPDATE \"Users\" SET \"PasswordHash\" = '{old}' WHERE \"Id\" = '{h.AdminUserId}'");

        var (ok, _) = await _env.Client().SendAsync(HttpMethod.Post, "/api/v1/auth/login", new { username = h.AdminUsername, password = h.AdminPassword });
        Assert.Equal(HttpStatusCode.OK, ok);
        var stored = (string)(await Scalar($"SELECT \"PasswordHash\" FROM \"Users\" WHERE \"Id\" = '{h.AdminUserId}'"))!;
        Assert.StartsWith("v2$", stored);

        var (again, _) = await _env.Client().SendAsync(HttpMethod.Post, "/api/v1/auth/login", new { username = h.AdminUsername, password = h.AdminPassword });
        Assert.Equal(HttpStatusCode.OK, again);
    }
}
