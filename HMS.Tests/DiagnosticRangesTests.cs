using System.Text.Json;
using HMS.Application.DTOs;
using HMS.Application.Services;
using Xunit;

namespace HMS.Tests;

public class DiagnosticRangesTests
{
    private static DiagnosticParamDto Hb() => new() { Name = "Hemoglobin", Unit = "g/dL", Type = "number", Low = 13m, High = 17m, LowF = 12m, HighF = 15m };

    [Theory]
    [InlineData("Male", "12.9", "Low")]
    [InlineData("Male", "13", "Normal")]
    [InlineData("Male", "17.1", "High")]
    [InlineData("Female", "12", "Normal")]
    [InlineData("Female", "15.5", "High")]
    [InlineData("Male", "", "")]
    public void Numeric_values_are_flagged_against_the_minimum_and_maximum(string gender, string value, string expected)
        => Assert.Equal(expected, DiagnosticRanges.Flag(Hb(), gender, value));

    [Fact]
    public void Positive_negative_results_are_normal_only_when_they_match_the_normal_answer()
    {
        var p = new DiagnosticParamDto { Name = "HBsAg", Type = "text", Normal = "Negative", Options = new() { "Positive", "Negative" } };
        Assert.Equal("Normal", DiagnosticRanges.Flag(p, "M", "Negative"));
        Assert.Equal("Abnormal", DiagnosticRanges.Flag(p, "M", "Positive"));
    }

    [Fact]
    public void Bundled_default_list_has_no_prices_and_every_numeric_parameter_has_a_range()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Infrastructure", "Seed", "diagnostic-catalogue.json");
        if (!File.Exists(path)) path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Infrastructure", "Seed", "diagnostic-catalogue.json"));
        var json = File.ReadAllText(path);
        Assert.DoesNotContain("price", json, StringComparison.OrdinalIgnoreCase);
        using var doc = JsonDocument.Parse(json);
        Assert.True(doc.RootElement.GetArrayLength() > 500);
        foreach (var t in doc.RootElement.EnumerateArray())
            foreach (var p in t.GetProperty("parameters").EnumerateArray())
                if (p.GetProperty("type").GetString() == "number")
                    Assert.True(p.TryGetProperty("low", out _) || p.TryGetProperty("high", out _) || !string.IsNullOrEmpty(p.GetProperty("rangeText").GetString()), t.GetProperty("name").GetString());
    }
}
