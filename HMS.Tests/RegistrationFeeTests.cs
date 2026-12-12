using System.Net;
using System.Text.Json;
using HMS.Tests.Infrastructure;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class RegistrationFeeTests
{
    private readonly TestEnvironment _env;
    public RegistrationFeeTests(TestEnvironment env) => _env = env;

    private static JsonElement Items(string body)
    {
        var root = JsonDocument.Parse(body).RootElement;
        return root.ValueKind == JsonValueKind.Array ? root : root.GetProperty("items");
    }

    private static async Task<Guid> PatientAsync(ApiClient c, string phone)
    {
        var (s, body) = await c.SendAsync(HttpMethod.Post, "/api/v1/patients", new { fullName = "Reg Fee " + Guid.NewGuid().ToString("N")[..6], gender = "Male", age = 30, phone });
        Assert.True(s is HttpStatusCode.Created or HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<(HttpStatusCode, string)> BillAsync(ApiClient c, Guid patient, Guid service, bool includeFee = false, Guid? feeId = null)
    {
        var lines = new List<object> { new { serviceId = service, quantity = 1 } };
        if (includeFee) lines.Add(new { serviceId = feeId, quantity = 1 });
        return await c.SendAsync(HttpMethod.Post, "/api/v1/billing/op-invoices", new { patientId = patient, doctorName = "Dr. Test", lines });
    }

    private static int FeeLines(string invoiceBody) =>
        JsonDocument.Parse(invoiceBody).RootElement.GetProperty("lines").EnumerateArray().Count(l => l.GetProperty("itemName").GetString() == "Registration Fee");

    [Fact]
    public async Task First_bill_for_a_phone_carries_the_fee_and_later_bills_do_not()
    {
        var h = await _env.CreateHospitalAsync("RegFee");
        var c = h.Admin;
        var (_, list) = await c.GetAsync("/api/v1/billing/services");
        var fee = Items(list).EnumerateArray().Single(x => x.GetProperty("isRegistrationFee").GetBoolean());
        Assert.Equal("Registration Fee", fee.GetProperty("name").GetString());
        Assert.Equal(100m, fee.GetProperty("price").GetDecimal());
        var feeId = fee.GetProperty("id").GetGuid();

        var (_, svcBody) = await c.SendAsync(HttpMethod.Post, "/api/v1/billing/services", new { name = "Checkup", category = "Consultation", price = 250m, isActive = true });
        var service = JsonDocument.Parse(svcBody).RootElement.GetProperty("id").GetGuid();

        var phone = "9" + Random.Shared.NextInt64(100000000, 999999999);
        var first = await PatientAsync(c, phone);
        var sameNumber = await PatientAsync(c, phone);
        var other = await PatientAsync(c, "8" + Random.Shared.NextInt64(100000000, 999999999));

        var (s1, due1) = await c.GetAsync($"/api/v1/billing/services/registration-fee/{first}");
        Assert.True(JsonDocument.Parse(due1).RootElement.GetProperty("due").GetBoolean(), due1);

        var (st1, b1) = await BillAsync(c, first, service);
        Assert.True(st1 is HttpStatusCode.Created or HttpStatusCode.OK, b1);
        Assert.Equal(1, FeeLines(b1));
        Assert.Equal(350m, JsonDocument.Parse(b1).RootElement.GetProperty("netTotal").GetDecimal());

        var (_, due2) = await c.GetAsync($"/api/v1/billing/services/registration-fee/{sameNumber}");
        Assert.False(JsonDocument.Parse(due2).RootElement.GetProperty("due").GetBoolean(), due2);
        var (st2, b2) = await BillAsync(c, sameNumber, service, includeFee: true, feeId: feeId);
        Assert.True(st2 is HttpStatusCode.Created or HttpStatusCode.OK, b2);
        Assert.Equal(0, FeeLines(b2));
        Assert.Equal(250m, JsonDocument.Parse(b2).RootElement.GetProperty("netTotal").GetDecimal());

        var (_, b3) = await BillAsync(c, other, service);
        Assert.Equal(1, FeeLines(b3));
    }

    [Fact]
    public async Task Fee_name_and_category_are_locked_price_and_active_flag_change_and_it_cannot_be_deleted()
    {
        var h = await _env.CreateHospitalAsync("RegFeeLock");
        var c = h.Admin;
        var (_, list) = await c.GetAsync("/api/v1/billing/services");
        var feeId = Items(list).EnumerateArray().Single(x => x.GetProperty("isRegistrationFee").GetBoolean()).GetProperty("id").GetGuid();

        var (st, body) = await c.SendAsync(HttpMethod.Put, $"/api/v1/billing/services/{feeId}", new { name = "Renamed", category = "Consultation", price = 150m, isActive = true });
        Assert.Equal(HttpStatusCode.OK, st);
        var saved = JsonDocument.Parse(body).RootElement;
        Assert.Equal("Registration Fee", saved.GetProperty("name").GetString());
        Assert.Equal("Registration", saved.GetProperty("category").GetString());
        Assert.Equal(150m, saved.GetProperty("price").GetDecimal());

        var (del, _) = await c.SendAsync(HttpMethod.Delete, $"/api/v1/billing/services/{feeId}");
        Assert.Equal(HttpStatusCode.Conflict, del);

        await c.SendAsync(HttpMethod.Put, $"/api/v1/billing/services/{feeId}", new { name = "x", category = "x", price = 150m, isActive = false });
        var (_, svcBody) = await c.SendAsync(HttpMethod.Post, "/api/v1/billing/services", new { name = "Checkup", category = "Consultation", price = 250m, isActive = true });
        var service = JsonDocument.Parse(svcBody).RootElement.GetProperty("id").GetGuid();
        var patient = await PatientAsync(c, "7" + Random.Shared.NextInt64(100000000, 999999999));
        var (_, bill) = await BillAsync(c, patient, service);
        Assert.Equal(0, FeeLines(bill));
    }
}
