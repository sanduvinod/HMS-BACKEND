using HMS.Application.Common;
using HMS.Domain.Entities;
using Xunit;

namespace HMS.Tests;

public sealed class PayoutCalcTests
{
    [Fact]
    public void Spread_adds_up_to_the_collected_amount_exactly()
    {
        var parts = PayoutCalc.Spread(100m, new[] { 1m, 1m, 1m });
        Assert.Equal(100m, parts.Sum());
        Assert.All(parts, p => Assert.InRange(p, 33.33m, 33.34m));
    }

    [Fact]
    public void Spread_is_proportional_to_line_value()
    {
        var parts = PayoutCalc.Spread(450m, new[] { 500m, 300m, 200m });   // a ₹1,000 bill, ₹450 collected
        Assert.Equal(new[] { 225m, 135m, 90m }, parts);
    }

    [Fact]
    public void Nothing_collected_gives_nothing()
    {
        Assert.All(PayoutCalc.Spread(0, new[] { 10m, 20m }), p => Assert.Equal(0m, p));
    }

    [Theory]
    [InlineData(1000, 0, 400, 400)]
    [InlineData(1000, 800, 400, 200)]    // only ₹200 of the bill is still uncollected
    [InlineData(1000, 1000, 400, 0)]     // fully collected already: an extra payment adds no share
    public void Creditable_never_exceeds_the_net_total(double net, double before, double paid, double expected) =>
        Assert.Equal((decimal)expected, PayoutCalc.Creditable((decimal)net, (decimal)before, (decimal)paid));

    [Fact]
    public void Split_keeps_recipient_and_hospital_equal_to_the_amount()
    {
        var (r, h) = PayoutCalc.Split(333.33m, 37.5m);
        Assert.Equal(333.33m, r + h);
        Assert.Equal(125.00m, r);
    }

    [Theory]
    [InlineData("Consultation", PayoutCalc.OpConsultation)]
    [InlineData("Laboratory", PayoutCalc.Laboratory)]
    [InlineData("Radiology", PayoutCalc.Radiology)]
    [InlineData("Pharmacy", PayoutCalc.Pharmacy)]
    [InlineData("Procedure", PayoutCalc.Services)]
    [InlineData("Injection", PayoutCalc.Services)]
    public void Op_lines_map_to_their_category(string line, string expected) => Assert.Equal(expected, PayoutCalc.OpCategory(line));

    [Theory]
    [InlineData("Registration")]
    [InlineData("")]
    [InlineData(null)]
    public void Registration_fee_earns_no_share(string? line) => Assert.Null(PayoutCalc.OpCategory(line));

    [Theory]
    [InlineData("DoctorVisit", PayoutCalc.IpConsultation)]
    [InlineData("Procedure", PayoutCalc.Services)]
    [InlineData("Pharmacy", PayoutCalc.Pharmacy)]
    public void Ip_charges_map_to_their_category(string charge, string expected) => Assert.Equal(expected, PayoutCalc.IpCategory(charge));

    [Fact]
    public void Room_charges_earn_no_share() => Assert.Null(PayoutCalc.IpCategory("Room"));

    private static DoctorTariffSchedule Tariff() => new()
    {
        HospitalOpSharePercentage = 20, HospitalIpSharePercentage = 40, HospitalDiagnosticSharePercentage = 70, HospitalPharmacySharePercentage = 90,
        OpServicesSharePercentage = 50, IpLaboratorySharePercentage = 15,
    };

    [Fact]
    public void Doctor_percentages_come_from_the_configured_tariff()
    {
        var t = Tariff();
        Assert.Equal(80m, PayoutCalc.DoctorPercent(t, PayoutCalc.OpConsultation, false));
        Assert.Equal(60m, PayoutCalc.DoctorPercent(t, PayoutCalc.IpConsultation, true));
        Assert.Equal(50m, PayoutCalc.DoctorPercent(t, PayoutCalc.Services, false));
        Assert.Equal(0m, PayoutCalc.DoctorPercent(t, PayoutCalc.Services, true));       // IP services not configured
        Assert.Equal(15m, PayoutCalc.DoctorPercent(t, PayoutCalc.Laboratory, true));    // category setting wins
        Assert.Equal(30m, PayoutCalc.DoctorPercent(t, PayoutCalc.Laboratory, false));   // falls back to the older diagnostic share
        Assert.Equal(10m, PayoutCalc.DoctorPercent(t, PayoutCalc.Pharmacy, false));
    }

    [Fact]
    public void Referral_uses_its_own_category_percentage_then_the_older_percentage()
    {
        var r = new ReferralDoctor { Kind = "Percentage", Value = 5, OpLaboratorySharePercentage = 12 };
        Assert.Equal(12m, PayoutCalc.ReferralPercent(r, PayoutCalc.Laboratory, false));
        Assert.Equal(5m, PayoutCalc.ReferralPercent(r, PayoutCalc.Pharmacy, false));
        Assert.Equal(0m, PayoutCalc.ReferralPercent(new ReferralDoctor { Kind = "Amount", Value = 500 }, PayoutCalc.Services, true));
    }

    [Fact]
    public void A_bill_is_never_counted_twice_across_payments()
    {
        // ₹1,000 bill paid ₹600 then ₹600: only ₹400 of the second payment counts.
        var first = PayoutCalc.Creditable(1000, 0, 600);
        var second = PayoutCalc.Creditable(1000, 600, 600);
        Assert.Equal(1000m, first + second);
    }
}
