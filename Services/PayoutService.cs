using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

/// <summary>
/// Doctor and referral-doctor payments. Shares are calculated from money actually collected on OP bills, IP bills and
/// OP pharmacy sales, using each recipient's configured percentages, and stored as a snapshot (PayoutEntry).
/// Both recipient types share every line of this code; only the percentage source differs.
/// </summary>
public class PayoutService
{
    public const string Doctor = "Doctor", Referral = "Referral";
    public static readonly IReadOnlyList<string> PaymentModes = new[] { "Cash", "PhonePe", "UPI", "Card" };
    private const int Batch = 200, MaxBatchesPerSync = 25;

    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly INumberSequence _numbers;
    private readonly IAuditLog _audit;

    private readonly IDoctorAccess _doctors;
    private Guid? _me;

    public PayoutService(IAppDbContext db, ICurrentUserService user, INumberSequence numbers, IAuditLog audit, IDoctorAccess? doctors = null)
    {
        _db = db; _user = user; _numbers = numbers; _audit = audit;
        _doctors = doctors ?? NoDoctorAccess.Instance;
    }

    /// <summary>A doctor account sees only its own doctor share: never referral payouts, never other doctors, and cannot settle anything.</summary>
    private async Task ScopeAsync(string type, bool write = false)
    {
        _me = await _doctors.RestrictedDoctorIdAsync();
        if (_me == null) return;
        if (write || type != Doctor) throw AppException.Http(403, new { message = "This is not available to a doctor account." });
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });

    private static string Type(string? t) => string.Equals(t, "referral", StringComparison.OrdinalIgnoreCase) ? Referral
        : string.Equals(t, "doctor", StringComparison.OrdinalIgnoreCase) ? Doctor : throw AppException.Http(400, new { message = "Payments are for doctors or referral doctors." });

    // ---------------------------------------------------------------- accrual

    private sealed class Event
    {
        public string SourceType = "", BillNumber = "", PatientType = "OP";
        public Guid SourceId, RefId;
        public DateTime BillDate, CollectedAt;
        public Patient Patient = null!;
        public bool Ip;
        public Guid? DefaultDoctorId;
        public List<(Guid? DoctorId, string Category, decimal Amount)> Parts = new();
    }

    /// <summary>Turns every not-yet-processed collection into share entries. Safe to call any time: processed collections are marked and never counted twice.</summary>
    public async Task<int> SyncAsync()
    {
        var hospitalId = HospitalId;
        var created = 0;
        for (var i = 0; i < MaxBatchesPerSync; i++)
        {
            var events = new List<Event>();
            await LoadOpEventsAsync(hospitalId, events);
            await LoadIpEventsAsync(hospitalId, events);
            await LoadPharmacyEventsAsync(hospitalId, events);
            if (events.Count == 0) break;
            created += await CreditAsync(hospitalId, events);
        }
        return created;
    }

    private IQueryable<Guid> Marked(Guid hospitalId) => _db.PayoutCollectionMarks.Where(m => m.HospitalId == hospitalId).Select(m => m.RefId);

    private async Task LoadOpEventsAsync(Guid hospitalId, List<Event> into)
    {
        var marked = Marked(hospitalId);
        var pays = await _db.OpInvoicePayments.AsNoTracking()
            .Where(p => p.HospitalId == hospitalId && p.Amount > 0 && !marked.Contains(p.Id))
            .OrderBy(p => p.CreatedAtUtc).ThenBy(p => p.Id).Take(Batch).ToListAsync();
        if (pays.Count == 0) return;
        var invoiceIds = pays.Select(p => p.InvoiceId).Distinct().ToList();
        var invoices = await _db.OpInvoices.AsNoTracking().Include(i => i.Lines).Where(i => i.HospitalId == hospitalId && invoiceIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
        var allPays = await _db.OpInvoicePayments.AsNoTracking().Where(p => p.HospitalId == hospitalId && invoiceIds.Contains(p.InvoiceId) && p.Amount > 0)
            .Select(p => new { p.Id, p.InvoiceId, p.Amount, p.CreatedAtUtc }).ToListAsync();
        var patients = await PatientsAsync(hospitalId, invoices.Values.Select(i => i.PatientId));
        foreach (var p in pays)
        {
            if (!invoices.TryGetValue(p.InvoiceId, out var inv) || !patients.TryGetValue(inv.PatientId, out var patient)) { into.Add(Skipped(p.Id)); continue; }
            var before = allPays.Where(x => x.InvoiceId == inv.Id && (x.CreatedAtUtc < p.CreatedAtUtc || x.CreatedAtUtc == p.CreatedAtUtc && x.Id.CompareTo(p.Id) < 0)).Sum(x => x.Amount);
            var effective = PayoutCalc.Creditable(inv.NetTotal, before, p.Amount);
            var lines = inv.Lines.ToList();
            var parts = PayoutCalc.Spread(effective, lines.Select(l => l.LineTotal).ToList());
            var ev = new Event
            {
                SourceType = "OP", PatientType = "OP", SourceId = inv.Id, RefId = p.Id, BillNumber = inv.InvoiceNumber, BillDate = inv.InvoiceDate,
                CollectedAt = p.CreatedAtUtc, Patient = patient, Ip = false, DefaultDoctorId = inv.DoctorId,
            };
            for (var i = 0; i < lines.Count; i++)
                if (PayoutCalc.OpCategory(lines[i].Category) is { } cat) ev.Parts.Add((inv.DoctorId, cat, parts[i]));
            into.Add(ev);
        }
    }

    private async Task LoadIpEventsAsync(Guid hospitalId, List<Event> into)
    {
        var marked = Marked(hospitalId);
        var pays = await _db.AdmissionPayments.AsNoTracking()
            .Where(p => p.HospitalId == hospitalId && p.Amount > 0 && !marked.Contains(p.Id) && p.Admission.Status == "Discharged")
            .OrderBy(p => p.CreatedAtUtc).ThenBy(p => p.Id).Take(Batch).ToListAsync();
        if (pays.Count == 0) return;
        var ids = pays.Select(p => p.AdmissionId).Distinct().ToList();
        var admissions = await _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hospitalId && ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id);
        var charges = (await _db.AdmissionCharges.AsNoTracking().Where(c => c.HospitalId == hospitalId && ids.Contains(c.AdmissionId)).ToListAsync()).ToLookup(c => c.AdmissionId);
        var allPays = await _db.AdmissionPayments.AsNoTracking().Where(p => p.HospitalId == hospitalId && ids.Contains(p.AdmissionId) && p.Amount > 0)
            .Select(p => new { p.Id, p.AdmissionId, p.Amount, p.CreatedAtUtc }).ToListAsync();
        var patients = await PatientsAsync(hospitalId, admissions.Values.Select(a => a.PatientId));
        foreach (var p in pays)
        {
            if (!admissions.TryGetValue(p.AdmissionId, out var adm) || !patients.TryGetValue(adm.PatientId, out var patient)) { into.Add(Skipped(p.Id)); continue; }
            var before = allPays.Where(x => x.AdmissionId == adm.Id && (x.CreatedAtUtc < p.CreatedAtUtc || x.CreatedAtUtc == p.CreatedAtUtc && x.Id.CompareTo(p.Id) < 0)).Sum(x => x.Amount);
            var effective = PayoutCalc.Creditable(adm.NetTotal, before, p.Amount);
            var lines = charges[adm.Id].ToList();
            var parts = PayoutCalc.Spread(effective, lines.Select(l => l.TotalPrice).ToList());
            var ev = new Event
            {
                SourceType = "IP", PatientType = "IP", SourceId = adm.Id, RefId = p.Id, BillNumber = adm.AdmissionNumber, BillDate = adm.DischargeDate ?? adm.UpdatedAtUtc,
                CollectedAt = p.PaymentDate, Patient = patient, Ip = true, DefaultDoctorId = adm.DoctorId,
            };
            for (var i = 0; i < lines.Count; i++)
                if (PayoutCalc.IpCategory(lines[i].Category) is { } cat) ev.Parts.Add((lines[i].DoctorId ?? adm.DoctorId, cat, parts[i]));
            into.Add(ev);
        }
    }

    private async Task LoadPharmacyEventsAsync(Guid hospitalId, List<Event> into)
    {
        var marked = Marked(hospitalId);
        // IP pharmacy reaches the bill as an admission charge, so only outpatient sales are taken here.
        var sales = await _db.PharmacySales.AsNoTracking()
            .Where(s => s.HospitalId == hospitalId && s.AdmissionId == null && s.Total > 0 && !marked.Contains(s.Id))
            .OrderBy(s => s.SoldAtUtc).ThenBy(s => s.Id).Take(Batch).ToListAsync();
        if (sales.Count == 0) return;
        var patients = await PatientsAsync(hospitalId, sales.Where(s => s.PatientId != null).Select(s => s.PatientId!.Value));
        var pids = patients.Keys.ToList();
        var invoices = await _db.OpInvoices.AsNoTracking().Where(i => i.HospitalId == hospitalId && i.DoctorId != null && pids.Contains(i.PatientId))
            .Select(i => new { i.PatientId, i.DoctorId, i.InvoiceDate }).ToListAsync();
        foreach (var s in sales)
        {
            if (s.PatientId is not { } pid || !patients.TryGetValue(pid, out var patient)) { into.Add(Skipped(s.Id)); continue; }
            var doctor = invoices.Where(i => i.PatientId == pid && i.InvoiceDate <= s.SoldAtUtc).OrderByDescending(i => i.InvoiceDate).Select(i => i.DoctorId).FirstOrDefault();
            var ev = new Event
            {
                SourceType = "Pharmacy", PatientType = "OP", SourceId = s.Id, RefId = s.Id, BillNumber = s.SaleNumber, BillDate = s.SoldAtUtc,
                CollectedAt = s.SoldAtUtc, Patient = patient, Ip = false, DefaultDoctorId = doctor,
            };
            ev.Parts.Add((doctor, PayoutCalc.Pharmacy, s.Total));
            into.Add(ev);
        }
    }

    private static Event Skipped(Guid refId) => new() { RefId = refId };

    private async Task<Dictionary<Guid, Patient>> PatientsAsync(Guid hospitalId, IEnumerable<Guid> ids)
    {
        var list = ids.Distinct().ToList();
        return await _db.Patients.AsNoTracking().Where(p => p.HospitalId == hospitalId && list.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
    }

    private async Task<int> CreditAsync(Guid hospitalId, List<Event> events)
    {
        var doctorIds = events.SelectMany(e => e.Parts.Select(p => p.DoctorId)).Where(d => d.HasValue).Select(d => d!.Value).Distinct().ToList();
        var doctors = await _db.Doctors.AsNoTracking().Include(d => d.Employee).Where(d => d.HospitalId == hospitalId && doctorIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id);
        var tariffs = (await _db.DoctorTariffSchedules.AsNoTracking().Where(t => t.HospitalId == hospitalId && doctorIds.Contains(t.DoctorId)).ToListAsync()).ToLookup(t => t.DoctorId);
        var referrals = await _db.ReferralDoctors.AsNoTracking().Where(r => r.HospitalId == hospitalId).ToListAsync();
        var entries = new List<PayoutEntry>();

        foreach (var ev in events.Where(e => e.Parts.Count > 0))
        {
            // Doctor: each part goes to the doctor named on that line, at the tariff in force on the bill date.
            foreach (var group in ev.Parts.Where(p => p.DoctorId.HasValue && p.Amount > 0).GroupBy(p => (p.DoctorId!.Value, p.Category)))
            {
                var (doctorId, category) = group.Key;
                if (!doctors.TryGetValue(doctorId, out var doctor)) continue;
                var tariff = TariffAt(tariffs[doctorId], ev.BillDate);
                if (tariff == null) continue;
                Add(entries, hospitalId, Doctor, doctorId, DoctorName(doctor), ev, category, group.Sum(p => p.Amount), PayoutCalc.DoctorPercent(tariff, category, ev.Ip));
            }
            // Referral: the patient's registered referral doctor earns on every eligible part.
            var referral = ReferralOf(ev.Patient, referrals);
            if (referral != null)
                foreach (var group in ev.Parts.Where(p => p.Amount > 0).GroupBy(p => p.Category))
                    Add(entries, hospitalId, Referral, referral.Id, referral.Name, ev, group.Key, group.Sum(p => p.Amount), PayoutCalc.ReferralPercent(referral, group.Key, ev.Ip));
        }

        _db.PayoutEntries.AddRange(entries);
        var marks = events.Select(e => e.RefId).Distinct().Select(r => new PayoutCollectionMark { Id = Guid.NewGuid(), HospitalId = hospitalId, RefId = r }).ToList();
        _db.PayoutCollectionMarks.AddRange(marks);
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            // A parallel sync got there first: its entries stand, ours are dropped (the unique indexes guarantee nothing is counted twice).
            _db.PayoutEntries.RemoveRange(entries);   // Added rows: removing just detaches them
            _db.PayoutCollectionMarks.RemoveRange(marks);
            return 0;
        }
        return entries.Count;
    }

    private static void Add(List<PayoutEntry> into, Guid hospitalId, string type, Guid recipientId, string name, Event ev, string category, decimal amount, decimal percent)
    {
        if (amount <= 0 || percent <= 0) return;
        var (recipient, hospital) = PayoutCalc.Split(amount, percent);
        if (recipient <= 0) return;
        into.Add(new PayoutEntry
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId, RecipientType = type, RecipientId = recipientId, RecipientName = name,
            SourceType = ev.SourceType, SourceId = ev.SourceId, PaymentRefId = ev.RefId, BillNumber = ev.BillNumber,
            BillDateUtc = ev.BillDate, CollectedAtUtc = ev.CollectedAt,
            PatientId = ev.Patient.Id, PatientName = ev.Patient.FullName, PatientUhid = ev.Patient.Uhid, PatientType = ev.PatientType,
            Category = category, BilledAmount = amount, RecipientPercent = percent, RecipientAmount = recipient,
            HospitalPercent = 100 - percent, HospitalAmount = hospital,
        });
    }

    private static DoctorTariffSchedule? TariffAt(IEnumerable<DoctorTariffSchedule> all, DateTime billedAtUtc)
    {
        var day = DateOnly.FromDateTime(billedAtUtc);
        var covering = all.Where(t => t.EffectiveFromDate <= day && (t.EffectiveToDate == null || t.EffectiveToDate >= day)).ToList();
        return covering.Where(t => t.CreatedAtUtc <= billedAtUtc).OrderByDescending(t => t.CreatedAtUtc).FirstOrDefault()
               ?? covering.OrderBy(t => t.CreatedAtUtc).FirstOrDefault();
    }

    private static ReferralDoctor? ReferralOf(Patient patient, List<ReferralDoctor> referrals)
    {
        // The registration picked at patient creation is linked by id, so renaming the referral doctor later never loses its shares.
        if (patient.ReferralDoctorId is { } linked) return referrals.FirstOrDefault(r => r.Id == linked);
        var name = patient.RegistrationName?.Trim();
        if (string.IsNullOrEmpty(name)) return null;
        var phone = new string((patient.RegistrationPhone ?? "").Where(char.IsDigit).ToArray());
        return referrals.FirstOrDefault(r => string.Equals(r.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)
            && (phone.Length == 0 || new string((r.Phone ?? "").Where(char.IsDigit).ToArray()) == phone));
    }

    private static string DoctorName(Doctor d)
    {
        var name = d.Employee == null ? "Doctor" : $"{d.Employee.FirstName} {d.Employee.LastName}".Trim();
        return name.StartsWith("Dr", StringComparison.OrdinalIgnoreCase) ? name : "Dr. " + name;
    }

    // ---------------------------------------------------------------- reading

    private static DateTime LocalStartUtc(DateOnly d) => DateTime.SpecifyKind(d.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime();

    private IQueryable<PayoutEntry> Filtered(string type, PayoutQuery q)
    {
        var hospitalId = HospitalId;
        var query = _db.PayoutEntries.AsNoTracking().Where(e => e.HospitalId == hospitalId && e.RecipientType == type);
        if (_me != null) query = query.Where(e => e.RecipientId == _me.Value);
        if (!string.IsNullOrWhiteSpace(q.Recipient)) { var t = q.Recipient.Trim().ToLower(); query = query.Where(e => e.RecipientName.ToLower().Contains(t)); }
        if (!string.IsNullOrWhiteSpace(q.Patient)) { var t = q.Patient.Trim().ToLower(); query = query.Where(e => e.PatientName.ToLower().Contains(t)); }
        if (!string.IsNullOrWhiteSpace(q.Uhid)) { var t = q.Uhid.Trim().ToLower(); query = query.Where(e => e.PatientUhid.ToLower().Contains(t)); }
        if (!string.IsNullOrWhiteSpace(q.Bill)) { var t = q.Bill.Trim().ToLower(); query = query.Where(e => e.BillNumber.ToLower().Contains(t)); }
        if (q.PatientType is "OP" or "IP") query = query.Where(e => e.PatientType == q.PatientType);
        if (!string.IsNullOrWhiteSpace(q.Category)) query = query.Where(e => e.Category == q.Category);
        if (q.Status == "Pending") query = query.Where(e => e.SettlementId == null);
        else if (q.Status == "Settled") query = query.Where(e => e.SettlementId != null);
        if (q.From is { } from) { var f = LocalStartUtc(from); query = query.Where(e => e.CollectedAtUtc >= f); }
        if (q.To is { } to) { var t = LocalStartUtc(to.AddDays(1)); query = query.Where(e => e.CollectedAtUtc < t); }
        return query;
    }

    /// <summary>
    /// Per recipient: the net total of the bills their shares come from (generated) and the money collected on those bills so far
    /// (received). Each bill counts once however many payments or categories it produced.
    /// </summary>
    private async Task<Dictionary<Guid, (decimal Generated, decimal Received)>> FiguresByRecipientAsync(IQueryable<PayoutEntry> entries)
    {
        var result = new Dictionary<Guid, (decimal Generated, decimal Received)>();
        void Add(Guid id, decimal g, decimal r) { result.TryGetValue(id, out var x); result[id] = (x.Generated + g, x.Received + r); }
        var hospitalId = HospitalId;

        var op = entries.Where(e => e.SourceType == "OP").Select(e => new { e.RecipientId, e.SourceId }).Distinct();
        foreach (var x in await (from s in op join i in _db.OpInvoices.AsNoTracking() on s.SourceId equals i.Id where i.HospitalId == hospitalId
                                 group i by s.RecipientId into g select new { Id = g.Key, G = g.Sum(i => i.NetTotal), R = g.Sum(i => i.TotalPaid) }).ToListAsync())
            Add(x.Id, x.G, x.R);

        var ip = entries.Where(e => e.SourceType == "IP").Select(e => new { e.RecipientId, e.SourceId }).Distinct();
        foreach (var x in await (from s in ip join a in _db.Admissions.AsNoTracking() on s.SourceId equals a.Id where a.HospitalId == hospitalId
                                 group a by s.RecipientId into g select new { Id = g.Key, G = g.Sum(a => a.NetTotal) }).ToListAsync())
            Add(x.Id, x.G, 0);
        foreach (var x in await (from s in ip join p in _db.AdmissionPayments.AsNoTracking() on s.SourceId equals p.AdmissionId where p.HospitalId == hospitalId && p.Amount > 0
                                 group p by s.RecipientId into g select new { Id = g.Key, R = g.Sum(p => p.Amount) }).ToListAsync())
            Add(x.Id, 0, x.R);

        var rx = entries.Where(e => e.SourceType == "Pharmacy").Select(e => new { e.RecipientId, e.SourceId }).Distinct();
        foreach (var x in await (from s in rx join sale in _db.PharmacySales.AsNoTracking() on s.SourceId equals sale.Id where sale.HospitalId == hospitalId
                                 group sale by s.RecipientId into g select new { Id = g.Key, T = g.Sum(sale => sale.Total) }).ToListAsync())
            Add(x.Id, x.T, x.T);
        return result;
    }

    /// <summary>The same two figures per bill, for the bills of one page.</summary>
    private async Task<Dictionary<Guid, (decimal Generated, decimal Received)>> FiguresByBillAsync(IEnumerable<(string Type, Guid Id)> bills)
    {
        var result = new Dictionary<Guid, (decimal Generated, decimal Received)>();
        var hospitalId = HospitalId;
        var list = bills.ToList();
        var opIds = list.Where(b => b.Type == "OP").Select(b => b.Id).ToList();
        foreach (var i in await _db.OpInvoices.AsNoTracking().Where(i => i.HospitalId == hospitalId && opIds.Contains(i.Id)).Select(i => new { i.Id, i.NetTotal, i.TotalPaid }).ToListAsync())
            result[i.Id] = (i.NetTotal, i.TotalPaid);
        var ipIds = list.Where(b => b.Type == "IP").Select(b => b.Id).ToList();
        var paid = await _db.AdmissionPayments.AsNoTracking().Where(p => p.HospitalId == hospitalId && p.Amount > 0 && ipIds.Contains(p.AdmissionId))
            .GroupBy(p => p.AdmissionId).Select(g => new { Id = g.Key, R = g.Sum(p => p.Amount) }).ToDictionaryAsync(x => x.Id, x => x.R);
        foreach (var a in await _db.Admissions.AsNoTracking().Where(a => a.HospitalId == hospitalId && ipIds.Contains(a.Id)).Select(a => new { a.Id, a.NetTotal }).ToListAsync())
            result[a.Id] = (a.NetTotal, paid.TryGetValue(a.Id, out var r) ? r : 0);
        var rxIds = list.Where(b => b.Type == "Pharmacy").Select(b => b.Id).ToList();
        foreach (var s in await _db.PharmacySales.AsNoTracking().Where(s => s.HospitalId == hospitalId && rxIds.Contains(s.Id)).Select(s => new { s.Id, s.Total }).ToListAsync())
            result[s.Id] = (s.Total, s.Total);
        return result;
    }

    /// <summary>Running totals for one referral registration (zeros when nothing has been billed yet), shown when it is picked at patient creation.</summary>
    public async Task<PayoutReferralTotalsDto> GetReferralTotals(Guid registrationId)
    {
        await ScopeAsync(Referral);
        var hospitalId = HospitalId;
        var doctor = await _db.ReferralDoctors.AsNoTracking().FirstOrDefaultAsync(r => r.Id == registrationId && r.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Referral doctor not found." });
        await SyncAsync();
        var query = _db.PayoutEntries.AsNoTracking().Where(e => e.HospitalId == hospitalId && e.RecipientType == Referral && e.RecipientId == registrationId);
        var t = await query.GroupBy(_ => 1).Select(g => new
        {
            Billed = g.Sum(e => e.BilledAmount), R = g.Sum(e => e.RecipientAmount), H = g.Sum(e => e.HospitalAmount),
            Settled = g.Where(e => e.SettlementId != null).Sum(e => e.RecipientAmount), Outstanding = g.Where(e => e.SettlementId == null).Sum(e => e.RecipientAmount),
        }).FirstOrDefaultAsync();
        var figures = (await FiguresByRecipientAsync(query)).Values;
        return new PayoutReferralTotalsDto
        {
            RegistrationId = registrationId, RecipientName = doctor.Name,
            GeneratedAmount = figures.Sum(f => f.Generated), ReceivedAmount = figures.Sum(f => f.Received),
            BilledAmount = t?.Billed ?? 0, RecipientAmount = t?.R ?? 0, HospitalAmount = t?.H ?? 0, SettledAmount = t?.Settled ?? 0, OutstandingAmount = t?.Outstanding ?? 0,
        };
    }

    public async Task<PayoutSummaryDto> GetSummary(string typeName)
    {
        var type = Type(typeName);
        await ScopeAsync(type);
        await SyncAsync();
        var all = Filtered(type, new PayoutQuery());
        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var yearStart = new DateOnly(today.Year, 1, 1);
        DateTime d0 = LocalStartUtc(today), d1 = LocalStartUtc(weekStart), d2 = LocalStartUtc(monthStart), d3 = LocalStartUtc(yearStart);

        var totals = await all.GroupBy(_ => 1).Select(g => new
        {
            Today = g.Where(e => e.CollectedAtUtc >= d0).Sum(e => (decimal?)e.RecipientAmount) ?? 0,
            Week = g.Where(e => e.CollectedAtUtc >= d1).Sum(e => (decimal?)e.RecipientAmount) ?? 0,
            Month = g.Where(e => e.CollectedAtUtc >= d2).Sum(e => (decimal?)e.RecipientAmount) ?? 0,
            Year = g.Where(e => e.CollectedAtUtc >= d3).Sum(e => (decimal?)e.RecipientAmount) ?? 0,
            Settled = g.Where(e => e.SettlementId != null).Sum(e => (decimal?)e.RecipientAmount) ?? 0,
            Outstanding = g.Where(e => e.SettlementId == null).Sum(e => (decimal?)e.RecipientAmount) ?? 0,
            Hospital = g.Sum(e => (decimal?)e.HospitalAmount) ?? 0,
        }).FirstOrDefaultAsync();
        var recipients = await all.Select(e => e.RecipientId).Distinct().CountAsync();
        var patients = await all.Select(e => e.PatientId).Distinct().CountAsync();
        var pending = await all.Where(e => e.SettlementId == null).Select(e => e.RecipientId).Distinct().CountAsync();
        return new PayoutSummaryDto
        {
            Today = totals?.Today ?? 0, Week = totals?.Week ?? 0, Month = totals?.Month ?? 0, Year = totals?.Year ?? 0,
            Settled = totals?.Settled ?? 0, Outstanding = totals?.Outstanding ?? 0, HospitalRetained = totals?.Hospital ?? 0,
            RecipientCount = recipients, PatientCount = patients, PendingSettlements = pending,
            Categories = await CategoryTotalsAsync(all),
        };
    }

    private static async Task<List<PayoutCategoryTotalDto>> CategoryTotalsAsync(IQueryable<PayoutEntry> query)
    {
        var rows = await query.GroupBy(e => e.Category).Select(g => new { Category = g.Key, Billed = g.Sum(e => e.BilledAmount), R = g.Sum(e => e.RecipientAmount), H = g.Sum(e => e.HospitalAmount) }).ToListAsync();
        return PayoutCalc.Categories.Select(c =>
        {
            var r = rows.FirstOrDefault(x => x.Category == c);
            var billed = r?.Billed ?? 0;
            return new PayoutCategoryTotalDto
            {
                Category = c, BilledAmount = billed, RecipientAmount = r?.R ?? 0, HospitalAmount = r?.H ?? 0,
                RecipientPercent = billed == 0 ? 0 : Math.Round((r?.R ?? 0) / billed * 100, 2), HospitalPercent = billed == 0 ? 0 : Math.Round((r?.H ?? 0) / billed * 100, 2),
            };
        }).ToList();
    }

    public async Task<PayoutPageDto<PayoutRecipientDto>> GetRecipients(string typeName, PayoutQuery q)
    {
        var type = Type(typeName);
        await ScopeAsync(type);
        await SyncAsync();
        var page = Math.Max(q.Page, 1); var size = Math.Clamp(q.PageSize, 1, 100);
        var query = Filtered(type, q);
        var grouped = query.GroupBy(e => new { e.RecipientId, e.RecipientName }).Select(g => new
        {
            g.Key.RecipientId, g.Key.RecipientName,
            Patients = g.Select(e => e.PatientId).Distinct().Count(),
            Bills = g.Select(e => e.SourceId).Distinct().Count(),
            Billed = g.Sum(e => e.BilledAmount), Recipient = g.Sum(e => e.RecipientAmount), Hospital = g.Sum(e => e.HospitalAmount),
            Settled = g.Where(e => e.SettlementId != null).Sum(e => e.RecipientAmount),
            Outstanding = g.Where(e => e.SettlementId == null).Sum(e => e.RecipientAmount),
            Last = g.Max(e => e.CollectedAtUtc),
        });
        var total = await grouped.CountAsync();
        var rows = await grouped.OrderByDescending(g => g.Outstanding).ThenBy(g => g.RecipientName).Skip((page - 1) * size).Take(size).ToListAsync();
        var ids = rows.Select(r => r.RecipientId).ToList();
        var hospitalId = HospitalId;
        var figures = await FiguresByRecipientAsync(query.Where(e => ids.Contains(e.RecipientId)));
        var lastSettled = await _db.PayoutSettlements.AsNoTracking().Where(s => s.HospitalId == hospitalId && s.RecipientType == type && ids.Contains(s.RecipientId))
            .GroupBy(s => s.RecipientId).Select(g => new { Id = g.Key, At = g.Max(s => s.SettledAtUtc) }).ToDictionaryAsync(x => x.Id, x => x.At);
        return new PayoutPageDto<PayoutRecipientDto>
        {
            TotalCount = total, Page = page, PageSize = size,
            Items = rows.Select(r => new PayoutRecipientDto
            {
                RecipientId = r.RecipientId, RecipientName = r.RecipientName, PatientCount = r.Patients, BillCount = r.Bills, BilledAmount = r.Billed,
                GeneratedAmount = figures.TryGetValue(r.RecipientId, out var fg) ? fg.Generated : 0, ReceivedAmount = fg.Received,
                RecipientAmount = r.Recipient, HospitalAmount = r.Hospital, SettledAmount = r.Settled, OutstandingAmount = r.Outstanding,
                Status = r.Outstanding > 0 ? "Pending" : "Settled", LastSettledAtUtc = lastSettled.TryGetValue(r.RecipientId, out var at) ? at : null,
            }).ToList(),
        };
    }

    public async Task<PayoutRecipientDetailDto> GetDetail(string typeName, Guid recipientId, PayoutQuery q)
    {
        var type = Type(typeName);
        await ScopeAsync(type);
        var page = Math.Max(q.Page, 1); var size = Math.Clamp(q.PageSize, 1, 100);
        var query = Filtered(type, q).Where(e => e.RecipientId == recipientId);
        var name = await query.Select(e => e.RecipientName).FirstOrDefaultAsync()
            ?? throw AppException.Http(404, new { message = "No payments found for this recipient with these filters." });
        var totals = await query.GroupBy(_ => 1).Select(g => new
        {
            Billed = g.Sum(e => e.BilledAmount), R = g.Sum(e => e.RecipientAmount), H = g.Sum(e => e.HospitalAmount),
            Settled = g.Where(e => e.SettlementId != null).Sum(e => e.RecipientAmount), Outstanding = g.Where(e => e.SettlementId == null).Sum(e => e.RecipientAmount),
        }).FirstAsync();
        var bills = query.GroupBy(e => new { e.SourceId, e.SourceType }).Select(g => new { g.Key.SourceId, g.Key.SourceType, Last = g.Max(e => e.CollectedAtUtc) });
        var totalBills = await bills.CountAsync();
        var pageBills = await bills.OrderByDescending(b => b.Last).ThenBy(b => b.SourceId).Skip((page - 1) * size).Take(size).ToListAsync();
        var sourceIds = pageBills.Select(b => b.SourceId).ToList();
        var entries = await query.Where(e => sourceIds.Contains(e.SourceId)).Include(e => e.Settlement).ToListAsync();
        var billFigures = await FiguresByBillAsync(pageBills.Select(b => (b.SourceType, b.SourceId)));
        var recipientFigures = (await FiguresByRecipientAsync(query)).Values;
        var result = new List<PayoutBillDto>();
        foreach (var b in pageBills)
        {
            var rows = entries.Where(e => e.SourceId == b.SourceId).ToList();
            var first = rows[0];
            var unsettled = rows.Any(e => e.SettlementId == null);
            var settledRow = rows.Where(e => e.Settlement != null).OrderByDescending(e => e.Settlement!.SettledAtUtc).Select(e => e.Settlement).FirstOrDefault();
            result.Add(new PayoutBillDto
            {
                BillNumber = first.BillNumber, BillDateUtc = first.BillDateUtc, SourceType = first.SourceType, PatientName = first.PatientName, PatientUhid = first.PatientUhid,
                PatientType = first.PatientType,
                GeneratedAmount = billFigures.TryGetValue(b.SourceId, out var bf) ? bf.Generated : 0, ReceivedAmount = bf.Received,
                SettledAmount = rows.Where(e => e.SettlementId != null).Sum(e => e.RecipientAmount), OutstandingAmount = rows.Where(e => e.SettlementId == null).Sum(e => e.RecipientAmount),
                BilledAmount = rows.Sum(e => e.BilledAmount), RecipientAmount = rows.Sum(e => e.RecipientAmount), HospitalAmount = rows.Sum(e => e.HospitalAmount),
                Status = unsettled ? "Pending" : "Settled", SettledAtUtc = unsettled ? null : settledRow?.SettledAtUtc, SettlementNumber = unsettled ? null : settledRow?.SettlementNumber,
                Categories = PayoutCalc.Categories.Select(c => Total(c, rows.Where(e => e.Category == c).ToList())).Where(c => c.BilledAmount > 0).ToList(),
            });
        }
        return new PayoutRecipientDetailDto
        {
            RecipientId = recipientId, RecipientName = name, GeneratedAmount = recipientFigures.Sum(f => f.Generated), ReceivedAmount = recipientFigures.Sum(f => f.Received), BilledAmount = totals.Billed, RecipientAmount = totals.R, HospitalAmount = totals.H,
            SettledAmount = totals.Settled, OutstandingAmount = totals.Outstanding, TotalBills = totalBills, Page = page, PageSize = size,
            Categories = await CategoryTotalsAsync(query), Bills = result,
        };
    }

    private static PayoutCategoryTotalDto Total(string category, List<PayoutEntry> rows)
    {
        var billed = rows.Sum(e => e.BilledAmount); var r = rows.Sum(e => e.RecipientAmount); var h = rows.Sum(e => e.HospitalAmount);
        return new PayoutCategoryTotalDto
        {
            Category = category, BilledAmount = billed, RecipientAmount = r, HospitalAmount = h,
            RecipientPercent = billed == 0 ? 0 : Math.Round(r / billed * 100, 2), HospitalPercent = billed == 0 ? 0 : Math.Round(h / billed * 100, 2),
        };
    }

    public async Task<PayoutPageDto<PayoutSettlementDto>> GetSettlements(string typeName, PayoutQuery q)
    {
        var type = Type(typeName);
        await ScopeAsync(type);
        var hospitalId = HospitalId;
        var page = Math.Max(q.Page, 1); var size = Math.Clamp(q.PageSize, 1, 100);
        var query = _db.PayoutSettlements.AsNoTracking().Where(s => s.HospitalId == hospitalId && s.RecipientType == type);
        if (_me != null) query = query.Where(s => s.RecipientId == _me.Value);
        if (!string.IsNullOrWhiteSpace(q.Recipient)) { var t = q.Recipient.Trim().ToLower(); query = query.Where(s => s.RecipientName.ToLower().Contains(t)); }
        if (q.From is { } from) { var f = LocalStartUtc(from); query = query.Where(s => s.SettledAtUtc >= f); }
        if (q.To is { } to) { var t = LocalStartUtc(to.AddDays(1)); query = query.Where(s => s.SettledAtUtc < t); }
        var total = await query.CountAsync();
        var rows = await query.OrderByDescending(s => s.SettledAtUtc).ThenBy(s => s.Id).Skip((page - 1) * size).Take(size).ToListAsync();
        return new PayoutPageDto<PayoutSettlementDto> { TotalCount = total, Page = page, PageSize = size, Items = rows.Select(ToDto).ToList() };
    }

    // ---------------------------------------------------------------- settling

    /// <summary>Settles every pending share of one recipient in one transaction. The settlement time is the server's clock; nothing about it comes from the caller.</summary>
    public async Task<PayoutSettlementDto> Settle(string typeName, Guid recipientId, PayoutSettleRequest r)
    {
        var type = Type(typeName);
        await ScopeAsync(type, write: true);
        var hospitalId = HospitalId;
        var mode = PaymentModes.FirstOrDefault(m => string.Equals(m, r.PaymentMode?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw AppException.Http(400, new { message = "Choose a payment mode: Cash, PhonePe, UPI or Card." });
        var remarks = (r.Remarks ?? "").Trim();
        if (remarks.Length == 0) throw AppException.Http(400, new { message = "Enter the settlement remarks." });
        if (remarks.Length > 500) throw AppException.Http(400, new { message = "Remarks can be at most 500 characters." });

        await SyncAsync();
        // The production connection retries transient failures, which only allows transactions started through its execution strategy.
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
        await using var tx = await _db.Database.BeginTransactionAsync();
        var pendingQuery = _db.PayoutEntries.Where(e => e.HospitalId == hospitalId && e.RecipientType == type && e.RecipientId == recipientId && e.SettlementId == null);
        if (r.From is { } from) { var f = LocalStartUtc(from); pendingQuery = pendingQuery.Where(e => e.CollectedAtUtc >= f); }
        if (r.To is { } to) { var t = LocalStartUtc(to.AddDays(1)); pendingQuery = pendingQuery.Where(e => e.CollectedAtUtc < t); }
        var pending = await pendingQuery.Select(e => new { e.Id, e.RecipientName, e.BilledAmount, e.RecipientAmount, e.HospitalAmount }).ToListAsync();
        if (pending.Count == 0) throw AppException.Http(409, new { message = "There is nothing pending to settle for this recipient. It may already have been settled." });

        var year = DateTime.Now.Year;
        var settlement = new PayoutSettlement
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId, SettlementNumber = $"PS-{year}-{await _numbers.NextAsync(hospitalId, $"payout-settlement:{year}"):D5}",
            RecipientType = type, RecipientId = recipientId, RecipientName = pending[0].RecipientName, PaymentMode = mode, Remarks = remarks,
            Amount = pending.Sum(p => p.RecipientAmount), BilledAmount = pending.Sum(p => p.BilledAmount), HospitalAmount = pending.Sum(p => p.HospitalAmount),
            EntryCount = pending.Count, SettledAtUtc = DateTime.UtcNow, SettledByUserId = _user.UserId, SettledByName = _user.Username ?? "",
        };
        _db.PayoutSettlements.Add(settlement);
        await _db.SaveChangesAsync();

        var ids = pending.Select(p => p.Id).ToList();
        // Only rows still unsettled can be claimed; if anything was claimed by someone else meanwhile, the whole settlement is undone.
        var claimed = await _db.PayoutEntries.Where(e => ids.Contains(e.Id) && e.SettlementId == null).ExecuteUpdateAsync(s => s.SetProperty(e => e.SettlementId, settlement.Id));
        if (claimed != ids.Count)
        {
            await tx.RollbackAsync();
            throw AppException.Http(409, new { message = "Some of these payments were settled by someone else a moment ago. Refresh and try again." });
        }
        _audit.Record("payout.settled", nameof(PayoutSettlement), settlement.Id.ToString(),
            new { settlement.SettlementNumber, Recipient = settlement.RecipientName, Type = type, settlement.Amount, Mode = mode, Remarks = remarks, Entries = ids.Count });
        await tx.CommitAsync();
        return ToDto(settlement);
        });
    }

    private static PayoutSettlementDto ToDto(PayoutSettlement s) => new()
    {
        Id = s.Id, SettlementNumber = s.SettlementNumber, RecipientType = s.RecipientType, RecipientId = s.RecipientId, RecipientName = s.RecipientName,
        PaymentMode = s.PaymentMode, Remarks = s.Remarks, Amount = s.Amount, BilledAmount = s.BilledAmount, HospitalAmount = s.HospitalAmount,
        EntryCount = s.EntryCount, SettledAtUtc = s.SettledAtUtc, SettledByName = s.SettledByName,
    };
}
