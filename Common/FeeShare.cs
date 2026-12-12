using System;
using HMS.Application.DTOs;
using HMS.Domain.Entities;

namespace HMS.Application.Common;

/// <summary>
/// One reusable fee / doctor-share / hospital-share calculation, used for every row (OP, IP, any doctor).
/// Doctor % = doctor amount / fee * 100; hospital amount = fee - doctor amount; hospital % = 100 - doctor %.
/// </summary>
public static class FeeShare
{
    public readonly record struct Split(decimal DoctorAmount, decimal HospitalAmount, decimal DoctorPercent, decimal HospitalPercent);

    public static Split FromAmount(decimal fee, decimal doctorAmount)
    {
        if (fee < 0 || doctorAmount < 0 || doctorAmount > fee) throw new ArgumentOutOfRangeException(nameof(doctorAmount));
        var amount = Math.Round(doctorAmount, 2);
        var percent = fee == 0 ? 0 : Math.Round(amount / fee * 100m, 2);
        return new Split(amount, Math.Round(fee - amount, 2), percent, Math.Round(100m - percent, 2));
    }

    public static Split FromPercent(decimal fee, decimal doctorPercent)
    {
        if (fee < 0 || doctorPercent < 0 || doctorPercent > 100) throw new ArgumentOutOfRangeException(nameof(doctorPercent));
        var amount = Math.Round(fee * doctorPercent / 100m, 2);
        return new Split(amount, Math.Round(fee - amount, 2), doctorPercent, Math.Round(100m - doctorPercent, 2));
    }

    /// <summary>Resolves one consultation row. A supplied doctor amount wins over the percentage.</summary>
    public static Split Resolve(string label, decimal fee, decimal? doctorAmount, decimal hospitalPercent)
    {
        if (fee < 0) throw Bad($"{label} consultation fee cannot be negative.");
        if (doctorAmount is { } amount)
        {
            if (amount < 0) throw Bad($"{label} consultation amount cannot be negative.");
            if (amount > fee) throw Bad($"{label} consultation amount cannot be more than the fee.");
            return FromAmount(fee, amount);
        }
        if (hospitalPercent is < 0 or > 100) throw Bad($"{label} share must be between 0 and 100%.");
        return FromPercent(fee, 100m - hospitalPercent);
    }

    /// <summary>Validates the optional service shares and fills the calculated OP / IP consultation amounts.</summary>
    public static void Apply(DoctorShareConfigDto c, decimal opFee, decimal ipFee, ref decimal hospitalOpPercent, ref decimal hospitalIpPercent)
    {
        var op = Resolve("OP", opFee, c.OpConsultationDoctorAmount, hospitalOpPercent);
        var ip = Resolve("IP", ipFee, c.IpConsultationDoctorAmount, hospitalIpPercent);
        c.OpConsultationDoctorAmount = op.DoctorAmount; c.OpConsultationHospitalAmount = op.HospitalAmount; hospitalOpPercent = op.HospitalPercent;
        c.IpConsultationDoctorAmount = ip.DoctorAmount; c.IpConsultationHospitalAmount = ip.HospitalAmount; hospitalIpPercent = ip.HospitalPercent;
        foreach (var (name, v) in ServiceShares(c))
            if (v is < 0 or > 100) throw Bad($"{name} must be between 0 and 100%.");
    }

    private static (string, decimal?)[] ServiceShares(DoctorShareConfigDto c) => new (string, decimal?)[]
    {
        ("OP Services share", c.OpServicesSharePercentage), ("IP Services share", c.IpServicesSharePercentage),
        ("OP Radiology share", c.OpRadiologySharePercentage), ("IP Radiology share", c.IpRadiologySharePercentage),
        ("OP Laboratory share", c.OpLaboratorySharePercentage), ("IP Laboratory share", c.IpLaboratorySharePercentage),
        ("OP Pharmacy share", c.OpPharmacySharePercentage), ("IP Pharmacy share", c.IpPharmacySharePercentage),
    };

