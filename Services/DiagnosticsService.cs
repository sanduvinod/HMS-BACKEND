using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

internal static class DiagnosticJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
    public static List<T> List<T>(string? json) { try { return JsonSerializer.Deserialize<List<T>>(string.IsNullOrWhiteSpace(json) ? "[]" : json, Options) ?? new(); } catch (JsonException) { return new(); } }
    public static string Write<T>(List<T> items) => JsonSerializer.Serialize(items, Options);
}

public static class DiagnosticRanges
{
    private static string Num(decimal v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    public static string RangeFor(DiagnosticParamDto p, string? gender)
    {
        var female = string.Equals(gender, "Female", StringComparison.OrdinalIgnoreCase) && (p.LowF.HasValue || p.HighF.HasValue);
        var (lo, hi) = female ? (p.LowF, p.HighF) : (p.Low, p.High);
        if (p.Type == "text") return p.Normal ?? p.RangeText ?? "";
        if (lo.HasValue && hi.HasValue) return $"{Num(lo.Value)} - {Num(hi.Value)}";
        if (hi.HasValue) return "< " + Num(hi.Value);
        if (lo.HasValue) return "> " + Num(lo.Value);
        return p.RangeText ?? "";
    }

    public static string Flag(DiagnosticParamDto p, string? gender, string value)
    {
        var v = (value ?? "").Trim();
        if (v.Length == 0) return "";
        if (p.Type == "text")
            return string.IsNullOrWhiteSpace(p.Normal) ? "" : (string.Equals(v, p.Normal.Trim(), StringComparison.OrdinalIgnoreCase) ? "Normal" : "Abnormal");
        var female = string.Equals(gender, "Female", StringComparison.OrdinalIgnoreCase) && (p.LowF.HasValue || p.HighF.HasValue);
        var (lo, hi) = female ? (p.LowF, p.HighF) : (p.Low, p.High);
        if (!lo.HasValue && !hi.HasValue) return "";
        if (!decimal.TryParse(v.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var n)) return "";
        if (lo.HasValue && n < lo.Value) return "Low";
        if (hi.HasValue && n > hi.Value) return "High";
        return "Normal";
    }
}

public static class DiagnosticOrdering
{
    public static bool IsDiagnostic(string? category) => category is not null && (category.Equals("Laboratory", StringComparison.OrdinalIgnoreCase) || category.Equals("Radiology", StringComparison.OrdinalIgnoreCase));

    public static async Task<DiagnosticCatalogTest?> FindTestAsync(IAppDbContext db, Guid hospitalId, string department, string name)
    {
        var key = name.Trim().ToLowerInvariant();
        var own = await db.DiagnosticCatalogTests.AsNoTracking().FirstOrDefaultAsync(t => t.HospitalId == hospitalId && t.Department == department && t.NameKey == key);
        if (own != null) return own;
        var replaced = db.DiagnosticCatalogTests.Where(t => t.HospitalId == hospitalId && t.BaseTestId != null).Select(t => t.BaseTestId);
        return await db.DiagnosticCatalogTests.AsNoTracking().FirstOrDefaultAsync(t => t.HospitalId == null && t.Department == department && t.NameKey == key && !replaced.Contains(t.Id));
    }

    public static async Task<List<DiagnosticOrder>> AddAsync(IAppDbContext db, INumberSequence numbers, Guid hospitalId, Guid patientId, string patientName, string? doctor,
        string source, Guid? invoiceId, Guid? admissionId, string category, string serviceName, int quantity, string status = "Ordered")
    {
        var created = new List<DiagnosticOrder>();
        if (!IsDiagnostic(category) || quantity < 1) return created;
        var department = category.Equals("Radiology", StringComparison.OrdinalIgnoreCase) ? "Radiology" : "Laboratory";
        var match = await FindTestAsync(db, hospitalId, department, serviceName);
        var prefix = department == "Radiology" ? "RD" : "LB";
        for (var i = 0; i < quantity; i++)
        {
            var n = await numbers.NextAsync(hospitalId, "dx-order:" + prefix);
            var order = new DiagnosticOrder
            {
                HospitalId = hospitalId, OrderNumber = $"{prefix}-{n:D5}", Department = department, PatientId = patientId, PatientName = patientName,
                TestName = serviceName.Trim(), CatalogTestId = match?.Id, Source = source, InvoiceId = invoiceId, AdmissionId = admissionId, DoctorName = doctor, Status = status,
                History = $"{DateTime.Now:dd MMM yyyy HH:mm} · Ordered from {source}" + (status == AwaitingPayment ? " · held until the OP invoice is paid" : ""),
            };
            db.DiagnosticOrders.Add(order);
            created.Add(order);
        }
        return created;
    }

    public const string AwaitingPayment = "AwaitingPayment";

    /// <summary>The status a new order of an OP invoice starts in: held until the whole invoice is paid.</summary>
    public static string InitialStatus(string? invoicePaymentStatus) => invoicePaymentStatus == "Paid" ? "Ordered" : AwaitingPayment;

