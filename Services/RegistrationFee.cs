using System;
using System.Linq;
using System.Threading.Tasks;
using HMS.Application.Common.Interfaces;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public static class RegistrationFee
{
    public const string Name = "Registration Fee";
    public const string Category = "Registration";
    public const decimal DefaultPrice = 100m;

    public static void AddDefault(IAppDbContext db, Guid hospitalId, int categorySortOrder)
    {
        db.HospitalListItems.Add(new HospitalListItem { Id = Guid.NewGuid(), HospitalId = hospitalId, Kind = "Category", Name = Category, SortOrder = categorySortOrder });
        db.BillableServices.Add(new BillableService { Id = Guid.NewGuid(), HospitalId = hospitalId, Name = Name, Category = Category, Price = DefaultPrice, IsActive = true, IsRegistrationFee = true });
    }

    public static async Task EnsureAsync(IAppDbContext db, Guid hospitalId)
    {
        var categories = db.HospitalListItems.IgnoreQueryFilters().Where(i => i.HospitalId == hospitalId && i.Kind == "Category" && !i.IsDeleted);
        var have = await categories.Select(i => i.Name).ToListAsync();
        var next = (await db.HospitalListItems.IgnoreQueryFilters().Where(i => i.HospitalId == hospitalId).Select(i => (int?)i.SortOrder).MaxAsync() ?? 0) + 1;
        foreach (var name in new[] { Category, "Laboratory", "Radiology" })
            if (!have.Contains(name, StringComparer.OrdinalIgnoreCase))
                db.HospitalListItems.Add(new HospitalListItem { Id = Guid.NewGuid(), HospitalId = hospitalId, Kind = "Category", Name = name, SortOrder = next++ });

        var services = db.BillableServices.IgnoreQueryFilters().Where(s => s.HospitalId == hospitalId && !s.IsDeleted);
        if (!await services.AnyAsync(s => s.IsRegistrationFee))
        {
            var lower = Name.ToLower();
            var existing = await services.FirstOrDefaultAsync(s => s.Category == Category && s.Name.ToLower() == lower);
            if (existing != null) { existing.IsRegistrationFee = true; existing.Name = Name; }
            else db.BillableServices.Add(new BillableService { Id = Guid.NewGuid(), HospitalId = hospitalId, Name = Name, Category = Category, Price = DefaultPrice, IsActive = true, IsRegistrationFee = true });
        }
        await db.SaveChangesAsync();
    }

    public static async Task<(BillableService? Service, bool Due)> GetAsync(IAppDbContext db, Guid hospitalId, string phone)
    {
        var service = await db.BillableServices.FirstOrDefaultAsync(s => s.HospitalId == hospitalId && s.IsRegistrationFee);
        if (service == null || !service.IsActive) return (service, false);
        var charged = await db.OpInvoices.AnyAsync(i => i.HospitalId == hospitalId
            && i.Lines.Any(l => l.ServiceId == service.Id)
            && db.Patients.Any(p => p.Id == i.PatientId && p.Phone == phone));
        return (service, !charged);
    }
}
