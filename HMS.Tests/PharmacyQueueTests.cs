using System.Net;
using System.Text.Json;
using HMS.Tests.Infrastructure;
using Xunit;

namespace HMS.Tests;

/// <summary>A doctor's prescription waits in the pharmacy queue until a sale covers it.</summary>
[Collection("api")]
public sealed class PharmacyQueueTests
{
    private const string Queue = "/api/v1/pharmacy/prescriptions?status=open&paged=true&page=1&pageSize=50";
    private readonly TestEnvironment _env;
    public PharmacyQueueTests(TestEnvironment env) => _env = env;

    private static async Task<JsonElement> Ok(ApiClient c, HttpMethod method, string path, object? body = null)
    {
        var (status, text) = await c.SendAsync(method, path, body);
        Assert.True((int)status is >= 200 and < 300, $"{method} {path} -> {(int)status} {text}");
        return JsonDocument.Parse(text).RootElement.Clone();
    }

    private async Task<(SeededHospital H, Guid Batch, Guid Rx)> SeedAsync()
    {
        var h = await _env.CreateHospitalAsync("RxQueue");
        var medicine = (await Ok(h.Admin, HttpMethod.Post, "/api/v1/medicines",
            new { name = "Queuecetamol", form = "Tablet", unit = "strip", reorderLevel = 1, unitPrice = 2, stockQuantity = 0 })).GetProperty("id").GetGuid();
        var supplier = (await Ok(h.Admin, HttpMethod.Post, "/api/v1/pharmacy/masters/suppliers", new { name = "Queue Supplies" })).GetProperty("id").GetGuid();
        var batch = (await Ok(h.Admin, HttpMethod.Post, "/api/v1/pharmacy/stock/receipts",
            new { medicineId = medicine, supplierId = supplier, batchNumber = "Q1", expiryDate = DateTime.Today.AddYears(1).ToString("yyyy-MM-dd"), quantity = 100, rate = 2 })).GetProperty("id").GetGuid();
        var rx = (await Ok(h.Admin, HttpMethod.Post, "/api/v1/pharmacy/prescriptions",
            new { patientId = h.PatientId, patientName = h.PatientName, doctorName = "Dr Queue", items = new[] { new { medicineName = "Queuecetamol", quantity = 10 } } })).GetProperty("id").GetGuid();
        return (h, batch, rx);
    }

    private static Task<(HttpStatusCode Status, string Body)> Sell(SeededHospital h, Guid batch, Guid rx, int quantity) =>
        h.Admin.SendAsync(HttpMethod.Post, "/api/v1/pharmacy/sales", new
        {
            patientId = h.PatientId, saleType = "OP", paymentMode = "Cash", prescriptionId = rx,
            lines = new[] { new { batchId = batch, quantity } },
        });

    private static async Task<JsonElement?> Waiting(SeededHospital h, Guid rx) =>
        (await Ok(h.Admin, HttpMethod.Get, Queue)).GetProperty("items").EnumerateArray()
            .Where(x => x.GetProperty("id").GetGuid() == rx).Select(x => (JsonElement?)x).FirstOrDefault();

    [Fact]
    public async Task A_part_sale_stays_in_the_queue_and_the_rest_clears_it()
    {
        var (h, batch, rx) = await SeedAsync();
        Assert.NotNull(await Waiting(h, rx));

        var first = await Sell(h, batch, rx, 4);
        Assert.Equal(HttpStatusCode.Created, first.Status);
        Assert.Contains("RX-", first.Body);   // the sale carries the prescription number
        var part = (await Waiting(h, rx))!.Value;
        Assert.Equal("Partially Dispensed", part.GetProperty("status").GetString());
        Assert.Equal(4, part.GetProperty("items")[0].GetProperty("dispensedQuantity").GetInt32());

        // The old whole-prescription dispense would deduct all 10 again.
        Assert.Equal(HttpStatusCode.BadRequest, (await h.Admin.SendAsync(HttpMethod.Put, $"/api/v1/pharmacy/prescriptions/{rx}/dispense")).Status);

        Assert.Equal(HttpStatusCode.Created, (await Sell(h, batch, rx, 6)).Status);
        Assert.Null(await Waiting(h, rx));
        Assert.Equal(HttpStatusCode.Conflict, (await Sell(h, batch, rx, 1)).Status);
    }

    [Fact]
    public async Task Another_hospital_cannot_sell_against_the_prescription()
    {
        var (_, _, rx) = await SeedAsync();
        var (other, batch, _) = await SeedAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Sell(other, batch, rx, 1)).Status);
        Assert.Null(await Waiting(other, rx));
    }
}
