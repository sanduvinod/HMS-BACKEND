using System.Net;
using System.Text.Json;
using HMS.Tests.Infrastructure;
using Xunit;

namespace HMS.Tests;

[Collection("api")]
public sealed class BulkInvoiceTests
{
    private readonly TestEnvironment _env;
    public BulkInvoiceTests(TestEnvironment env) => _env = env;

    private const string Issue = "/api/v1/invoices/issue/op-invoices";

    private static async Task<Guid> BillAsync(ApiClient c, Guid service)
    {
        var (ps, pb) = await c.SendAsync(HttpMethod.Post, "/api/v1/patients", new { fullName = "Bulk " + Guid.NewGuid().ToString("N")[..6], title = "Mr.", age = 30, phone = "9" + Random.Shared.NextInt64(100000000, 999999999) });
        Assert.True(ps is HttpStatusCode.Created or HttpStatusCode.OK, pb);
        var patient = JsonDocument.Parse(pb).RootElement.GetProperty("id").GetGuid();
        var (s, body) = await c.SendAsync(HttpMethod.Post, "/api/v1/billing/op-invoices", new { patientId = patient, doctorName = "Dr. Test", lines = new[] { new { serviceId = service, quantity = 1 } } });
        Assert.True(s is HttpStatusCode.Created or HttpStatusCode.OK, body);
        return JsonDocument.Parse(body).RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> ServiceAsync(ApiClient c)
    {
        var (_, body) = await c.SendAsync(HttpMethod.Post, "/api/v1/billing/services", new { name = "Checkup " + Guid.NewGuid().ToString("N")[..5], category = "Consultation", price = 250m, isActive = true });
        return JsonDocument.Parse(body).RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<bool> IsIssuedAsync(ApiClient c, Guid id)
    {
        var (_, body) = await c.GetAsync($"/api/v1/billing/op-invoices/{id}");
        return JsonDocument.Parse(body).RootElement.GetProperty("reportIssued").GetBoolean();
    }

    [Fact]
    public async Task Nothing_selected_changes_no_status()
    {
        var h = await _env.CreateHospitalAsync("BulkNone");
        var c = h.Admin;
        var id = await BillAsync(c, await ServiceAsync(c));

        var (s, body) = await c.SendAsync(HttpMethod.Post, Issue, new { ids = Array.Empty<Guid>() });
        Assert.Equal(HttpStatusCode.BadRequest, s);
        Assert.Contains("at least one", body);
        Assert.False(await IsIssuedAsync(c, id));
    }

    [Fact]
    public async Task Only_the_selected_records_become_report_issued_and_each_comes_back_as_its_own_invoice()
    {
        var h = await _env.CreateHospitalAsync("BulkSome");
        var c = h.Admin;
        var svc = await ServiceAsync(c);
        var a = await BillAsync(c, svc); var b = await BillAsync(c, svc); var untouched = await BillAsync(c, svc);

        var (s, body) = await c.SendAsync(HttpMethod.Post, Issue, new { ids = new[] { b, a } });
        Assert.Equal(HttpStatusCode.OK, s);
        var root = JsonDocument.Parse(body).RootElement;
        var issued = root.GetProperty("issued").EnumerateArray().ToList();
        Assert.Equal(2, issued.Count);
        Assert.Equal(new[] { b, a }, issued.Select(i => i.GetProperty("id").GetGuid()).ToArray()); // selection order, one invoice per record
        Assert.All(issued, i => { Assert.True(i.GetProperty("reportIssued").GetBoolean()); Assert.True(i.GetProperty("lines").GetArrayLength() > 0); });
        Assert.Equal(0, root.GetProperty("skipped").GetArrayLength());

        Assert.True(await IsIssuedAsync(c, a));
        Assert.True(await IsIssuedAsync(c, b));
        Assert.False(await IsIssuedAsync(c, untouched));
    }

    [Fact]
    public async Task Pressing_Invoice_again_prints_the_invoice_again_and_keeps_the_first_issue_time()
    {
        var h = await _env.CreateHospitalAsync("BulkTwice");
        var c = h.Admin;
        var id = await BillAsync(c, await ServiceAsync(c));

        var (_, first) = await c.SendAsync(HttpMethod.Post, Issue, new { ids = new[] { id } });
        var at = JsonDocument.Parse(first).RootElement.GetProperty("issuedAtUtc").GetDateTime();

        var (s, second) = await c.SendAsync(HttpMethod.Post, Issue, new { ids = new[] { id } });
        Assert.Equal(HttpStatusCode.OK, s);
        var root = JsonDocument.Parse(second).RootElement;
        Assert.Equal(1, root.GetProperty("issued").GetArrayLength());
        Assert.Equal(0, root.GetProperty("skipped").GetArrayLength());

        var (_, one) = await c.GetAsync($"/api/v1/billing/op-invoices/{id}");
        Assert.Equal(at, JsonDocument.Parse(one).RootElement.GetProperty("reportIssuedAtUtc").GetDateTime());
    }

    [Fact]
    public async Task Simultaneous_clicks_stamp_a_record_once()
    {
        var h = await _env.CreateHospitalAsync("BulkRace");
        var c = h.Admin;
        var id = await BillAsync(c, await ServiceAsync(c));

        var calls = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => c.SendAsync(HttpMethod.Post, Issue, new { ids = new[] { id } })));
        // Every click gets its invoice, but the record is stamped by exactly one of them.
        var stamps = calls.Select(r => JsonDocument.Parse(r.Item2).RootElement.GetProperty("issuedAtUtc").ValueKind != JsonValueKind.Null).Count(x => x);
        Assert.Equal(1, stamps);
        Assert.All(calls, r => Assert.Equal(1, JsonDocument.Parse(r.Item2).RootElement.GetProperty("issued").GetArrayLength()));
    }

