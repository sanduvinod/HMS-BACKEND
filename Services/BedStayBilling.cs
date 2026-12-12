using HMS.Domain.Entities;

namespace HMS.Application.Services;

public static class BedStayBilling
{
    public static DateOnly LocalDate(DateTime utc) => DateOnly.FromDateTime(utc.ToLocalTime());
    private static DateTime StartOfDayUtc(DateOnly d) => new DateTime(d.Year, d.Month, d.Day, 0, 0, 0, DateTimeKind.Local).ToUniversalTime();

    public static string Describe(AdmissionBedStay s, int day) =>
        (string.IsNullOrWhiteSpace(s.RoomLabel) ? $"Bed {s.BedNumber}{(string.IsNullOrWhiteSpace(s.WardName) ? "" : " · " + s.WardName)}" : $"{s.RoomLabel} · Bed {s.BedNumber}") + $" - Day {day}";

    public static List<(DateOnly Date, AdmissionBedStay Stay, int Day)> Days(Admission a, IReadOnlyCollection<AdmissionBedStay> stays, DateTime nowUtc, DateTime? dischargeUtc)
    {
        var result = new List<(DateOnly, AdmissionBedStay, int)>();
        if (stays.Count == 0) return result;
        var ordered = stays.OrderBy(s => s.FromUtc).ToList();
        var start = LocalDate(a.AdmissionDate);
        var end = LocalDate(dischargeUtc ?? nowUtc);
        if (dischargeUtc != null && end > start) end = end.AddDays(-1);
        var day = 0;
        for (var d = start; d <= end; d = d.AddDays(1))
        {
            day++;
            var dayEnd = StartOfDayUtc(d.AddDays(1));
            var cap = dischargeUtc ?? nowUtc;
            var probe = (dayEnd < cap ? dayEnd : cap).AddTicks(-1);
            var stay = ordered.LastOrDefault(s => s.FromUtc <= probe) ?? ordered[0];
            result.Add((d, stay, day));
        }
        return result;
    }

    public static int Rebuild(Admission a, DateTime nowUtc, DateTime? dischargeUtc, Action<AdmissionCharge> remove)
    {
        var days = Days(a, a.BedStays.ToList(), nowUtc, dischargeUtc);
        var auto = a.Charges.Where(c => c.Category == "Room" && c.IsAuto).ToList();
        var manualDates = a.Charges.Where(c => c.Category == "Room" && !c.IsAuto).Select(c => c.ChargeDate).ToHashSet();
        var wanted = days.Where(x => !manualDates.Contains(x.Date)).ToDictionary(x => x.Date);
        foreach (var c in auto.Where(c => !wanted.ContainsKey(c.ChargeDate)).ToList()) { a.Charges.Remove(c); remove(c); }
        foreach (var (date, stay, day) in wanted.Values)
        {
            var c = auto.FirstOrDefault(x => x.ChargeDate == date);
            if (c == null)
            {
                a.Charges.Add(new AdmissionCharge { Id = Guid.NewGuid(), HospitalId = a.HospitalId, AdmissionId = a.Id, Category = "Room", IsAuto = true, ChargeDate = date, Quantity = 1, Description = Describe(stay, day), UnitPrice = stay.DailyRate, TotalPrice = stay.DailyRate });
                continue;
            }
            c.Description = Describe(stay, day); c.UnitPrice = stay.DailyRate; c.Quantity = 1; c.TotalPrice = stay.DailyRate;
        }
        a.CalculatedDays = days.Count;
        return days.Count;
    }
}