    public static void Write(DoctorTariffSchedule t, DoctorShareConfigDto c)
    {
        t.OpConsultationDoctorAmount = c.OpConsultationDoctorAmount; t.OpConsultationHospitalAmount = c.OpConsultationHospitalAmount;
        t.IpConsultationDoctorAmount = c.IpConsultationDoctorAmount; t.IpConsultationHospitalAmount = c.IpConsultationHospitalAmount;
        t.OpServicesSharePercentage = c.OpServicesSharePercentage; t.IpServicesSharePercentage = c.IpServicesSharePercentage;
        t.OpRadiologySharePercentage = c.OpRadiologySharePercentage; t.IpRadiologySharePercentage = c.IpRadiologySharePercentage;
        t.OpLaboratorySharePercentage = c.OpLaboratorySharePercentage; t.IpLaboratorySharePercentage = c.IpLaboratorySharePercentage;
        t.OpPharmacySharePercentage = c.OpPharmacySharePercentage; t.IpPharmacySharePercentage = c.IpPharmacySharePercentage;
    }

    public static void Read(DoctorTariffSchedule? t, DoctorShareConfigDto c)
    {
        if (t == null) return;
        c.OpConsultationDoctorAmount = t.OpConsultationDoctorAmount; c.OpConsultationHospitalAmount = t.OpConsultationHospitalAmount;
        c.IpConsultationDoctorAmount = t.IpConsultationDoctorAmount; c.IpConsultationHospitalAmount = t.IpConsultationHospitalAmount;
        c.OpServicesSharePercentage = t.OpServicesSharePercentage; c.IpServicesSharePercentage = t.IpServicesSharePercentage;
        c.OpRadiologySharePercentage = t.OpRadiologySharePercentage; c.IpRadiologySharePercentage = t.IpRadiologySharePercentage;
        c.OpLaboratorySharePercentage = t.OpLaboratorySharePercentage; c.IpLaboratorySharePercentage = t.IpLaboratorySharePercentage;
        c.OpPharmacySharePercentage = t.OpPharmacySharePercentage; c.IpPharmacySharePercentage = t.IpPharmacySharePercentage;
    }

    public static void Copy(DoctorShareConfigDto from, DoctorShareConfigDto to)
    {
        to.OpConsultationDoctorAmount = from.OpConsultationDoctorAmount; to.OpConsultationHospitalAmount = from.OpConsultationHospitalAmount;
        to.IpConsultationDoctorAmount = from.IpConsultationDoctorAmount; to.IpConsultationHospitalAmount = from.IpConsultationHospitalAmount;
        to.OpServicesSharePercentage = from.OpServicesSharePercentage; to.IpServicesSharePercentage = from.IpServicesSharePercentage;
        to.OpRadiologySharePercentage = from.OpRadiologySharePercentage; to.IpRadiologySharePercentage = from.IpRadiologySharePercentage;
        to.OpLaboratorySharePercentage = from.OpLaboratorySharePercentage; to.IpLaboratorySharePercentage = from.IpLaboratorySharePercentage;
        to.OpPharmacySharePercentage = from.OpPharmacySharePercentage; to.IpPharmacySharePercentage = from.IpPharmacySharePercentage;
    }

    public static bool Same(DoctorTariffSchedule t, DoctorShareConfigDto c) =>
        t.OpConsultationDoctorAmount == c.OpConsultationDoctorAmount && t.IpConsultationDoctorAmount == c.IpConsultationDoctorAmount
        && t.OpConsultationHospitalAmount == c.OpConsultationHospitalAmount && t.IpConsultationHospitalAmount == c.IpConsultationHospitalAmount
        && t.OpServicesSharePercentage == c.OpServicesSharePercentage && t.IpServicesSharePercentage == c.IpServicesSharePercentage
        && t.OpRadiologySharePercentage == c.OpRadiologySharePercentage && t.IpRadiologySharePercentage == c.IpRadiologySharePercentage
        && t.OpLaboratorySharePercentage == c.OpLaboratorySharePercentage && t.IpLaboratorySharePercentage == c.IpLaboratorySharePercentage
        && t.OpPharmacySharePercentage == c.OpPharmacySharePercentage && t.IpPharmacySharePercentage == c.IpPharmacySharePercentage;

    private static AppException Bad(string message) => AppException.Http(400, new { message });
}
