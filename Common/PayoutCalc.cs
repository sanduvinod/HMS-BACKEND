using System;
using System.Collections.Generic;
using System.Linq;
using HMS.Domain.Entities;

namespace HMS.Application.Common;

/// <summary>
/// The share rules, free of database access so they can be tested. A collected amount is spread over a bill's lines in
/// proportion to their value, only lines in an eligible category earn a share, and each category uses its own configured percentage.
/// </summary>
public static class PayoutCalc
{
    public const string OpConsultation = "OP Consultation", IpConsultation = "IP Consultation", Services = "Services",
        Laboratory = "Laboratory", Radiology = "Radiology", Pharmacy = "Pharmacy";
    public static readonly IReadOnlyList<string> Categories = new[] { OpConsultation, IpConsultation, Services, Laboratory, Radiology, Pharmacy };

    /// <summary>OP bill line category to payout category. Null means the line earns no share (for example the registration fee).</summary>
    public static string? OpCategory(string? lineCategory)
    {
        var c = (lineCategory ?? "").Trim().ToLowerInvariant();
        if (c.Length == 0 || c == "registration") return null;
        if (c.StartsWith("consult")) return OpConsultation;
        if (c.StartsWith("lab")) return Laboratory;
        if (c.StartsWith("radio")) return Radiology;
        if (c.StartsWith("pharm")) return Pharmacy;
        return Services;
    }

    /// <summary>IP charge category to payout category. Room, registration and unknown categories earn no share.</summary>
    public static string? IpCategory(string? chargeCategory)
    {
        var c = (chargeCategory ?? "").Trim().ToLowerInvariant();
        if (c is "doctorvisit" or "consultation" or "doctor visit") return IpConsultation;
        if (c.StartsWith("lab")) return Laboratory;
        if (c.StartsWith("radio")) return Radiology;
        if (c.StartsWith("pharm")) return Pharmacy;
        if (c is "procedure" or "ot" or "icu" or "services" or "service") return Services;
        return null;
    }

    /// <summary>
    /// Spreads <paramref name="collected"/> across the weights; the rounding remainder goes to the largest weight so the parts always add up to the total.
    /// </summary>
    public static decimal[] Spread(decimal collected, IReadOnlyList<decimal> weights)
    {
        var parts = new decimal[weights.Count];
        var total = weights.Sum();
        if (collected <= 0 || total <= 0) return parts;
        for (var i = 0; i < parts.Length; i++) parts[i] = Math.Round(collected * weights[i] / total, 2, MidpointRounding.AwayFromZero);
        var largest = Array.IndexOf(parts, parts.Max());
        parts[largest] += collected - parts.Sum();
        return parts;
    }

    public static (decimal Recipient, decimal Hospital) Split(decimal amount, decimal recipientPercent)
    {
        var recipient = Math.Round(amount * recipientPercent / 100m, 2, MidpointRounding.AwayFromZero);
        return (recipient, amount - recipient);
    }

    /// <summary>Money still to be credited on a bill: never more than the net total, whatever was collected.</summary>
    public static decimal Creditable(decimal netTotal, decimal collectedBefore, decimal amount) =>
        Math.Max(0, Math.Min(amount, netTotal - collectedBefore));

    /// <summary>The doctor's share percentage for a category, from the tariff in force on the bill date.</summary>
    public static decimal DoctorPercent(DoctorTariffSchedule t, string category, bool ip) => Clamp(category switch
    {
        OpConsultation => 100 - t.HospitalOpSharePercentage,
        IpConsultation => 100 - t.HospitalIpSharePercentage,
        Services => (ip ? t.IpServicesSharePercentage : t.OpServicesSharePercentage) ?? 0,
        Laboratory => (ip ? t.IpLaboratorySharePercentage : t.OpLaboratorySharePercentage) ?? 100 - t.HospitalDiagnosticSharePercentage,
        Radiology => (ip ? t.IpRadiologySharePercentage : t.OpRadiologySharePercentage) ?? 100 - t.HospitalDiagnosticSharePercentage,
        Pharmacy => (ip ? t.IpPharmacySharePercentage : t.OpPharmacySharePercentage) ?? 100 - t.HospitalPharmacySharePercentage,
        _ => 0,
    });

    /// <summary>The referral doctor's share percentage. A category left blank falls back to the older single percentage when the doctor is paid by percentage.</summary>
    public static decimal ReferralPercent(ReferralDoctor r, string category, bool ip)
    {
        var configured = category switch
        {
            OpConsultation => r.OpConsultationSharePercentage,
            IpConsultation => r.IpConsultationSharePercentage,
            Services => ip ? r.IpServicesSharePercentage : r.OpServicesSharePercentage,
            Laboratory => ip ? r.IpLaboratorySharePercentage : r.OpLaboratorySharePercentage,
            Radiology => ip ? r.IpRadiologySharePercentage : r.OpRadiologySharePercentage,
            Pharmacy => ip ? r.IpPharmacySharePercentage : r.OpPharmacySharePercentage,
            _ => null,
        };
        return Clamp(configured ?? (r.Kind == "Percentage" ? r.Value : 0));
    }

    private static decimal Clamp(decimal v) => Math.Min(100, Math.Max(0, Math.Round(v, 2)));
}
