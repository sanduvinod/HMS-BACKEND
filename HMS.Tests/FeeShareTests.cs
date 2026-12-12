using HMS.Application.Common;
using HMS.Application.DTOs;
using Xunit;

namespace HMS.Tests;

public sealed class FeeShareTests
{
    [Fact]
    public void Op_example_500_fee_400_doctor()
    {
        var s = FeeShare.FromAmount(500, 400);
        Assert.Equal((400m, 100m, 80m, 20m), (s.DoctorAmount, s.HospitalAmount, s.DoctorPercent, s.HospitalPercent));
    }

    [Fact]
    public void Ip_example_300_fee_180_doctor()
    {
        var s = FeeShare.FromAmount(300, 180);
        Assert.Equal((180m, 120m, 60m, 40m), (s.DoctorAmount, s.HospitalAmount, s.DoctorPercent, s.HospitalPercent));
    }

    [Fact]
    public void Percent_gives_the_same_split()
    {
        var s = FeeShare.FromPercent(500, 80);
        Assert.Equal((400m, 100m, 80m, 20m), (s.DoctorAmount, s.HospitalAmount, s.DoctorPercent, s.HospitalPercent));
    }

    [Fact]
    public void Zero_fee_is_valid_and_has_no_division_error()
    {
        var s = FeeShare.FromAmount(0, 0);
        Assert.Equal((0m, 0m, 0m, 100m), (s.DoctorAmount, s.HospitalAmount, s.DoctorPercent, s.HospitalPercent));
    }

    [Fact]
    public void Apply_rows_are_independent_and_persist_calculated_amounts()
    {
        var c = new DoctorShareConfigDto { OpConsultationDoctorAmount = 400, IpConsultationDoctorAmount = 180 };
        decimal hospOp = 0, hospIp = 0;
        FeeShare.Apply(c, 500, 300, ref hospOp, ref hospIp);
        Assert.Equal((100m, 20m), (c.OpConsultationHospitalAmount, hospOp));
        Assert.Equal((120m, 40m), (c.IpConsultationHospitalAmount, hospIp));
    }

    [Fact]
    public void Without_an_amount_the_existing_percentage_is_used()
    {
        var c = new DoctorShareConfigDto();
        decimal hospOp = 25, hospIp = 100;
        FeeShare.Apply(c, 200, 100, ref hospOp, ref hospIp);
        Assert.Equal((150m, 50m), (c.OpConsultationDoctorAmount, c.OpConsultationHospitalAmount));
        Assert.Equal((0m, 100m), (c.IpConsultationDoctorAmount, c.IpConsultationHospitalAmount));
    }

    [Theory]
    [InlineData(500, -1)]
    [InlineData(500, 501)]
    public void Invalid_amounts_are_rejected(decimal fee, decimal amount)
    {
        var c = new DoctorShareConfigDto { OpConsultationDoctorAmount = amount };
        decimal a = 0, b = 0;
        Assert.ThrowsAny<System.Exception>(() => FeeShare.Apply(c, fee, 0, ref a, ref b));
    }

    [Fact]
    public void Service_share_over_100_is_rejected()
    {
        var c = new DoctorShareConfigDto { IpPharmacySharePercentage = 100.5m };
        decimal a = 0, b = 0;
        Assert.ThrowsAny<System.Exception>(() => FeeShare.Apply(c, 0, 0, ref a, ref b));
    }
}