    /// <summary>Releases the held orders of a fully paid OP invoice to the department worklists; the change notifications then tell the departments.</summary>
    public static async Task<int> ReleaseAsync(IAppDbContext db, Guid hospitalId, Guid invoiceId, string invoiceNumber, string? actor)
    {
        var held = await db.DiagnosticOrders.Where(o => o.HospitalId == hospitalId && o.InvoiceId == invoiceId && o.Status == AwaitingPayment).ToListAsync();
        foreach (var o in held)
        {
            o.Status = "Ordered"; o.UpdatedAtUtc = DateTime.UtcNow;
            o.History = (o.History == null ? "" : o.History + "\n") + $"{DateTime.Now:dd MMM yyyy HH:mm} · Released after payment of {invoiceNumber}";
        }
        return held.Count;
    }
}

public class DiagnosticsService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly IAuditLog _audit;

    private readonly IDoctorAccess _doctors;

    public DiagnosticsService(IAppDbContext db, ICurrentUserService user, IAuditLog audit, IDoctorAccess? doctors = null)
    {
        _db = db; _user = user; _audit = audit;
        _doctors = doctors ?? NoDoctorAccess.Instance;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });

    private bool CanSee(string department) => _user.Has(department == "Radiology" ? Permissions.RadiologyRead : Permissions.LabRead);
    private string[] VisibleDepartments() => new[] { "Laboratory", "Radiology" }.Where(CanSee).ToArray();

    private static readonly string[] Statuses = { "AwaitingPayment", "Ordered", "Collected", "ExternalSent", "Completed", "Cancelled" };

    public async Task<DiagnosticOrderPageDto> GetPage(DiagnosticOrderQuery q)
    {
        var hid = HospitalId;
        var departments = VisibleDepartments();
        if (!string.IsNullOrWhiteSpace(q.Department)) departments = departments.Where(d => d == q.Department).ToArray();
        if (departments.Length == 0) throw AppException.Http(403, new { message = "You do not have permission to view this worklist." });
        var page = Math.Max(1, q.Page); var size = Math.Clamp(q.PageSize, 1, 100);
        var external = q.Tab == "external";

        var all = _db.DiagnosticOrders.AsNoTracking().Where(o => o.HospitalId == hid && departments.Contains(o.Department));
        // A doctor sees only the lab and radiology orders of their own patients.
        var mine = await _doctors.AssignedPatientIdsAsync();
        if (mine != null) all = all.Where(o => mine.Contains(o.PatientId));
        var query = all.Where(o => external ? o.ExternalLabName != null : o.ExternalLabName == null);
        if (!string.IsNullOrWhiteSpace(q.Status) && Statuses.Contains(q.Status)) query = query.Where(o => o.Status == q.Status);
        if (external && q.Priority is "Awaited") query = query.Where(o => o.Status == "ExternalSent" && o.ExternalReceivedAtUtc == null);
        else if (external && q.Priority is "Received") query = query.Where(o => o.ExternalReceivedAtUtc != null);
        else if (!string.IsNullOrWhiteSpace(q.Priority) && !external) query = query.Where(o => o.Priority == q.Priority);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim().ToLower();
            query = query.Where(o => o.OrderNumber.ToLower().Contains(s) || o.PatientName.ToLower().Contains(s) || o.TestName.ToLower().Contains(s) || o.Source.ToLower().Contains(s)
                || (o.BoxNumber != null && o.BoxNumber.ToLower().Contains(s)) || _db.Patients.Any(p => p.Id == o.PatientId && p.Uhid.ToLower().Contains(s)));
        }
        var total = await query.CountAsync();
        var rows = await query.OrderBy(o => o.Status == "Completed" || o.Status == "Cancelled" ? 1 : 0).ThenByDescending(o => o.Priority == "Urgent").ThenByDescending(o => o.CreatedAtUtc)
            .Skip((page - 1) * size).Take(size).ToListAsync();
        var scope = all.Where(o => external ? o.ExternalLabName != null : o.ExternalLabName == null);
        var counts = await scope.GroupBy(o => o.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        var dayStart = DateTime.Now.Date.ToUniversalTime();
        return new DiagnosticOrderPageDto
        {
            Items = await ToDtos(rows, false), TotalCount = total, Page = page, PageSize = size,
            StatusCounts = counts.ToDictionary(c => c.Key, c => c.N),
            UrgentOpen = await all.CountAsync(o => o.Priority == "Urgent" && o.Status != "Completed" && o.Status != "Cancelled"),
            CompletedToday = await all.CountAsync(o => o.Status == "Completed" && o.ReleasedAtUtc >= dayStart),
            ExternalAwaited = await all.CountAsync(o => o.Status == "ExternalSent" && o.ExternalReceivedAtUtc == null),
            ExternalReceived = await all.CountAsync(o => o.Status == "ExternalSent" && o.ExternalReceivedAtUtc != null),
        };
    }

    /// <summary>Services received by a department: Today, Yesterday, Last 7 days and Last 30 days (the last two include today).
    /// "Received" counts orders that reached the worklist, so orders still held for payment and cancelled orders are left out.</summary>
    public async Task<DiagnosticDashboardDto> GetDashboard(string? department)
    {
        var hid = HospitalId;
        var dept = string.IsNullOrWhiteSpace(department) ? null : department.Trim();
        if (dept != null && dept != "Laboratory" && dept != "Radiology") throw AppException.Http(400, new { message = "Choose Laboratory or Radiology." });
        var departments = VisibleDepartments();
        if (dept != null) departments = departments.Where(d => d == dept).ToArray();
        if (departments.Length == 0) throw AppException.Http(403, new { message = "You do not have permission to view this dashboard." });

        var today = DateTime.Now.Date;
        var from = today.AddDays(-29);
        var fromUtc = from.ToUniversalTime();
        var scope = _db.DiagnosticOrders.AsNoTracking().Where(o => o.HospitalId == hid && departments.Contains(o.Department) && o.CreatedAtUtc >= fromUtc
            && o.Status != AwaitingPaymentStatus && o.Status != "Cancelled");
        var mine = await _doctors.AssignedPatientIdsAsync();
        if (mine != null) scope = scope.Where(o => mine.Contains(o.PatientId));
        var rows = (await scope.Select(o => new { o.CreatedAtUtc, o.Status }).ToListAsync())
            .Select(o => new { Day = o.CreatedAtUtc.ToLocalTime().Date, Done = o.Status == "Completed" }).ToList();

        DiagnosticPeriodCountDto Period(string key, string label, DateTime start, DateTime end)
        {
            var inRange = rows.Where(r => r.Day >= start && r.Day <= end).ToList();
            var done = inRange.Count(r => r.Done);
            return new DiagnosticPeriodCountDto { Key = key, Label = label, From = DateOnly.FromDateTime(start), To = DateOnly.FromDateTime(end), Received = inRange.Count, Completed = done, Pending = inRange.Count - done };
        }

        return new DiagnosticDashboardDto
        {
            Department = dept ?? (departments.Length == 1 ? departments[0] : "All"),
            Today = DateOnly.FromDateTime(today),
            Periods =
            {
                Period("today", "Today", today, today),
                Period("yesterday", "Yesterday", today.AddDays(-1), today.AddDays(-1)),
                Period("last7", "Last 7 days", today.AddDays(-6), today),
                Period("last30", "Last 30 days", from, today),
            },
        };
    }

    private const string AwaitingPaymentStatus = DiagnosticOrdering.AwaitingPayment;

    public async Task<List<ExternalProviderDto>> GetProviders(string? department, string? search)
    {
        var hid = HospitalId;
        var departments = VisibleDepartments();
        if (!string.IsNullOrWhiteSpace(department)) departments = departments.Where(d => d == department.Trim()).ToArray();
        if (departments.Length == 0) throw AppException.Http(403, new { message = "You do not have permission to view outside providers." });
        var q = _db.ExternalProviders.AsNoTracking().Where(p => p.HospitalId == hid && p.IsActive && departments.Contains(p.Department));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(p => p.Name.ToLower().Contains(s) || (p.Phone != null && p.Phone.Contains(s)) || (p.ContactPerson != null && p.ContactPerson.ToLower().Contains(s)));
        }
        return (await q.OrderBy(p => p.Name).Take(200).ToListAsync()).Select(ToDto).ToList();
    }

    private static ExternalProviderDto ToDto(ExternalProvider p) => new() { Id = p.Id, Department = p.Department, Name = p.Name, ContactPerson = p.ContactPerson, Phone = p.Phone, Address = p.Address };

    /// <summary>Finds the provider by name or registers it: the same outside service is never entered twice.</summary>
    private async Task<ExternalProvider> FindOrRegisterProvider(string department, ExternalProviderRequest req)
    {
        var name = (req.Name ?? "").Trim();
        if (name.Length == 0) throw AppException.Http(400, new { message = "Enter the name of the outside provider." });
        if (name.Length > 200) throw AppException.Http(400, new { message = "The provider name is too long." });
        var phone = string.IsNullOrWhiteSpace(req.Phone) ? null : req.Phone.Trim();
        if (phone != null && (phone.Length > 20 || phone.Any(c => !(char.IsDigit(c) || c is '+' or '-' or ' ' or '(' or ')'))))
            throw AppException.Http(400, new { message = "Enter a valid phone number." });
        var contact = string.IsNullOrWhiteSpace(req.ContactPerson) ? null : req.ContactPerson.Trim();
        var address = string.IsNullOrWhiteSpace(req.Address) ? null : req.Address.Trim();
        if ((contact?.Length ?? 0) > 150 || (address?.Length ?? 0) > 300) throw AppException.Http(400, new { message = "The contact person or address is too long." });
        var hid = HospitalId;
        var key = name.ToLowerInvariant();
        var existing = await _db.ExternalProviders.FirstOrDefaultAsync(p => p.HospitalId == hid && p.Department == department && p.NameKey == key);
        if (existing != null)
        {
            existing.IsActive = true;
            return existing;
        }
        var created = new ExternalProvider { HospitalId = hid, Department = department, Name = name, NameKey = key, ContactPerson = contact, Phone = phone, Address = address, CreatedBy = _user.Username };
        _db.ExternalProviders.Add(created);
        return created;
    }

    public async Task<DiagnosticOrderDto> Get(Guid id)
    {
        var o = await Load(id);
        return (await ToDtos(new List<DiagnosticOrder> { o }, true)).Single();
    }

    // ---- bulk Invoice button (driven by BulkInvoiceService) ----
    internal async Task<Dictionary<Guid, string?>> ReportProbe(List<Guid> ids)
    {
        var hid = HospitalId; var depts = VisibleDepartments();
        var q = _db.DiagnosticOrders.AsNoTracking().Where(o => o.HospitalId == hid && ids.Contains(o.Id) && depts.Contains(o.Department));
        var mine = await _doctors.AssignedPatientIdsAsync();
        if (mine != null) q = q.Where(o => mine.Contains(o.PatientId));
        var rows = await q.Select(o => new { o.Id, o.Status, Issued = o.ReportIssuedAtUtc != null }).ToListAsync();
        return rows.ToDictionary(r => r.Id, r => r.Status != "Completed" ? "The report can be issued only after it is completed." : null);
    }

    internal async Task<List<Guid>> ReportClaim(List<Guid> ids, DateTime now, string by)
    {
        var hid = HospitalId; var depts = VisibleDepartments();
        await _db.DiagnosticOrders.Where(o => o.HospitalId == hid && ids.Contains(o.Id) && depts.Contains(o.Department) && o.Status == "Completed" && o.ReportIssuedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.ReportIssuedAtUtc, now).SetProperty(o => o.ReportIssuedBy, by));
        return await _db.DiagnosticOrders.Where(o => o.HospitalId == hid && ids.Contains(o.Id) && o.ReportIssuedAtUtc == now && o.ReportIssuedBy == by).Select(o => o.Id).ToListAsync();
    }

    internal async Task<Dictionary<Guid, DiagnosticOrderDto>> ReportLoad(List<Guid> ids)
    {
        var rows = await _db.DiagnosticOrders.AsNoTracking().Where(o => ids.Contains(o.Id)).ToListAsync();
        return (await ToDtos(rows, true)).ToDictionary(d => d.Id);
    }

    private async Task<DiagnosticOrder> Load(Guid id)
    {
        var hid = HospitalId;
        var o = await _db.DiagnosticOrders.FirstOrDefaultAsync(x => x.Id == id && x.HospitalId == hid) ?? throw AppException.Http(404, new { message = "Order not found." });
        if (!CanSee(o.Department)) throw AppException.Http(403, new { message = "You do not have permission to view this order." });
        await _doctors.EnsurePatientAsync(o.PatientId);
        return o;
    }

    private static string AgeText(Patient p)
    {
        if (!p.Dob.HasValue) return p.AgeYears.HasValue ? $"{p.AgeYears}Y" : "";
        var d = p.Dob.Value; var t = DateOnly.FromDateTime(DateTime.Today);
        int y = t.Year - d.Year, m = t.Month - d.Month, days = t.Day - d.Day;
        if (days < 0) { m--; days += DateTime.DaysInMonth(t.AddMonths(-1).Year, t.AddMonths(-1).Month); }
        if (m < 0) { y--; m += 12; }
        return $"{Math.Max(y, 0)}Y {m}M {days}D";
    }

    private async Task<List<DiagnosticOrderDto>> ToDtos(List<DiagnosticOrder> rows, bool detail)
    {
        var patientIds = rows.Select(r => r.PatientId).Distinct().ToList();
        var patients = await _db.Patients.AsNoTracking().Where(p => patientIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        var catalogIds = rows.Where(r => r.CatalogTestId.HasValue).Select(r => r.CatalogTestId!.Value).Distinct().ToList();
        var catalog = detail ? await _db.DiagnosticCatalogTests.AsNoTracking().Where(t => catalogIds.Contains(t.Id)).ToDictionaryAsync(t => t.Id) : new();
        var invoiceIds = rows.Where(r => r.InvoiceId.HasValue).Select(r => r.InvoiceId!.Value).Distinct().ToList();
        var invoices = await _db.OpInvoices.AsNoTracking().Where(i => invoiceIds.Contains(i.Id)).Select(i => new { i.Id, i.InvoiceNumber, i.BalanceDue, i.PaymentMode }).ToDictionaryAsync(i => i.Id);
        var admissionIds = rows.Where(r => r.AdmissionId.HasValue).Select(r => r.AdmissionId!.Value).Distinct().ToList();
        var admissions = detail ? await _db.Admissions.AsNoTracking().Where(a => admissionIds.Contains(a.Id)).Select(a => new { a.Id, a.AdmissionNumber, Bed = a.Bed.BedNumber, a.RoomTier }).ToDictionaryAsync(a => a.Id) : new();
        var result = new List<DiagnosticOrderDto>();
        foreach (var o in rows)
        {
            patients.TryGetValue(o.PatientId, out var p);
            int? age = p == null ? null : (p.Dob.HasValue ? Math.Max(0, (int)((DateTime.Today - p.Dob.Value.ToDateTime(TimeOnly.MinValue)).TotalDays / 365.25)) : p.AgeYears);
            var inv = o.InvoiceId.HasValue && invoices.TryGetValue(o.InvoiceId.Value, out var iv) ? iv : null;
            var dto = new DiagnosticOrderDto
            {
                AllowedActions = RowActions.Diagnostic(o, _user),
                ReportIssued = o.ReportIssuedAtUtc != null, ReportIssuedAtUtc = o.ReportIssuedAtUtc,
                Id = o.Id, OrderNumber = o.OrderNumber, Department = o.Department, PatientId = o.PatientId, PatientName = o.PatientName, Uhid = p?.Uhid ?? "", Gender = p?.Gender, AgeYears = age,
                TestName = o.TestName, Source = o.Source, DoctorName = o.DoctorName, Priority = o.Priority, Status = o.Status, BoxNumber = o.BoxNumber,
                SampleCollectedAtUtc = o.SampleCollectedAtUtc, CollectedBy = o.CollectedBy, ExternalLabName = o.ExternalLabName, ExternalSentAtUtc = o.ExternalSentAtUtc,
                ExternalExpectedOn = o.ExternalExpectedOn, ExternalNote = o.ExternalNote, ExternalReceivedAtUtc = o.ExternalReceivedAtUtc,
                Findings = o.Findings, Impression = o.Impression, PreparedBy = o.ReleasedBy, CompletedAtUtc = o.ReleasedAtUtc, VerifiedBy = o.VerifiedBy, VerifiedByTitle = o.VerifiedByTitle,
                CreatedAtUtc = o.CreatedAtUtc, PaymentPending = inv != null && inv.BalanceDue > 0, BillNumber = inv?.InvoiceNumber,
            };
            if (detail)
            {
                dto.AgeText = p == null ? null : AgeText(p); dto.Mobile = p?.Phone;
                dto.Sponsor = inv != null ? (string.IsNullOrWhiteSpace(inv.PaymentMode) ? "CASH" : inv.PaymentMode.ToUpperInvariant()) : "IP";
                if (o.AdmissionId.HasValue && admissions.TryGetValue(o.AdmissionId.Value, out var adm)) { dto.AdmissionNumber = adm.AdmissionNumber; dto.Bed = $"{adm.RoomTier}/{adm.Bed}"; }
                dto.History = (o.History ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
                DiagnosticCatalogTest? test = o.CatalogTestId.HasValue && catalog.TryGetValue(o.CatalogTestId.Value, out var t) ? t : null;
                dto.Method = test?.Method; dto.Sample = test?.Sample;
                dto.Category = string.IsNullOrWhiteSpace(test?.Category) ? (o.Department == "Radiology" ? "Radiology" : "Laboratory") : test!.Category;
                var saved = DiagnosticJson.List<DiagnosticResultLine>(o.ResultsJson);
                var parameters = test == null ? new List<DiagnosticParamDto>() : DiagnosticJson.List<DiagnosticParamDto>(test.ParametersJson);
                if (o.Department == "Laboratory" && parameters.Count > 0)
                {
                    dto.Results = parameters.Select(pr =>
                    {
                        var s = saved.FirstOrDefault(x => x.Name == pr.Name);
                        var value = s?.Value ?? "";
                        var done = o.Status == "Completed" && s != null;
                        return new DiagnosticResultLine
                        {
                            Name = pr.Name, Unit = pr.Unit, Value = value, Group = pr.Group, Options = pr.Options,
                            Range = done ? s!.Range : DiagnosticRanges.RangeFor(pr, p?.Gender), Flag = done ? s!.Flag : DiagnosticRanges.Flag(pr, p?.Gender, value),
                        };
                    }).ToList();
                }
                else if (o.Department == "Laboratory") { dto.FreeForm = true; dto.Results = saved; }
                else dto.FreeForm = true;
            }
            result.Add(dto);
        }
        return result;
    }

    private bool Allowed(DiagnosticOrder o, string action) => (o.Department, action) switch
    {
        ("Laboratory", "collect") => _user.Has(Permissions.LabCollect),
        ("Laboratory", "enter") => _user.Has(Permissions.LabResults),
        ("Radiology", "collect") => _user.Has(Permissions.RadiologyReport),
        ("Radiology", "enter") => _user.Has(Permissions.RadiologyReport),
        _ => false,
    };

    private void Require(DiagnosticOrder o, string action)
    {
        if (!Allowed(o, action)) throw AppException.Http(403, new { message = "You do not have permission for this step." });
    }

    private static void NotHeld(DiagnosticOrder o)
    {
        if (o.Status == DiagnosticOrdering.AwaitingPayment)
            throw AppException.Http(409, new { code = "AWAITING_PAYMENT", message = "This order is held until the OP invoice is paid in full." });
    }

    private static void Log(DiagnosticOrder o, string user, string line) =>
        o.History = (string.IsNullOrEmpty(o.History) ? "" : o.History + "\n") + $"{DateTime.Now:dd MMM yyyy HH:mm} · {line} · {user}";

    private async Task ApplyResults(DiagnosticOrder o, SaveDiagnosticResultsRequest? req)
    {
        if (req == null) return;
        var patient = await _db.Patients.AsNoTracking().FirstOrDefaultAsync(p => p.Id == o.PatientId);
        DiagnosticCatalogTest? test = o.CatalogTestId.HasValue ? await _db.DiagnosticCatalogTests.AsNoTracking().FirstOrDefaultAsync(t => t.Id == o.CatalogTestId) : null;
        var parameters = test == null ? new List<DiagnosticParamDto>() : DiagnosticJson.List<DiagnosticParamDto>(test.ParametersJson);
        var incoming = req.Results ?? new List<DiagnosticResultLine>();
        List<DiagnosticResultLine> lines;
        if (o.Department == "Laboratory" && parameters.Count > 0)
        {
            lines = parameters.Select(pr =>
            {
                var value = (incoming.FirstOrDefault(x => x.Name == pr.Name)?.Value ?? "").Trim();
                if (value.Length > 80) throw AppException.Http(400, new { message = $"{pr.Name}: the value is too long." });
                return new DiagnosticResultLine { Name = pr.Name, Unit = pr.Unit, Value = value, Group = pr.Group, Range = DiagnosticRanges.RangeFor(pr, patient?.Gender), Flag = DiagnosticRanges.Flag(pr, patient?.Gender, value) };
            }).ToList();
        }
        else if (o.Department == "Laboratory")
        {
            if (incoming.Count > 60) throw AppException.Http(400, new { message = "Too many result rows." });
            lines = incoming.Where(r => !string.IsNullOrWhiteSpace(r.Name))
                .Select(r => new DiagnosticResultLine { Name = r.Name.Trim(), Unit = (r.Unit ?? "").Trim(), Value = (r.Value ?? "").Trim(), Range = (r.Range ?? "").Trim(), Flag = "" }).ToList();
        }
        else lines = new List<DiagnosticResultLine>();
        o.ResultsJson = DiagnosticJson.Write(lines);
        o.Findings = string.IsNullOrWhiteSpace(req.Findings) ? null : req.Findings.Trim();
        o.Impression = string.IsNullOrWhiteSpace(req.Impression) ? null : req.Impression.Trim();
    }

    private static bool CanEnter(DiagnosticOrder o) => o.Status == "Collected" || (o.Status == "ExternalSent" && o.ExternalReceivedAtUtc != null);

    public async Task<DiagnosticOrderDto> SaveResults(Guid id, SaveDiagnosticResultsRequest req)
    {
        var o = await Load(id);
        Require(o, "enter");
        NotHeld(o);
        if (!CanEnter(o)) throw AppException.Http(409, new { message = o.Status == "ExternalSent" ? "Record that the external result was received before entering values." : "Collect the sample before entering values." });
        await ApplyResults(o, req);
        await _db.SaveChangesAsync();
        return await Get(id);
    }

    public async Task<DiagnosticOrderDto> Transition(Guid id, DiagnosticTransitionRequest req)
    {
        var o = await Load(id);
        var user = _user.Username ?? "";
        var to = req.To?.Trim() ?? "";
        if (to != "Cancelled") NotHeld(o);
        var unit = o.Department == "Radiology" ? "case / film number" : "box number";
        switch (to)
        {
            case "Collected":
                Require(o, "collect");
                if (o.Status != "Ordered") throw AppException.Http(409, new { message = "The sample is already collected." });
                var box = req.BoxNumber?.Trim() ?? "";
                if (box.Length == 0) throw AppException.Http(400, new { message = $"Enter the {unit} {(o.Department == "Radiology" ? "to register the case" : "to collect the sample")}." });
                if (box.Length > 60) throw AppException.Http(400, new { message = $"The {unit} is too long." });
                o.BoxNumber = box; o.SampleCollectedAtUtc = DateTime.UtcNow; o.CollectedBy = user; o.Status = "Collected";
                Log(o, user, (o.Department == "Radiology" ? "Case registered, no. " : "Sample collected, box ") + box);
                break;
            case "ExternalSent":
                Require(o, "collect");
                if (o.Status != "Collected") throw AppException.Http(409, new { message = "Collect the sample before sending it to another laboratory." });
                ExternalProvider? provider = null;
                if (req.ExternalProviderId.HasValue)
                {
                    var pid = req.ExternalProviderId.Value; var phid = HospitalId;
                    provider = await _db.ExternalProviders.FirstOrDefaultAsync(p => p.Id == pid && p.HospitalId == phid && p.Department == o.Department && p.IsActive)
                        ?? throw AppException.Http(400, new { message = "That outside provider is not registered. Pick one from the list or add a new one." });
                }
                else if (req.NewProvider != null) provider = await FindOrRegisterProvider(o.Department, req.NewProvider);
                else if (!string.IsNullOrWhiteSpace(req.ExternalLabName)) provider = await FindOrRegisterProvider(o.Department, new ExternalProviderRequest { Name = req.ExternalLabName });
                if (provider == null) throw AppException.Http(400, new { message = "Choose the external laboratory or hospital, or add a new one." });
                o.ExternalLabName = provider.Name; o.ExternalSentAtUtc = DateTime.UtcNow; o.ExternalExpectedOn = req.ExternalExpectedOn;
                o.ExternalNote = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim(); o.ExternalReceivedAtUtc = null; o.Status = "ExternalSent";
                Log(o, user, "Sent to " + o.ExternalLabName);
                break;
            case "ExternalReceived":
                Require(o, "collect");
                if (o.Status != "ExternalSent" || o.ExternalReceivedAtUtc != null) throw AppException.Http(409, new { message = "This step is no longer available." });
                o.ExternalReceivedAtUtc = DateTime.UtcNow; Log(o, user, "Result received from " + o.ExternalLabName);
                break;
            case "Recall":
                Require(o, "collect");
                if (o.Status != "ExternalSent") throw AppException.Http(409, new { message = "This step is no longer available." });
                Log(o, user, "Brought back in-house from " + o.ExternalLabName);
                o.ExternalLabName = null; o.ExternalSentAtUtc = null; o.ExternalExpectedOn = null; o.ExternalNote = null; o.ExternalReceivedAtUtc = null; o.Status = "Collected";
                break;
            case "Completed":
                Require(o, "enter");
                if (!CanEnter(o)) throw AppException.Http(409, new { message = o.Status == "ExternalSent" ? "The external result has not been received yet." : "Collect the sample before submitting the report." });
                if (req.Report != null) await ApplyResults(o, req.Report);
                var lines = DiagnosticJson.List<DiagnosticResultLine>(o.ResultsJson);
                if (o.Department == "Laboratory")
                {
                    var empty = lines.Where(l => string.IsNullOrWhiteSpace(l.Value)).Select(l => l.Name).ToList();
                    if (lines.Count == 0 || empty.Count > 0)
                        throw AppException.Http(400, new { message = lines.Count == 0 ? "Enter the results before submitting." : "Enter a value for every parameter: " + string.Join(", ", empty.Take(4)) + (empty.Count > 4 ? "…" : "") });
                }
                else if (string.IsNullOrWhiteSpace(o.Findings) || string.IsNullOrWhiteSpace(o.Impression))
                    throw AppException.Http(400, new { message = "Enter the findings and the impression before submitting." });
                if (string.IsNullOrWhiteSpace(req.VerifiedBy)) throw AppException.Http(400, new { message = o.Department == "Radiology" ? "Enter the radiologist who verified the report." : "Enter the pathologist who verified the report." });
                o.VerifiedBy = req.VerifiedBy.Trim(); o.VerifiedByTitle = string.IsNullOrWhiteSpace(req.VerifiedByTitle) ? null : req.VerifiedByTitle.Trim();
                o.Status = "Completed"; o.ReleasedBy = user; o.ReleasedAtUtc = DateTime.UtcNow; Log(o, user, "Report completed");
                break;
            case "Cancelled":
                Require(o, "collect");
                if (o.Status is "Completed" or "Cancelled") throw AppException.Http(409, new { message = "This order is closed." });
                if (string.IsNullOrWhiteSpace(req.Reason)) throw AppException.Http(400, new { message = "Enter a reason." });
                o.Status = "Cancelled"; Log(o, user, "Cancelled: " + req.Reason.Trim());
                break;
            default:
                throw AppException.Http(400, new { message = "Unknown step." });
        }
        _audit.Record("diagnostic.order." + to.ToLowerInvariant(), nameof(DiagnosticOrder), o.Id.ToString(), new { o.OrderNumber, o.TestName, o.Status });
        await _db.SaveChangesAsync();
        return await Get(id);
    }
}

public class DiagnosticCatalogService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    public DiagnosticCatalogService(IAppDbContext db, ICurrentUserService user) { _db = db; _user = user; }

    private Guid? Scope => _user.IsPlatformAdmin ? null : (_user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." }));

    private static CatalogTestDto ToDto(DiagnosticCatalogTest t) => new()
    {
        Id = t.Id, Department = t.Department, Name = t.Name, Category = t.Category, Method = t.Method, Sample = t.Sample, Schedule = t.Schedule, ReportingTime = t.ReportingTime,
        Parameters = DiagnosticJson.List<DiagnosticParamDto>(t.ParametersJson), IsActive = t.IsActive,
        Source = t.HospitalId == null ? "Default" : (t.BaseTestId != null ? "Edited" : "Custom"),
    };

    private IQueryable<DiagnosticCatalogTest> Visible(Guid? scope)
    {
        var all = _db.DiagnosticCatalogTests.AsNoTracking();
        if (scope == null) return all.Where(t => t.HospitalId == null);
        var replaced = _db.DiagnosticCatalogTests.Where(t => t.HospitalId == scope && t.BaseTestId != null).Select(t => t.BaseTestId);
        return all.Where(t => t.HospitalId == scope || (t.HospitalId == null && !replaced.Contains(t.Id)));
    }

    public async Task<CatalogPageDto> GetPage(CatalogQuery q)
    {
        var page = Math.Max(1, q.Page); var size = Math.Clamp(q.PageSize, 1, 100);
        var all = Visible(Scope);
        var query = all;
        if (q.Department is "Laboratory" or "Radiology") query = query.Where(t => t.Department == q.Department);
        if (!string.IsNullOrWhiteSpace(q.Search)) { var s = q.Search.Trim().ToLower(); query = query.Where(t => t.NameKey.Contains(s) || (t.Method != null && t.Method.ToLower().Contains(s))); }
        var rows = await query.OrderBy(t => t.Department).ThenBy(t => t.Name).Skip((page - 1) * size).Take(size).ToListAsync();
        return new CatalogPageDto
        {
            Items = rows.Select(ToDto).ToList(), TotalCount = await query.CountAsync(), Page = page, PageSize = size,
            LabCount = await all.CountAsync(t => t.Department == "Laboratory"), RadiologyCount = await all.CountAsync(t => t.Department == "Radiology"),
        };
    }

    private static void Validate(CatalogTestDto r)
    {
        if (r.Department is not ("Laboratory" or "Radiology")) throw AppException.Http(400, new { message = "Choose Laboratory or Radiology." });
        if (string.IsNullOrWhiteSpace(r.Name) || r.Name.Trim().Length > 250) throw AppException.Http(400, new { message = "Enter the test name (up to 250 characters)." });
        if (r.Parameters.Count > 80) throw AppException.Http(400, new { message = "A test can have up to 80 parameters." });
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in r.Parameters)
        {
            if (string.IsNullOrWhiteSpace(p.Name)) throw AppException.Http(400, new { message = "Every parameter needs a name." });
            if (!names.Add(p.Name.Trim())) throw AppException.Http(400, new { message = $"{p.Name}: two parameters have the same name." });
            if (p.Type is not ("number" or "text")) throw AppException.Http(400, new { message = $"{p.Name}: the type must be number or text." });
            if (p.Low.HasValue && p.High.HasValue && p.Low > p.High) throw AppException.Http(400, new { message = $"{p.Name}: the minimum is above the maximum." });
            if (p.LowF.HasValue && p.HighF.HasValue && p.LowF > p.HighF) throw AppException.Http(400, new { message = $"{p.Name}: the female minimum is above the maximum." });
        }
    }

    private static void Apply(DiagnosticCatalogTest t, CatalogTestDto r)
    {
        t.Department = r.Department; t.Name = r.Name.Trim(); t.NameKey = r.Name.Trim().ToLowerInvariant(); t.Category = string.IsNullOrWhiteSpace(r.Category) ? null : r.Category.Trim();
        t.Method = r.Method?.Trim(); t.Sample = r.Sample?.Trim(); t.Schedule = r.Schedule?.Trim(); t.ReportingTime = r.ReportingTime?.Trim();
        foreach (var p in r.Parameters)
        {
            p.Name = p.Name.Trim(); p.Unit = (p.Unit ?? "").Trim(); p.Group = string.IsNullOrWhiteSpace(p.Group) ? null : p.Group.Trim();
            p.Options = p.Options?.Select(o => o.Trim()).Where(o => o.Length > 0).Distinct().ToList() is { Count: > 0 } o2 ? o2 : null;
        }
        t.ParametersJson = DiagnosticJson.Write(r.Parameters); t.IsActive = r.IsActive; t.UpdatedAtUtc = DateTime.UtcNow;
    }

    private async Task EnsureNameFree(Guid? scope, CatalogTestDto r, Guid? exceptId, Guid? exceptBase)
    {
        var key = r.Name.Trim().ToLowerInvariant();
        var clash = Visible(scope).Where(x => x.Department == r.Department && x.NameKey == key && x.Id != exceptId && x.Id != exceptBase);
        if (await clash.AnyAsync()) throw AppException.Http(409, new { message = "A test with this name already exists." });
    }

    public async Task<CatalogTestDto> Create(CatalogTestDto r)
    {
        Validate(r);
        var scope = Scope;
        await EnsureNameFree(scope, r, null, null);
        var t = new DiagnosticCatalogTest { HospitalId = scope }; Apply(t, r);
        _db.DiagnosticCatalogTests.Add(t);
        await _db.SaveChangesAsync();
        return ToDto(t);
    }

    public async Task<CatalogTestDto> Update(Guid id, CatalogTestDto r)
    {
        Validate(r);
        var scope = Scope;
        var t = await _db.DiagnosticCatalogTests.FirstOrDefaultAsync(x => x.Id == id && (x.HospitalId == scope || (scope != null && x.HospitalId == null))) ?? throw AppException.Http(404, new { message = "Test not found." });
        if (scope != null && t.HospitalId == null)
        {
            await EnsureNameFree(scope, r, null, t.Id);
            var copy = new DiagnosticCatalogTest { HospitalId = scope, BaseTestId = t.Id };
            Apply(copy, r);
            _db.DiagnosticCatalogTests.Add(copy);
            await _db.SaveChangesAsync();
            return ToDto(copy);
        }
        await EnsureNameFree(scope, r, t.Id, t.BaseTestId);
        Apply(t, r);
        await _db.SaveChangesAsync();
        return ToDto(t);
    }

    public async Task Delete(Guid id)
    {
        var scope = Scope;
        var t = await _db.DiagnosticCatalogTests.FirstOrDefaultAsync(x => x.Id == id && x.HospitalId == scope) ?? throw AppException.Http(404, new { message = scope == null ? "Test not found." : "Only your own tests can be removed. Edit a default instead." });
        _db.DiagnosticCatalogTests.Remove(t);
        await _db.SaveChangesAsync();
    }

    public static async Task SeedAsync(IAppDbContext db)
    {
        if (await db.DiagnosticCatalogTests.AnyAsync(t => t.HospitalId == null)) return;
        var path = System.IO.Path.Combine(AppContext.BaseDirectory, "Infrastructure", "Seed", "diagnostic-catalogue.json");
        if (!System.IO.File.Exists(path)) return;
        var items = JsonSerializer.Deserialize<List<SeedTest>>(await System.IO.File.ReadAllTextAsync(path), DiagnosticJson.Options) ?? new();
        var seen = new HashSet<string>();
        foreach (var s in items)
        {
            var key = s.Name.Trim().ToLowerInvariant();
            if (!seen.Add(s.Department + "|" + key)) continue;
            db.DiagnosticCatalogTests.Add(new DiagnosticCatalogTest
            {
                Department = s.Department, Category = s.Category, Name = s.Name.Trim(), NameKey = key, Method = s.Method, Sample = s.Sample, Schedule = s.Schedule, ReportingTime = s.ReportingTime,
                ParametersJson = DiagnosticJson.Write(s.Parameters),
            });
        }
        await db.SaveChangesAsync();
    }

    private class SeedTest
    {
        public string Department { get; set; } = "Laboratory";
        public string? Category { get; set; }
        public string Name { get; set; } = "";
        public string? Method { get; set; }
        public string? Sample { get; set; }
        public string? Schedule { get; set; }
        public string? ReportingTime { get; set; }
        public List<DiagnosticParamDto> Parameters { get; set; } = new();
    }
}
