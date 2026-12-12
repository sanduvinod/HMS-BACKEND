using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using HMS.Application.Common.Interfaces;
using HMS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using Xunit;

namespace HMS.Tests.Infrastructure;

public sealed class ApiClient
{
    private readonly HttpClient _http;
    public string? Token { get; }
    public ApiClient(HttpClient http, string? token) { _http = http; Token = token; }

    public async Task<(HttpStatusCode Status, string Body)> SendAsync(HttpMethod method, string path, object? body = null,
        IDictionary<string, string>? headers = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (Token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        if (headers != null) foreach (var h in headers) request.Headers.TryAddWithoutValidation(h.Key, h.Value);
        if (body != null) request.Content = JsonContent.Create(body);
        using var response = await _http.SendAsync(request);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    public Task<(HttpStatusCode Status, string Body)> GetAsync(string path, IDictionary<string, string>? headers = null) =>
        SendAsync(HttpMethod.Get, path, null, headers);
}

public sealed record SeededHospital(Guid HospitalId, string Name, string AdminUsername, string AdminPassword, Guid AdminUserId,
    ApiClient Admin, Guid PatientId, string PatientName, string PatientUhid);

public sealed class TestEnvironment : IAsyncLifetime
{
    public const string NewPassword = "Test-Passw0rd-Strong!";
    private const string BootstrapPassword = "Bootstrap-Test-Passw0rd!";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private string _adminConnection = "";
    private string _databaseName = "";
    private WebApplicationFactory<Program>? _factory;
    private int _hospitalCounter;

    public string ConnectionString { get; private set; } = "";
    public string JwtSecret { get; } = Convert.ToBase64String(Guid.NewGuid().ToByteArray().Concat(Guid.NewGuid().ToByteArray()).Concat(Guid.NewGuid().ToByteArray()).ToArray());
    public WebApplicationFactory<Program> Factory => _factory!;
    public ApiClient SuperAdmin { get; private set; } = null!;
    public SeededHospital A { get; private set; } = null!;
    public SeededHospital B { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        _adminConnection = Environment.GetEnvironmentVariable("HMS_TEST_POSTGRES") ?? "Host=localhost;Port=55433;Username=postgres";
        var admin = new NpgsqlConnectionStringBuilder(_adminConnection);
        if (admin.Host is not ("localhost" or "127.0.0.1" or "::1"))
            throw new InvalidOperationException("HMS tests only run against a PostgreSQL server on this machine.");

        _databaseName = "hms_test_" + Guid.NewGuid().ToString("N")[..12];
        await using (var conn = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(_adminConnection) { Database = "postgres" }.ConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand($"CREATE DATABASE \"{_databaseName}\"", conn);
            await cmd.ExecuteNonQueryAsync();
        }
        ConnectionString = new NpgsqlConnectionStringBuilder(_adminConnection) { Database = _databaseName }.ConnectionString;

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString, o => o.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName)).Options;
        await using (var context = new AppDbContext(options, new NoUser()))
            await context.Database.MigrateAsync();

        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", ConnectionString);
        Environment.SetEnvironmentVariable("Jwt__Secret", JwtSecret);
        Environment.SetEnvironmentVariable("Bootstrap__SuperAdminPassword", BootstrapPassword);
        Environment.SetEnvironmentVariable("RateLimit__AuthPerMinute", "100000");
        Environment.SetEnvironmentVariable("Email__DevLogOnly", "true");
        Environment.SetEnvironmentVariable("Database__ApplyMigrationsOnStartup", "false");
        Environment.SetEnvironmentVariable("Seed__DemoLogins", "false");

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Testing"));

        var anonymous = new ApiClient(_factory.CreateClient(), null);
        var token = await LoginAsync(anonymous, "/api/v1/auth/superadmin/login", "superadmin", BootstrapPassword);
        token = await ChangePasswordAsync(token, BootstrapPassword);
        SuperAdmin = Client(token);

        A = await CreateHospitalAsync("Alpha");
        B = await CreateHospitalAsync("Bravo");
    }

    public ApiClient Client(string? token = null) => new(_factory!.CreateClient(), token);

