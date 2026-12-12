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

public class MembershipsService
{
    public static readonly IReadOnlyList<string> ServiceNames = new[] { "OP consultation", "IP billing", "ICU", "Pharmacy" };

    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly INumberSequence _numbers;

    private readonly IDoctorAccess _doctors;

    public MembershipsService(IAppDbContext db, ICurrentUserService user, INumberSequence numbers, IDoctorAccess? doctors = null)
    {
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _db = db;
        _user = user;
        _numbers = numbers;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public async Task<List<MembershipPlanDto>> GetPlans()
    {
        var hospitalId = HospitalId;
        var rows = await _db.MembershipPlans.Where(p => p.HospitalId == hospitalId).OrderByDescending(p => p.CreatedAtUtc).ThenBy(p => p.Name).ToListAsync();
        return rows.Select(ToDto).ToList();
    }

    public async Task<MembershipPlanPageDto> GetPlanPage(MembershipPlanQuery q)
    {
        var hospitalId = HospitalId;
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);
        var all = _db.MembershipPlans.AsNoTracking().Where(p => p.HospitalId == hospitalId);
        var totalAll = await all.CountAsync();
        var activeCount = await all.CountAsync(p => p.IsActive);

        var filtered = all;
        var term = q.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term)) filtered = filtered.Where(p => p.Name.ToLower().Contains(term));
        if (string.Equals(q.Status, "Active", StringComparison.OrdinalIgnoreCase)) filtered = filtered.Where(p => p.IsActive);
        else if (string.Equals(q.Status, "Inactive", StringComparison.OrdinalIgnoreCase)) filtered = filtered.Where(p => !p.IsActive);
        var totalCount = await filtered.CountAsync();

        var desc = !string.Equals(q.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<MembershipPlan> ordered = (q.SortBy?.ToLowerInvariant()) switch
        {
            "name" => desc ? filtered.OrderByDescending(p => p.Name) : filtered.OrderBy(p => p.Name),
            "months" => desc ? filtered.OrderByDescending(p => p.Months) : filtered.OrderBy(p => p.Months),
            "discount" => desc ? filtered.OrderByDescending(p => p.DiscountPercent) : filtered.OrderBy(p => p.DiscountPercent),
            "fee" => desc ? filtered.OrderByDescending(p => p.PurchaseFee) : filtered.OrderBy(p => p.PurchaseFee),
            _ => desc ? filtered.OrderByDescending(p => p.CreatedAtUtc) : filtered.OrderBy(p => p.CreatedAtUtc),
        };
        var rows = await ordered.ThenBy(p => p.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new MembershipPlanPageDto { Items = rows.Select(ToDto).ToList(), TotalCount = totalCount, TotalAll = totalAll, ActiveCount = activeCount, Page = page, PageSize = pageSize };
    }

    public async Task<MembershipPlanDto> CreatePlan(SaveMembershipPlanRequest request)
    {
        var hospitalId = HospitalId;
        var plan = new MembershipPlan { Id = Guid.NewGuid(), HospitalId = hospitalId };
        await ApplyAsync(plan, request);
        _db.MembershipPlans.Add(plan);
        await _db.SaveChangesAsync();
        return ToDto(plan);
    }

    public async Task<MembershipPlanDto> UpdatePlan(Guid id, SaveMembershipPlanRequest request)
    {
        var hospitalId = HospitalId;
        var plan = await _db.MembershipPlans.FirstOrDefaultAsync(p => p.Id == id && p.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Membership plan not found." });
        await ApplyAsync(plan, request);
        await _db.SaveChangesAsync();
        return ToDto(plan);
    }

    private async Task ApplyAsync(MembershipPlan plan, SaveMembershipPlanRequest r)
    {
        var name = (r.Name ?? "").Trim();
        if (name.Length == 0 || name.Length > 100 || r.Months < 1 || r.Months > 60 || r.DiscountPercent < 0 || r.DiscountPercent > 100
            || r.PurchaseFee < 0 || r.RenewalFee < 0 || r.PurchaseFee != Math.Round(r.PurchaseFee, 2) || r.RenewalFee != Math.Round(r.RenewalFee, 2)
            || r.DiscountPercent != Math.Round(r.DiscountPercent, 2))
            throw AppException.Http(400, new { message = "Enter name, 1–60 months, discount 0–100%, and valid fees." });
        var services = (r.Services ?? new List<string>()).Select(s => (s ?? "").Trim()).Distinct().ToList();
        if (services.Count == 0 || services.Any(s => !ServiceNames.Contains(s)))
            throw AppException.Http(400, new { message = "Select at least one eligible department." });
        var lower = name.ToLower();
        if (await _db.MembershipPlans.AnyAsync(p => p.HospitalId == plan.HospitalId && p.Id != plan.Id && p.Name.ToLower() == lower))
            throw AppException.Http(409, new { message = "Plan name already exists." });
        plan.Name = name;
        plan.Months = r.Months;
        plan.DiscountPercent = r.DiscountPercent;
        plan.PurchaseFee = r.PurchaseFee;
        plan.RenewalFee = r.RenewalFee;
        plan.IncludesPharmacy = r.IncludesPharmacy;
        plan.IsActive = r.IsActive ?? true;
        plan.Services = ServiceNames.Where(services.Contains).ToList();
    }

    public async Task<List<PatientMembershipDto>> GetMemberships(Guid? patientId)
    {
        var hospitalId = HospitalId;
        var q = _db.PatientMemberships.Include(m => m.Patient).Where(m => m.HospitalId == hospitalId);
        if (patientId.HasValue) q = q.Where(m => m.PatientId == patientId.Value);
        var mine = await _doctors.AssignedPatientIdsAsync();
        if (mine != null) q = q.Where(m => mine.Contains(m.PatientId));
        var rows = await q.OrderByDescending(m => m.CreatedAtUtc).ToListAsync();
        var numbers = rows.ToDictionary(m => m.Id, m => m.MembershipNumber);
        return rows.Select(m => ToDto(m, m.RenewedFromMembershipId.HasValue && numbers.TryGetValue(m.RenewedFromMembershipId.Value, out var n) ? n : null)).ToList();
    }

    public async Task<MembershipPageDto> GetMembershipPage(MembershipQuery q)
    {
        var hospitalId = HospitalId;
        var today = Today;
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var all = _db.PatientMemberships.AsNoTracking().Where(m => m.HospitalId == hospitalId);
        if (q.PatientId.HasValue && q.PatientId != Guid.Empty) all = all.Where(m => m.PatientId == q.PatientId.Value);
        var mine = await _doctors.AssignedPatientIdsAsync();
        if (mine != null) all = all.Where(m => mine.Contains(m.PatientId));
        var totalAll = await all.CountAsync();
        var soon = today.AddDays(30);
        var expiringSoon = await all.CountAsync(m => !m.IsCancelled && m.StartDate <= today && m.EndDate > today && m.EndDate <= soon);

        var period = all;
        if (q.From.HasValue) { var from = DateTime.SpecifyKind(q.From.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); period = period.Where(m => m.CreatedAtUtc >= from); }
        if (q.To.HasValue) { var to = DateTime.SpecifyKind(q.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); period = period.Where(m => m.CreatedAtUtc < to); }

        var statusCounts = new Dictionary<string, int>
        {
            ["Active"] = await period.CountAsync(m => !m.IsCancelled && m.StartDate <= today && m.EndDate > today),
            ["Upcoming"] = await period.CountAsync(m => !m.IsCancelled && m.StartDate > today),
            ["Expired"] = await period.CountAsync(m => !m.IsCancelled && m.EndDate <= today),
            ["Cancelled"] = await period.CountAsync(m => m.IsCancelled),
        };
        var revenue = await period.Where(m => !m.IsCancelled).Select(m => (decimal?)m.Fee).SumAsync() ?? 0m;

        var filtered = period;
        var term = q.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term))
            filtered = filtered.Where(m => m.Patient.FullName.ToLower().Contains(term) || m.Patient.Uhid.ToLower().Contains(term)
                || m.MembershipNumber.ToLower().Contains(term) || m.PlanName.ToLower().Contains(term));
        if (q.PlanId.HasValue && q.PlanId != Guid.Empty) filtered = filtered.Where(m => m.MembershipPlanId == q.PlanId.Value);
        filtered = (q.Status?.Trim().ToLowerInvariant()) switch
        {
            "active" => filtered.Where(m => !m.IsCancelled && m.StartDate <= today && m.EndDate > today),
            "upcoming" => filtered.Where(m => !m.IsCancelled && m.StartDate > today),
            "expired" => filtered.Where(m => !m.IsCancelled && m.EndDate <= today),
            "cancelled" => filtered.Where(m => m.IsCancelled),
            _ => filtered,
        };
        var totalCount = await filtered.CountAsync();

        var desc = !string.Equals(q.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<PatientMembership> ordered = (q.SortBy?.ToLowerInvariant()) switch
        {
            "patient" => desc ? filtered.OrderByDescending(m => m.Patient.FullName) : filtered.OrderBy(m => m.Patient.FullName),
            "number" => desc ? filtered.OrderByDescending(m => m.MembershipNumber) : filtered.OrderBy(m => m.MembershipNumber),
            "plan" => desc ? filtered.OrderByDescending(m => m.PlanName) : filtered.OrderBy(m => m.PlanName),
            "start" => desc ? filtered.OrderByDescending(m => m.StartDate) : filtered.OrderBy(m => m.StartDate),
            "end" => desc ? filtered.OrderByDescending(m => m.EndDate) : filtered.OrderBy(m => m.EndDate),
            "fee" => desc ? filtered.OrderByDescending(m => m.Fee) : filtered.OrderBy(m => m.Fee),
            _ => desc ? filtered.OrderByDescending(m => m.CreatedAtUtc) : filtered.OrderBy(m => m.CreatedAtUtc),
        };
        var rows = await ordered.ThenBy(m => m.Id).Skip((page - 1) * pageSize).Take(pageSize).Include(m => m.Patient).ToListAsync();
        var fromIds = rows.Where(m => m.RenewedFromMembershipId.HasValue).Select(m => m.RenewedFromMembershipId!.Value).Distinct().ToList();
        var numbers = fromIds.Count == 0 ? new Dictionary<Guid, string>()
            : await _db.PatientMemberships.AsNoTracking().Where(m => fromIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.MembershipNumber);
        return new MembershipPageDto
        {
            Items = rows.Select(m => ToDto(m, m.RenewedFromMembershipId.HasValue && numbers.TryGetValue(m.RenewedFromMembershipId.Value, out var n) ? n : null)).ToList(),
            TotalCount = totalCount, TotalAll = totalAll, PeriodCount = statusCounts.Values.Sum(), StatusCounts = statusCounts,
            ExpiringSoon = expiringSoon, Revenue = revenue, Page = page, PageSize = pageSize,
        };
    }

    public async Task<PatientMembershipDto> Create(CreatePatientMembershipRequest request)
    {
        var hospitalId = HospitalId;
        var patient = await _db.Patients.FirstOrDefaultAsync(p => p.Id == request.PatientId && p.HospitalId == hospitalId)
            ?? throw AppException.Http(400, new { message = "Choose a patient." });
        await _doctors.EnsurePatientAsync(patient.Id);
        var plan = await _db.MembershipPlans.FirstOrDefaultAsync(p => p.Id == request.MembershipPlanId && p.HospitalId == hospitalId && p.IsActive)
            ?? throw AppException.Http(400, new { message = "Select an active membership plan." });
        PatientMembership? previous = null;
        if (request.RenewedFromMembershipId.HasValue)
        {
            previous = await _db.PatientMemberships.FirstOrDefaultAsync(m => m.Id == request.RenewedFromMembershipId.Value && m.HospitalId == hospitalId && m.PatientId == patient.Id)
                ?? throw AppException.Http(400, new { message = "Select the correct membership to renew." });
        }
        var start = request.StartDate;
        if (start == default) throw AppException.Http(400, new { message = "Choose a valid start date." });
        var end = start.AddMonths(plan.Months);
        if (end <= Today) throw AppException.Http(400, new { message = "This membership period has already ended." });
        if (await _db.PatientMemberships.AnyAsync(m => m.HospitalId == hospitalId && m.PatientId == patient.Id && m.MembershipPlanId == plan.Id
                && !m.IsCancelled && m.StartDate < end && start < m.EndDate))
            throw AppException.Http(409, new { message = "This patient already has this plan for the selected period. Different plans may coexist." });

        var fee = previous == null ? plan.PurchaseFee : plan.RenewalFee;
        var paymentMode = fee > 0 ? request.PaymentMode : "None";
        var paymentReference = fee > 0 ? PaymentRules.Check(request.PaymentMode, request.PaymentReference) : "";
        var year = DateTime.Now.Year;
        var membership = new PatientMembership
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId,
            MembershipNumber = $"MEM-{year}-{await _numbers.NextAsync(hospitalId, $"membership:{year}"):D5}",
            PatientId = patient.Id, MembershipPlanId = plan.Id, PlanName = plan.Name, DiscountPercent = plan.DiscountPercent,
            IncludesPharmacy = plan.IncludesPharmacy, Services = plan.Services.ToList(), StartDate = start, EndDate = end,
            Fee = fee, PaymentMode = paymentMode!, PaymentReference = paymentReference, PurchaseType = previous == null ? "Purchase" : "Renewal",
            RenewedFromMembershipId = previous?.Id, SoldByUserId = _user.UserId, Patient = patient,
        };
        _db.PatientMemberships.Add(membership);
        await _db.SaveChangesAsync();
        return ToDto(membership, previous?.MembershipNumber);
    }

    public async Task<PatientMembershipDto> Cancel(Guid id)
    {
        var hospitalId = HospitalId;
        var membership = await _db.PatientMemberships.Include(m => m.Patient).FirstOrDefaultAsync(m => m.Id == id && m.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Membership not found." });
        await _doctors.EnsurePatientAsync(membership.PatientId);
        if (membership.IsCancelled) throw AppException.Http(409, new { message = "This membership is already cancelled." });
        membership.IsCancelled = true;
        membership.CancelledAtUtc = DateTime.UtcNow;
        membership.CancelledByUserId = _user.UserId;
        await _db.SaveChangesAsync();
        string? from = null;
        if (membership.RenewedFromMembershipId.HasValue)
            from = await _db.PatientMemberships.Where(m => m.Id == membership.RenewedFromMembershipId.Value).Select(m => m.MembershipNumber).FirstOrDefaultAsync();
        return ToDto(membership, from);
    }

    private static MembershipPlanDto ToDto(MembershipPlan p) => new()
    {
        Id = p.Id, Name = p.Name, Months = p.Months, DiscountPercent = p.DiscountPercent, PurchaseFee = p.PurchaseFee, RenewalFee = p.RenewalFee,
        IncludesPharmacy = p.IncludesPharmacy, IsActive = p.IsActive, Services = p.Services.ToList(),
    };

    private static PatientMembershipDto ToDto(PatientMembership m, string? renewedFromNumber) => new()
    {
        Id = m.Id, MembershipNumber = m.MembershipNumber, PatientId = m.PatientId, PatientName = m.Patient?.FullName ?? "", PatientUhid = m.Patient?.Uhid ?? "",
        MembershipPlanId = m.MembershipPlanId, PlanName = m.PlanName, DiscountPercent = m.DiscountPercent, IncludesPharmacy = m.IncludesPharmacy,
        Services = m.Services.ToList(), StartDate = m.StartDate, EndDate = m.EndDate, Fee = m.Fee, PurchaseType = m.PurchaseType,
        RenewedFromMembershipId = m.RenewedFromMembershipId, RenewedFromNumber = renewedFromNumber, IsCancelled = m.IsCancelled, PaymentMode = m.PaymentMode, PaymentReference = m.PaymentReference,
    };
}