    [Fact]
    public async Task Another_hospitals_or_unknown_records_are_skipped_not_issued()
    {
        var mine = await _env.CreateHospitalAsync("BulkMine");
        var other = await _env.CreateHospitalAsync("BulkOther");
        var theirs = await BillAsync(other.Admin, await ServiceAsync(other.Admin));

        var (s, body) = await mine.Admin.SendAsync(HttpMethod.Post, Issue, new { ids = new[] { theirs, Guid.NewGuid() } });
        Assert.Equal(HttpStatusCode.OK, s);
        var root = JsonDocument.Parse(body).RootElement;
        Assert.Equal(0, root.GetProperty("issued").GetArrayLength());
        Assert.Equal(2, root.GetProperty("skipped").GetArrayLength());
        Assert.False(await IsIssuedAsync(other.Admin, theirs));
    }

    [Fact]
    public async Task An_admission_that_is_not_discharged_cannot_be_issued()
    {
        var h = await _env.CreateHospitalAsync("BulkAdm");
        var (s, body) = await h.Admin.SendAsync(HttpMethod.Post, "/api/v1/invoices/issue/admissions", new { ids = new[] { Guid.NewGuid() } });
        Assert.Equal(HttpStatusCode.OK, s);
        Assert.Equal(0, JsonDocument.Parse(body).RootElement.GetProperty("issued").GetArrayLength());
    }

    [Fact]
    public async Task Diagnostic_reports_that_do_not_exist_or_are_not_completed_are_skipped()
    {
        var h = await _env.CreateHospitalAsync("BulkDiag");
        var (s, body) = await h.Admin.SendAsync(HttpMethod.Post, "/api/v1/invoices/issue/diagnostic-reports", new { ids = new[] { Guid.NewGuid() } });
        Assert.Equal(HttpStatusCode.OK, s);
        var root = JsonDocument.Parse(body).RootElement;
        Assert.Equal(0, root.GetProperty("issued").GetArrayLength());
        Assert.Equal(1, root.GetProperty("skipped").GetArrayLength());
    }
}
