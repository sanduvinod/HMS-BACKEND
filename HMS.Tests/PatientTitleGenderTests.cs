using System.Net;
using System.Text.Json;
using HMS.Tests.Infrastructure;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class PatientTitleGenderTests
{
    private readonly TestEnvironment _env;
    public PatientTitleGenderTests(TestEnvironment env) => _env = env;

    private static string Phone() => "9" + Random.Shared.NextInt64(100000000, 999999999);

    private static async Task<JsonElement> Json(ApiClient c, HttpMethod m, string path, object? body, HttpStatusCode expected)
    {
        var (s, text) = await c.SendAsync(m, path, body);
        Assert.True(s == expected, $"{m} {path} -> {(int)s} {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private static async Task<JsonElement> CreateAsync(ApiClient c, object body)
    {
        var (s, text) = await c.SendAsync(HttpMethod.Post, "/api/v1/patients", body);
        Assert.True(s is HttpStatusCode.Created or HttpStatusCode.OK, text);
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    [Theory]
    [InlineData("Mr.", "Male")]
    [InlineData("Master", "Male")]
    [InlineData("Mrs.", "Female")]
    [InlineData("Ms.", "Female")]
    public async Task Without_a_gender_the_title_fills_it_in(string title, string expected)
    {
        var h = await _env.CreateHospitalAsync("Title" + title.Length);
        var p = await CreateAsync(h.Admin, new { fullName = "Title Test", title, age = 30, phone = Phone() });
        Assert.Equal(title, p.GetProperty("title").GetString());
        Assert.Equal(expected, p.GetProperty("gender").GetString());
    }

    [Fact]
    public async Task A_gender_picked_by_hand_wins_over_the_title_and_is_saved_and_returned()
    {
        var h = await _env.CreateHospitalAsync("TitleGender");
        var p = await CreateAsync(h.Admin, new { fullName = "Own Gender", title = "Mr.", gender = "Other", age = 30, phone = Phone() });
        Assert.Equal("Other", p.GetProperty("gender").GetString());
        var id = p.GetProperty("id").GetGuid();

        var read = await Json(h.Admin, HttpMethod.Get, $"/api/v1/patients/{id}", null, HttpStatusCode.OK);
        Assert.Equal("Mr.", read.GetProperty("title").GetString());
        Assert.Equal("Other", read.GetProperty("gender").GetString());

        // Changing only the title does not rewrite a gender that was set separately.
        var retitled = await Json(h.Admin, HttpMethod.Put, $"/api/v1/patients/{id}", new { title = "Master" }, HttpStatusCode.OK);
        Assert.Equal("Master", retitled.GetProperty("title").GetString());
        Assert.Equal("Other", retitled.GetProperty("gender").GetString());

        var regendered = await Json(h.Admin, HttpMethod.Put, $"/api/v1/patients/{id}", new { gender = "Female" }, HttpStatusCode.OK);
        Assert.Equal("Female", regendered.GetProperty("gender").GetString());
        Assert.Equal("Master", regendered.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Unknown_titles_and_genders_are_refused()
    {
        var h = await _env.CreateHospitalAsync("TitleBad");
        var (s1, _) = await h.Admin.SendAsync(HttpMethod.Post, "/api/v1/patients", new { fullName = "Bad Title", title = "Dr.", age = 30, phone = Phone() });
        Assert.Equal(HttpStatusCode.BadRequest, s1);
        var (s2, _) = await h.Admin.SendAsync(HttpMethod.Post, "/api/v1/patients", new { fullName = "Bad Gender", title = "Mr.", gender = "Robot", age = 30, phone = Phone() });
        Assert.Equal(HttpStatusCode.BadRequest, s2);
    }
}
