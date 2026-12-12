using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HMS.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Common;

public static class MemberDiscounts
{
    public sealed record Result(decimal Amount, string MembershipNumbers);

    public static async Task<Result> CalculateAsync(IAppDbContext db, Guid hospitalId, Guid patientId, DateOnly billDate, IEnumerable<(string Category, decimal Amount)> lines)
    {
        var memberships = await db.PatientMemberships
            .Where(m => m.HospitalId == hospitalId && m.PatientId == patientId && !m.IsCancelled && m.StartDate <= billDate && billDate < m.EndDate)
            .Select(m => new { m.MembershipNumber, m.DiscountPercent, m.Services })
            .ToListAsync();
        if (memberships.Count == 0) return new Result(0, "");
        decimal total = 0;
        var used = new SortedSet<string>();
        foreach (var (category, amount) in lines)
        {
            var c = (category ?? "").Trim().ToLowerInvariant();
            if (c.Length == 0 || amount <= 0) continue;
            var best = memberships
                .Where(m => m.Services.Any(s => { var x = s.ToLowerInvariant(); return x == c || x.Contains(c) || c.Contains(x); }))
                .OrderByDescending(m => m.DiscountPercent).FirstOrDefault();
            if (best == null) continue;
            total += Math.Round(amount * best.DiscountPercent / 100m, 2, MidpointRounding.AwayFromZero);
            used.Add(best.MembershipNumber);
        }
        return new Result(total, string.Join(", ", used));
    }

    public static string? Check(decimal discount, string? reason, Result member, bool canOverride)
    {
        var r = (reason ?? "").Trim();
        if (discount <= 0) return null;
        if (discount <= member.Amount) return r.Length > 0 ? r : "Membership benefit " + member.MembershipNumbers;
        if (!canOverride)
            throw AppException.Http(403, new
            {
                code = "DISCOUNT_OVERRIDE_REQUIRED",
                message = member.Amount > 0
                    ? $"The membership discount for this bill is {member.Amount:0.00}. A larger discount needs discount-override permission."
                    : "This patient has no membership discount for this bill. A discount needs discount-override permission.",
            });
        if (r.Length == 0) throw AppException.Http(400, new { message = "Enter a discount reason." });
        return r;
    }
}
