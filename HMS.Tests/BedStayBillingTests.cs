using HMS.Application.Services;
using HMS.Domain.Entities;
using Xunit;

namespace HMS.Tests;

public class BedStayBillingTests
{
    private static DateTime L(int d, int h) => new DateTime(2026, 12, d, h, 0, 0, DateTimeKind.Local).ToUniversalTime();
    private static AdmissionBedStay S(string bed, decimal rate, DateTime from, DateTime? to = null) => new() { BedNumber = bed, DailyRate = rate, FromUtc = from, ToUtc = to };

    [Fact]
    public void Two_beds_are_charged_each_at_its_own_rate_and_the_discharge_day_is_free()
    {
        var a = new Admission { AdmissionDate = L(1, 10), HospitalId = Guid.NewGuid() };
        a.BedStays.Add(S("W-1", 1000, L(1, 10), L(3, 15)));
        a.BedStays.Add(S("ICU-2", 5000, L(3, 15), L(5, 9)));
        var removed = new List<AdmissionCharge>();
        var days = BedStayBilling.Rebuild(a, L(5, 9), L(5, 9), removed.Add);
        Assert.Equal(4, days);
        var rooms = a.Charges.OrderBy(c => c.ChargeDate).ToList();
        Assert.Equal(new decimal[] { 1000, 1000, 5000, 5000 }, rooms.Select(c => c.TotalPrice).ToArray());
    }

    [Fact]
    public void Same_day_admission_and_discharge_is_one_day()
    {
        var a = new Admission { AdmissionDate = L(2, 8), HospitalId = Guid.NewGuid() };
        a.BedStays.Add(S("W-1", 800, L(2, 8), L(2, 18)));
        Assert.Equal(1, BedStayBilling.Rebuild(a, L(2, 18), L(2, 18), _ => { }));
        Assert.Single(a.Charges);
    }

    [Fact]
    public void A_hand_corrected_room_day_is_left_alone_and_a_rebuild_does_not_duplicate()
    {
        var a = new Admission { AdmissionDate = L(1, 10), HospitalId = Guid.NewGuid() };
        a.BedStays.Add(S("W-1", 1000, L(1, 10)));
        BedStayBilling.Rebuild(a, L(2, 12), null, _ => { });
        a.Charges.First().IsAuto = false; a.Charges.First().TotalPrice = 1;
        BedStayBilling.Rebuild(a, L(2, 12), null, _ => { });
        Assert.Equal(2, a.Charges.Count);
        Assert.Equal(1, a.Charges.OrderBy(c => c.ChargeDate).First().TotalPrice);
    }
}