    public async Task<SeededHospital> CreateHospitalAsync(string label, bool releaseAll = true)
    {
        var n = Interlocked.Increment(ref _hospitalCounter);
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var letters = new string(Enumerable.Range(0, 5).Select(i => (char)('A' + (n * 3 + i * 7) % 26)).ToArray());
        var name = $"{label} Hospital {suffix}";
        var (status, body) = await SuperAdmin.SendAsync(HttpMethod.Post, "/api/v1/superadmin/hospitals", new
        {
            code = $"T{n}{suffix}",
            name,
            gstin = $"27{letters}1234F1Z5",
            panNumber = $"{letters}1234F",
            incorporationNumber = $"U{n}0000MH2020PTC{n:D6}",
            dmHoDocumentUrl = "platform/hospital-onboarding/dm-ho/test.pdf",
            gstDocumentUrl = "platform/hospital-onboarding/gst/test.pdf",
            panDocumentUrl = "platform/hospital-onboarding/pan/test.pdf",
            incorporationDocumentUrl = "platform/hospital-onboarding/incorporation/test.pdf",
            contactEmail = $"contact{n}.{suffix.ToLowerInvariant()}@hospital.test",
            contactPhone = "9876543210",
            addressLine1 = "1 Test Road",
            city = "Mumbai",
            state = "Maharashtra",
            postalCode = "400001",
        });
        if (status != HttpStatusCode.Created) throw new InvalidOperationException($"Hospital seed failed: {(int)status} {body}");

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var hospitalId = root.GetProperty("id").GetGuid();
        if (releaseAll)
        {
            var (releaseStatus, releaseBody) = await SuperAdmin.SendAsync(HttpMethod.Post, "/api/v1/superadmin/modules/release",
                new { hospitalIds = new[] { hospitalId }, moduleKeys = HMS.Application.Security.ModuleCatalog.Keys.ToArray(), enable = true });
            if (releaseStatus != HttpStatusCode.OK) throw new InvalidOperationException($"Module release failed: {(int)releaseStatus} {releaseBody}");
        }
        var adminUsername = root.GetProperty("adminUsername").GetString()!;
        var temporary = root.GetProperty("generatedTemporaryPassword").GetString()!;

        var anonymous = new ApiClient(_factory!.CreateClient(), null);
        var token = await LoginAsync(anonymous, "/api/v1/auth/login", adminUsername, temporary);
        token = await ChangePasswordAsync(token, temporary);
        var adminClient = Client(token);

        if (!releaseAll)
        {
            var bareAdminId = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.First(c => c.Type is ClaimTypes.NameIdentifier or "nameid" or "sub").Value);
            return new SeededHospital(hospitalId, name, adminUsername, NewPassword, bareAdminId, adminClient, Guid.Empty, string.Empty, string.Empty);
        }
        var patientName = $"Zz{label}Patient{suffix}";
        var (pStatus, pBody) = await adminClient.SendAsync(HttpMethod.Post, "/api/v1/patients", new
        {
            fullName = patientName, gender = "Female", age = 41,
            phone = "9" + Random.Shared.NextInt64(100000000, 999999999),
            city = "Pune",
        });
        if (pStatus is not (HttpStatusCode.Created or HttpStatusCode.OK)) throw new InvalidOperationException($"Patient seed failed: {(int)pStatus} {pBody}");
        using var pDoc = JsonDocument.Parse(pBody);

        var adminUserId = Guid.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.First(c => c.Type is ClaimTypes.NameIdentifier or "nameid" or "sub").Value);
        return new SeededHospital(hospitalId, name, adminUsername, NewPassword, adminUserId, adminClient,
            pDoc.RootElement.GetProperty("id").GetGuid(), patientName, pDoc.RootElement.GetProperty("uhid").GetString()!);
    }

    private static async Task<string> LoginAsync(ApiClient client, string path, string username, string password)
    {
        var (status, body) = await client.SendAsync(HttpMethod.Post, path, new { username, password });
        if (status != HttpStatusCode.OK) throw new InvalidOperationException($"Login failed for a test account: {(int)status} {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("token").GetString()!;
    }

    private async Task<string> ChangePasswordAsync(string token, string currentPassword)
    {
        var (status, body) = await Client(token).SendAsync(HttpMethod.Post, "/api/v1/auth/change-password",
            new { currentPassword, newPassword = NewPassword });
        if (status != HttpStatusCode.OK) throw new InvalidOperationException($"Password change failed for a test account: {(int)status} {body}");
        return JsonDocument.Parse(body).RootElement.GetProperty("token").GetString()!;
    }

    public async Task<string> LoginAsync(string username, string password) =>
        await LoginAsync(new ApiClient(_factory!.CreateClient(), null), "/api/v1/auth/login", username, password);

    public string MintToken(Guid userId, string securityStamp, Guid? hospitalId)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new("security_stamp", securityStamp),
            new("hospital_id", hospitalId?.ToString() ?? ""),
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtSecret));
        var token = new JwtSecurityToken("HMS", "HMS-Clients", claims, expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<string> SecurityStampOfAsync(Guid userId)
    {
        await using var conn = new NpgsqlConnection(ConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand("SELECT \"SecurityStamp\" FROM \"Users\" WHERE \"Id\" = @id", conn);
        cmd.Parameters.AddWithValue("id", userId);
        return (string)(await cmd.ExecuteScalarAsync())!;
    }

    public async Task DisposeAsync()
    {
        _factory?.Dispose();
        NpgsqlConnection.ClearAllPools();
        if (_databaseName.StartsWith("hms_test_", StringComparison.Ordinal))
        {
            await using var conn = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(_adminConnection) { Database = "postgres" }.ConnectionString);
            await conn.OpenAsync();
            await using var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)", conn);
            await cmd.ExecuteNonQueryAsync();
        }
    }
}

public sealed class NoUser : ICurrentUserService
{
    public Guid? UserId => null;
    public string? Username => null;
    public Guid? HospitalId => null;
    public bool IsPlatformAdmin => false;
    public bool Has(string permission) => false;
    public string? IpAddress => null;
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<TestEnvironment> { }
