using System.Net;
using System.Text.Json;
using HMS.Tests.Infrastructure;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class ReferralDoctorTests
{
    private readonly TestEnvironment _env;
    public ReferralDoctorTests(TestEnvironment env) => _env = env;

    private const string Url = "/api/v1/settings/referral-doctors";

    private static object Body(string name, Action<Dictionary<string, object?>>? tweak = null)
    {
        var d = new Dictionary<string, object?>
        {
            ["name"] = name, ["phone"] = "9876543210", ["notes"] = "Outside cardiologist", ["kind"] = "Amount", ["value"] = 0,
            ["opConsultationSharePercentage"] = 30m, ["opConsultationAmount"] = 150m, ["opHospitalSharePercentage"] = 70m, ["opHospitalAmount"] = 350m,
            ["ipConsultationSharePercentage"] = 10m, ["ipConsultationAmount"] = null, ["ipHospitalSharePercentage"] = 90m, ["ipHospitalAmount"] = null,
            ["opServicesSharePercentage"] = 5m, ["ipServicesSharePercentage"] = 6m, ["opRadiologySharePercentage"] = 7m, ["ipRadiologySharePercentage"] = 8m,
            ["opLaboratorySharePercentage"] = 9m, ["ipLaboratorySharePercentage"] = 11m, ["opPharmacySharePercentage"] = 2m, ["ipPharmacySharePercentage"] = 3m,
            ["aadhaarNumber"] = "123412341234", ["panNumber"] = "abcde1234f", ["bankName"] = "State Bank", ["bankAccountNumber"] = "123456789012", ["bankIfsc"] = "sbin0001234",
        };
        tweak?.Invoke(d);
        return d;
    }

    [Fact]
    public async Task Registration_stores_shares_identity_and_bank_details_and_keeps_op_and_ip_apart()
    {
        var h = await _env.CreateHospitalAsync("RefReg");
        var name = "Dr Ref " + Guid.NewGuid().ToString("N")[..6];
        var (cs, cb) = await h.Admin.SendAsync(HttpMethod.Post, Url, Body(name));
        Assert.True(cs is HttpStatusCode.OK or HttpStatusCode.Created, cb);

        var (ls, lb) = await h.Admin.SendAsync(HttpMethod.Get, Url + "?search=" + Uri.EscapeDataString(name));
        Assert.Equal(HttpStatusCode.OK, ls);
        var id = JsonDocument.Parse(lb).RootElement.GetProperty("items")[0].GetProperty("id").GetGuid();

        var (gs, gb) = await h.Admin.SendAsync(HttpMethod.Get, $"{Url}/{id}");
        Assert.Equal(HttpStatusCode.OK, gs);
        var r = JsonDocument.Parse(gb).RootElement;
        Assert.Equal(30m, r.GetProperty("opConsultationSharePercentage").GetDecimal());
        Assert.Equal(10m, r.GetProperty("ipConsultationSharePercentage").GetDecimal());
        Assert.Equal(7m, r.GetProperty("opRadiologySharePercentage").GetDecimal());
        Assert.Equal(8m, r.GetProperty("ipRadiologySharePercentage").GetDecimal());
        Assert.Equal("ABCDE1234F", r.GetProperty("panNumber").GetString());
        Assert.Equal("SBIN0001234", r.GetProperty("bankIfsc").GetString());
        Assert.Equal("123412341234", r.GetProperty("aadhaarNumber").GetString());

        var (us, ub) = await h.Admin.SendAsync(HttpMethod.Put, $"{Url}/{id}", Body(name, d => { d["ipConsultationSharePercentage"] = 25m; d["opLaboratorySharePercentage"] = null; }));
        Assert.True(us == HttpStatusCode.OK, ub);
        var after = JsonDocument.Parse((await h.Admin.SendAsync(HttpMethod.Get, $"{Url}/{id}")).Item2).RootElement;
        Assert.Equal(25m, after.GetProperty("ipConsultationSharePercentage").GetDecimal());
        Assert.Equal(30m, after.GetProperty("opConsultationSharePercentage").GetDecimal());
        Assert.Equal(JsonValueKind.Null, after.GetProperty("opLaboratorySharePercentage").ValueKind);
    }

    [Theory]
    [InlineData("aadhaarNumber", "1234")]
    [InlineData("panNumber", "NOTAPAN")]
    [InlineData("bankName", "")]
    [InlineData("bankAccountNumber", "12")]
    [InlineData("bankIfsc", "ABCD1234567")]
    [InlineData("aadhaarNumber", null)]
    [InlineData("opConsultationSharePercentage", 120)]
    [InlineData("ipPharmacySharePercentage", -1)]
    [InlineData("opConsultationAmount", -5)]
    public async Task Identity_bank_and_share_values_are_validated_on_the_server(string field, object? value)
    {
        var h = await _env.CreateHospitalAsync("RefBad");
        var (s, _) = await h.Admin.SendAsync(HttpMethod.Post, Url, Body("Dr Bad", d => d[field] = value is int i ? (decimal)i : value));
        Assert.Equal(HttpStatusCode.BadRequest, s);
    }

    [Fact]
    public async Task Files_must_be_this_hospitals_pdf_or_image_uploads()
    {
        var h = await _env.CreateHospitalAsync("RefFiles");
        var (s, _) = await h.Admin.SendAsync(HttpMethod.Post, Url, Body("Dr Files", d => d["certificateFileKeys"] = new[] { "h_" + Guid.NewGuid() + "/x.pdf" }));
        Assert.Equal(HttpStatusCode.BadRequest, s);
        var (ok, ob) = await h.Admin.SendAsync(HttpMethod.Post, Url, Body("Dr Files", d => d["certificateFileKeys"] = new[] { $"h_{h.HospitalId}/certificates/a.pdf" }));
        Assert.True(ok is HttpStatusCode.OK or HttpStatusCode.Created, ob);
    }
}
