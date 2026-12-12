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

public class BillableServicesService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;

    public BillableServicesService(IAppDbContext db, ICurrentUserService user)
    {
        _db = db;
        _user = user;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });

    public async Task<List<BillableServiceDto>> GetAll()
    {
        var hospitalId = HospitalId;
        var rows = await _db.BillableServices.Where(s => s.HospitalId == hospitalId).OrderByDescending(s => s.CreatedAtUtc).ThenBy(s => s.Name)
            .Select(s => new { s.Id, s.Name, s.Category, s.Price, s.IsActive, s.IsRegistrationFee, s.CreatedBy, s.CreatedAtUtc })
            .ToListAsync();
        var creators = rows.Select(r => Guid.TryParse(r.CreatedBy, out var g) ? g : (Guid?)null).Where(g => g.HasValue).Select(g => g!.Value).Distinct().ToList();
        var names = creators.Count == 0 ? new Dictionary<string, string>()
            : (await _db.Users.Where(u => creators.Contains(u.Id)).Select(u => new { u.Id, u.Username }).ToListAsync()).ToDictionary(u => u.Id.ToString(), u => u.Username);
        return rows.Select(r => new BillableServiceDto
        {
            Id = r.Id, Name = r.Name, Category = r.Category, Price = r.Price, IsActive = r.IsActive, IsRegistrationFee = r.IsRegistrationFee, AddedOnUtc = r.CreatedAtUtc,
            AddedBy = r.CreatedBy != null && names.TryGetValue(r.CreatedBy, out var n) ? n : null,
        }).ToList();
    }

    public async Task<RegistrationFeeDueDto> RegistrationFeeDue(Guid patientId)
    {
        var hospitalId = HospitalId;
        var phone = await _db.Patients.Where(p => p.Id == patientId && p.HospitalId == hospitalId).Select(p => p.Phone).FirstOrDefaultAsync()
            ?? throw AppException.Http(404, new { message = "Patient not found." });
        var (service, due) = await RegistrationFee.GetAsync(_db, hospitalId, phone);
        return new RegistrationFeeDueDto { Due = due, ServiceId = service?.Id, Name = service?.Name, Price = service?.Price ?? 0 };
    }

    public async Task Delete(Guid id)
    {
        var hospitalId = HospitalId;
        var service = await _db.BillableServices.FirstOrDefaultAsync(s => s.Id == id && s.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Service not found." });
        if (service.IsRegistrationFee)
            throw AppException.Http(409, new { message = "The registration fee cannot be deleted. Mark it inactive if it should not be charged." });
        _db.BillableServices.Remove(service);
        await _db.SaveChangesAsync();
    }

    public async Task<BillableServiceDto> Save(Guid? id, SaveBillableServiceRequest r)
    {
        var hospitalId = HospitalId;
        if (id.HasValue)
        {
            var fee = await _db.BillableServices.FirstOrDefaultAsync(s => s.Id == id.Value && s.HospitalId == hospitalId && s.IsRegistrationFee);
            if (fee != null)
            {
                if (r.Price < 0 || r.Price > 10000000 || r.Price != Math.Round(r.Price, 2))
                    throw AppException.Http(400, new { message = "Enter a non-negative price with up to two decimals." });
                fee.Price = r.Price;
                fee.IsActive = r.IsActive;
                await _db.SaveChangesAsync();
                return new BillableServiceDto { Id = fee.Id, Name = fee.Name, Category = fee.Category, Price = fee.Price, IsActive = fee.IsActive, IsRegistrationFee = true, AddedOnUtc = fee.CreatedAtUtc };
            }
        }
        var name = (r.Name ?? "").Trim();
        var category = (r.Category ?? "").Trim();
        if (name.Length == 0 || name.Length > 150 || r.Price < 0 || r.Price > 10000000 || r.Price != Math.Round(r.Price, 2))
            throw AppException.Http(400, new { message = "Enter a service name, category and non-negative price with up to two decimals." });
        if (category.Length < 2 || category.Length > 80)
            throw AppException.Http(400, new { message = "Choose a category, or add a new one (2 to 80 characters)." });
        var existingCategory = await _db.HospitalListItems.FirstOrDefaultAsync(i => i.HospitalId == hospitalId && i.Kind == "Category" && i.Name.ToLower() == category.ToLower());
        if (existingCategory != null) category = existingCategory.Name;
        else
        {
            var next = (await _db.HospitalListItems.Where(i => i.HospitalId == hospitalId).Select(i => (int?)i.SortOrder).MaxAsync() ?? 0) + 1;
            _db.HospitalListItems.Add(new HospitalListItem { Id = Guid.NewGuid(), HospitalId = hospitalId, Kind = "Category", Name = category, SortOrder = next });
        }
        var lower = name.ToLower();
        if (await _db.BillableServices.AnyAsync(s => s.HospitalId == hospitalId && s.Id != (id ?? Guid.Empty)
                && s.Category == category && s.Name.ToLower() == lower))
            throw AppException.Http(409, new { message = $"This service already exists in {category}." });
        BillableService service;
        if (id.HasValue)
        {
            service = await _db.BillableServices.FirstOrDefaultAsync(s => s.Id == id.Value && s.HospitalId == hospitalId)
                ?? throw AppException.Http(404, new { message = "Service not found." });
        }
        else
        {
            service = new BillableService { Id = Guid.NewGuid(), HospitalId = hospitalId };
            _db.BillableServices.Add(service);
        }
        service.Name = name;
        service.Category = category;
        service.Price = r.Price;
        service.IsActive = r.IsActive;
        await _db.SaveChangesAsync();
        return new BillableServiceDto { Id = service.Id, Name = service.Name, Category = service.Category, Price = service.Price, IsActive = service.IsActive, IsRegistrationFee = service.IsRegistrationFee, AddedOnUtc = service.CreatedAtUtc };
    }
}
