using System.Net;
using HMS.Tests.Infrastructure;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class CharacterizationTests
{
    private readonly TestEnvironment _env;
    public CharacterizationTests(TestEnvironment env) => _env = env;

    [Fact]
    public async Task Username_is_matched_without_regard_to_case()
    {
        var upper = await _env.LoginAsync(_env.A.AdminUsername.ToUpperInvariant(), _env.A.AdminPassword);
        Assert.False(string.IsNullOrEmpty(upper));
        var mixed = await _env.LoginAsync(" " + _env.A.AdminUsername + " ", _env.A.AdminPassword);
        Assert.False(string.IsNullOrEmpty(mixed));
    }

    [Fact]
    public async Task Wrong_password_is_refused()
    {
        var (status, _) = await _env.Client().SendAsync(HttpMethod.Post, "/api/v1/auth/login",
            new { username = _env.A.AdminUsername, password = "Definitely-Wrong-1!" });
        Assert.Equal(HttpStatusCode.Unauthorized, status);
    }

    [Fact]
    public async Task Changing_the_password_ends_the_old_session_immediately()
    {
        var hospital = await _env.CreateHospitalAsync("Pwd");
        Assert.Equal(HttpStatusCode.OK, (await hospital.Admin.GetAsync("/api/v1/patients?page=1&pageSize=1")).Status);

        var (status, _) = await hospital.Admin.SendAsync(HttpMethod.Post, "/api/v1/auth/change-password",
            new { currentPassword = hospital.AdminPassword, newPassword = "Another-Passw0rd-Strong!" });
        Assert.Equal(HttpStatusCode.OK, status);

        Assert.Equal(HttpStatusCode.Unauthorized, (await hospital.Admin.GetAsync("/api/v1/patients?page=1&pageSize=1")).Status);
    }

    [Fact]
    public async Task Suspending_a_hospital_blocks_its_users_on_their_next_request()
    {
        var hospital = await _env.CreateHospitalAsync("Susp");
        Assert.Equal(HttpStatusCode.OK, (await hospital.Admin.GetAsync("/api/v1/patients?page=1&pageSize=1")).Status);

        var toggle = await _env.SuperAdmin.SendAsync(HttpMethod.Put, $"/api/v1/superadmin/hospitals/{hospital.HospitalId}/toggle-status");
        Assert.True((int)toggle.Status is >= 200 and < 300, $"Suspend failed: {(int)toggle.Status} {toggle.Body}");

        var (after, _) = await hospital.Admin.GetAsync("/api/v1/patients?page=1&pageSize=1");
        Assert.True(after is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, $"Suspended hospital still got {(int)after}");

        await _env.SuperAdmin.SendAsync(HttpMethod.Put, $"/api/v1/superadmin/hospitals/{hospital.HospitalId}/toggle-status");
        Assert.Equal(HttpStatusCode.Unauthorized, (await hospital.Admin.GetAsync("/api/v1/patients?page=1&pageSize=1")).Status);
        var fresh = _env.Client(await _env.LoginAsync(hospital.AdminUsername, hospital.AdminPassword));
        Assert.Equal(HttpStatusCode.OK, (await fresh.GetAsync("/api/v1/patients?page=1&pageSize=1")).Status);
    }
}
