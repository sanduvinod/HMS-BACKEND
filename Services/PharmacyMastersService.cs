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

public class PharmacyMastersService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _user;

    public PharmacyMastersService(IAppDbContext context, ICurrentUserService user) { _context = context; _user = user; }

    private Guid Hospital() => _user.HospitalId is { } h && h != Guid.Empty ? h : throw AppException.Http(400, new { message = "Active hospital context is required." });
    private static (int page, int size) Paging(int page, int size) => (Math.Max(1, page), Math.Clamp(size, 1, 100));
    private static string? Clean(string? v, int max, string label)
    {
        var t = v?.Trim();
        if (string.IsNullOrEmpty(t)) return null;
        if (t.Length > max) throw AppException.Http(400, new { message = $"{label} can be at most {max} characters." });
        return t;
    }
    private static string Required(string? v, int max, string label)
        => Clean(v, max, label) ?? throw AppException.Http(400, new { message = $"{label} is required." });

    public async Task<PharmacyMasterPage<MedicineCategoryDto>> GetCategories(PharmacyMasterQuery q)
    {
        var h = Hospital();
        var (page, size) = Paging(q.Page, q.PageSize);
        var all = _context.MedicineCategories.Where(c => c.HospitalId == h);
        var query = all;
        if (string.Equals(q.Level, "Major", StringComparison.OrdinalIgnoreCase)) query = query.Where(c => c.ParentCategoryId == null);
        else if (string.Equals(q.Level, "Minor", StringComparison.OrdinalIgnoreCase)) query = query.Where(c => c.ParentCategoryId != null);
        if (q.ParentId.HasValue) query = query.Where(c => c.ParentCategoryId == q.ParentId);
        if (q.Active.HasValue) query = query.Where(c => c.IsActive == q.Active.Value);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var t = q.Search.Trim().ToLower();
            query = query.Where(c => c.Name.ToLower().Contains(t) || (c.Description != null && c.Description.ToLower().Contains(t)));
        }
        var total = await query.CountAsync();
        var rows = await query.OrderBy(c => c.ParentCategoryId != null).ThenBy(c => c.Name).Skip((page - 1) * size).Take(size).ToListAsync();

        var ids = rows.Select(r => r.Id).ToList();
        var parentIds = rows.Where(r => r.ParentCategoryId != null).Select(r => r.ParentCategoryId!.Value).Distinct().ToList();
        var parents = await _context.MedicineCategories.Where(c => parentIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
        var minorCounts = await _context.MedicineCategories.Where(c => c.ParentCategoryId != null && ids.Contains(c.ParentCategoryId.Value))
            .GroupBy(c => c.ParentCategoryId!.Value).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var majorUse = await _context.Medicines.Where(m => m.MajorCategoryId != null && ids.Contains(m.MajorCategoryId.Value))
            .GroupBy(m => m.MajorCategoryId!.Value).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        var minorUse = await _context.Medicines.Where(m => m.MinorCategoryId != null && ids.Contains(m.MinorCategoryId.Value))
            .GroupBy(m => m.MinorCategoryId!.Value).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);

        return new PharmacyMasterPage<MedicineCategoryDto>
        {
            Items = rows.Select(c => new MedicineCategoryDto
            {
                Id = c.Id, Name = c.Name, ParentCategoryId = c.ParentCategoryId,
                ParentName = c.ParentCategoryId != null && parents.TryGetValue(c.ParentCategoryId.Value, out var pn) ? pn : null,
                Level = c.ParentCategoryId == null ? "Major" : "Minor", Description = c.Description, IsActive = c.IsActive,
                MinorCount = minorCounts.GetValueOrDefault(c.Id),
                MedicineCount = c.ParentCategoryId == null ? majorUse.GetValueOrDefault(c.Id) : minorUse.GetValueOrDefault(c.Id),
            }).ToList(),
            TotalCount = total, TotalAll = await all.CountAsync(), ActiveCount = await all.CountAsync(c => c.IsActive), Page = page, PageSize = size,
        };
    }

    public async Task<MedicineCategoryDto> CreateCategory(MedicineCategoryRequest r)
    {
        var h = Hospital();
        var name = Required(r.Name, 100, "Category name");
        MedicineCategory? parent = null;
        if (r.ParentCategoryId.HasValue)
        {
            parent = await _context.MedicineCategories.FirstOrDefaultAsync(c => c.Id == r.ParentCategoryId && c.HospitalId == h)
                     ?? throw AppException.Http(400, new { message = "Choose a Major category for this Minor category." });
            if (parent.ParentCategoryId != null) throw AppException.Http(400, new { message = "A Minor category can only sit under a Major category." });
        }
        await EnsureUniqueCategory(h, name, r.ParentCategoryId, null);
        var c = new MedicineCategory { HospitalId = h, Name = name, ParentCategoryId = r.ParentCategoryId, Description = Clean(r.Description, 300, "Description"), IsActive = true };
        _context.MedicineCategories.Add(c);
        await _context.SaveChangesAsync();
        return ToDto(c, parent?.Name);
    }

    public async Task<MedicineCategoryDto> UpdateCategory(Guid id, MedicineCategoryRequest r)
    {
        var h = Hospital();
        var c = await _context.MedicineCategories.FirstOrDefaultAsync(x => x.Id == id && x.HospitalId == h) ?? throw AppException.Http(404, new { message = "Category not found." });
        var name = Required(r.Name, 100, "Category name");
        await EnsureUniqueCategory(h, name, c.ParentCategoryId, id);
        c.Name = name; c.Description = Clean(r.Description, 300, "Description"); c.IsActive = r.IsActive; c.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        string? parentName = c.ParentCategoryId == null ? null : (await _context.MedicineCategories.FirstOrDefaultAsync(x => x.Id == c.ParentCategoryId))?.Name;
        return ToDto(c, parentName);
    }

    public async Task DeleteCategory(Guid id)
    {
        var h = Hospital();
        var c = await _context.MedicineCategories.FirstOrDefaultAsync(x => x.Id == id && x.HospitalId == h) ?? throw AppException.Http(404, new { message = "Category not found." });
        if (await _context.MedicineCategories.AnyAsync(x => x.ParentCategoryId == id)) throw AppException.Http(409, new { message = "Delete its Minor categories first." });
        if (await _context.Medicines.AnyAsync(m => m.MajorCategoryId == id || m.MinorCategoryId == id)) throw AppException.Http(409, new { message = "Medicines use this category. Make it inactive instead of deleting it." });
        _context.MedicineCategories.Remove(c);
        await _context.SaveChangesAsync();
    }

    private async Task EnsureUniqueCategory(Guid h, string name, Guid? parent, Guid? except)
    {
        var lower = name.ToLower();
        if (await _context.MedicineCategories.AnyAsync(c => c.HospitalId == h && c.ParentCategoryId == parent && c.Id != except && c.Name.ToLower() == lower))
            throw AppException.Http(409, new { message = parent == null ? $"A Major category named '{name}' already exists." : $"This Major category already has a Minor category named '{name}'." });
    }

    private static MedicineCategoryDto ToDto(MedicineCategory c, string? parentName) => new()
    {
        Id = c.Id, Name = c.Name, ParentCategoryId = c.ParentCategoryId, ParentName = parentName,
        Level = c.ParentCategoryId == null ? "Major" : "Minor", Description = c.Description, IsActive = c.IsActive,
    };

    public async Task<PharmacyMasterPage<PharmacyManufacturerDto>> GetManufacturers(PharmacyMasterQuery q)
    {
        var h = Hospital();
        var (page, size) = Paging(q.Page, q.PageSize);
        var all = _context.PharmacyManufacturers.Where(x => x.HospitalId == h);
        var query = all;
        if (q.Active.HasValue) query = query.Where(x => x.IsActive == q.Active.Value);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var t = q.Search.Trim().ToLower();
            query = query.Where(x => x.Name.ToLower().Contains(t) || (x.ContactPerson != null && x.ContactPerson.ToLower().Contains(t)) || (x.Phone != null && x.Phone.Contains(t)));
        }
        var total = await query.CountAsync();
        var rows = await query.OrderBy(x => x.Name).Skip((page - 1) * size).Take(size).ToListAsync();
        var ids = rows.Select(r => r.Id).ToList();
        var use = await _context.Medicines.Where(m => m.ManufacturerId != null && ids.Contains(m.ManufacturerId.Value))
            .GroupBy(m => m.ManufacturerId!.Value).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        return new PharmacyMasterPage<PharmacyManufacturerDto>
        {
            Items = rows.Select(x => new PharmacyManufacturerDto { Id = x.Id, Name = x.Name, ContactPerson = x.ContactPerson, Phone = x.Phone, Address = x.Address, IsActive = x.IsActive, MedicineCount = use.GetValueOrDefault(x.Id) }).ToList(),
            TotalCount = total, TotalAll = await all.CountAsync(), ActiveCount = await all.CountAsync(x => x.IsActive), Page = page, PageSize = size,
        };
    }

    public async Task<PharmacyManufacturerDto> SaveManufacturer(Guid? id, PharmacyManufacturerRequest r)
    {
        var h = Hospital();
        var name = Required(r.Name, 150, "Manufacturer name");
        if (await _context.PharmacyManufacturers.AnyAsync(x => x.HospitalId == h && x.Id != id && x.Name.ToLower() == name.ToLower()))
            throw AppException.Http(409, new { message = $"A manufacturer named '{name}' already exists." });
        PharmacyManufacturer m;
        if (id == null) { m = new PharmacyManufacturer { HospitalId = h }; _context.PharmacyManufacturers.Add(m); }
        else m = await _context.PharmacyManufacturers.FirstOrDefaultAsync(x => x.Id == id && x.HospitalId == h) ?? throw AppException.Http(404, new { message = "Manufacturer not found." });
        var renamed = id != null && m.Name != name;
        m.Name = name; m.ContactPerson = Clean(r.ContactPerson, 100, "Contact person"); m.Phone = Clean(r.Phone, 30, "Phone"); m.Address = Clean(r.Address, 300, "Address");
        m.IsActive = id == null || r.IsActive; m.UpdatedAtUtc = DateTime.UtcNow;
        if (renamed)
            foreach (var med in await _context.Medicines.Where(x => x.ManufacturerId == m.Id).ToListAsync()) med.Manufacturer = name;
        await _context.SaveChangesAsync();
        return new PharmacyManufacturerDto { Id = m.Id, Name = m.Name, ContactPerson = m.ContactPerson, Phone = m.Phone, Address = m.Address, IsActive = m.IsActive, MedicineCount = await _context.Medicines.CountAsync(x => x.ManufacturerId == m.Id) };
    }

    public async Task DeleteManufacturer(Guid id)
    {
        var h = Hospital();
        var m = await _context.PharmacyManufacturers.FirstOrDefaultAsync(x => x.Id == id && x.HospitalId == h) ?? throw AppException.Http(404, new { message = "Manufacturer not found." });
        if (await _context.Medicines.AnyAsync(x => x.ManufacturerId == id)) throw AppException.Http(409, new { message = "Medicines use this manufacturer. Make it inactive instead of deleting it." });
        _context.PharmacyManufacturers.Remove(m);
        await _context.SaveChangesAsync();
    }

    public async Task<PharmacyMasterPage<PharmacySupplierDto>> GetSuppliers(PharmacyMasterQuery q)
    {
        var h = Hospital();
        var (page, size) = Paging(q.Page, q.PageSize);
        var all = _context.PharmacySuppliers.Where(x => x.HospitalId == h);
        var query = all;
        if (q.Active.HasValue) query = query.Where(x => x.IsActive == q.Active.Value);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var t = q.Search.Trim().ToLower();
            query = query.Where(x => x.Name.ToLower().Contains(t) || (x.ContactPerson != null && x.ContactPerson.ToLower().Contains(t)) || (x.Phone != null && x.Phone.Contains(t)) || (x.GstNumber != null && x.GstNumber.ToLower().Contains(t)));
        }
        var total = await query.CountAsync();
        var rows = await query.OrderBy(x => x.Name).Skip((page - 1) * size).Take(size).ToListAsync();
        return new PharmacyMasterPage<PharmacySupplierDto>
        {
            Items = rows.Select(SupplierDto).ToList(),
            TotalCount = total, TotalAll = await all.CountAsync(), ActiveCount = await all.CountAsync(x => x.IsActive), Page = page, PageSize = size,
        };
    }

    public async Task<PharmacySupplierDto> SaveSupplier(Guid? id, PharmacySupplierRequest r)
    {
        var h = Hospital();
        var name = Required(r.Name, 150, "Supplier name");
        if (await _context.PharmacySuppliers.AnyAsync(x => x.HospitalId == h && x.Id != id && x.Name.ToLower() == name.ToLower()))
            throw AppException.Http(409, new { message = $"A supplier named '{name}' already exists." });
        PharmacySupplier s;
        if (id == null) { s = new PharmacySupplier { HospitalId = h }; _context.PharmacySuppliers.Add(s); }
        else s = await _context.PharmacySuppliers.FirstOrDefaultAsync(x => x.Id == id && x.HospitalId == h) ?? throw AppException.Http(404, new { message = "Supplier not found." });
        var email = Clean(r.Email, 150, "Email");
        if (email != null && !email.Contains('@')) throw AppException.Http(400, new { message = "Enter a valid email address." });
        s.Name = name; s.ContactPerson = Clean(r.ContactPerson, 100, "Contact person"); s.Phone = Clean(r.Phone, 30, "Phone"); s.Email = email;
        s.Address = Clean(r.Address, 300, "Address"); s.GstNumber = Clean(r.GstNumber, 30, "GST number")?.ToUpperInvariant(); s.DrugLicenceNumber = Clean(r.DrugLicenceNumber, 50, "Drug licence number");
        s.IsActive = id == null || r.IsActive; s.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return SupplierDto(s);
    }

    public async Task DeleteSupplier(Guid id)
    {
        var h = Hospital();
        var s = await _context.PharmacySuppliers.FirstOrDefaultAsync(x => x.Id == id && x.HospitalId == h) ?? throw AppException.Http(404, new { message = "Supplier not found." });
        _context.PharmacySuppliers.Remove(s);
        await _context.SaveChangesAsync();
    }

    private static PharmacySupplierDto SupplierDto(PharmacySupplier x) => new()
    {
        Id = x.Id, Name = x.Name, ContactPerson = x.ContactPerson, Phone = x.Phone, Email = x.Email, Address = x.Address,
        GstNumber = x.GstNumber, DrugLicenceNumber = x.DrugLicenceNumber, IsActive = x.IsActive,
    };

    public async Task<List<LookupOptionDto>> Lookup(string kind, string? search, Guid? parentId, int take)
    {
        var h = Hospital();
        take = Math.Clamp(take, 1, 100);
        var t = search?.Trim().ToLower();
        switch (kind.ToLowerInvariant())
        {
            case "major":
            case "minor":
            {
                var major = kind.Equals("major", StringComparison.OrdinalIgnoreCase);
                var q = _context.MedicineCategories.Where(c => c.HospitalId == h && c.IsActive && (major ? c.ParentCategoryId == null : c.ParentCategoryId != null));
                if (!major && parentId.HasValue) q = q.Where(c => c.ParentCategoryId == parentId);
                if (!string.IsNullOrEmpty(t)) q = q.Where(c => c.Name.ToLower().Contains(t));
                var rows = await q.OrderBy(c => c.Name).Take(take).ToListAsync();
                var pids = rows.Where(r => r.ParentCategoryId != null).Select(r => r.ParentCategoryId!.Value).Distinct().ToList();
                var parents = await _context.MedicineCategories.Where(c => pids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
                return rows.Select(c => new LookupOptionDto { Id = c.Id, Name = c.Name, Detail = c.ParentCategoryId != null && parents.TryGetValue(c.ParentCategoryId.Value, out var pn) ? pn : null }).ToList();
            }
            case "manufacturer":
            {
                var q = _context.PharmacyManufacturers.Where(x => x.HospitalId == h && x.IsActive);
                if (!string.IsNullOrEmpty(t)) q = q.Where(x => x.Name.ToLower().Contains(t));
                return await q.OrderBy(x => x.Name).Take(take).Select(x => new LookupOptionDto { Id = x.Id, Name = x.Name }).ToListAsync();
            }
            case "supplier":
            {
                var q = _context.PharmacySuppliers.Where(x => x.HospitalId == h && x.IsActive);
                if (!string.IsNullOrEmpty(t)) q = q.Where(x => x.Name.ToLower().Contains(t));
                return await q.OrderBy(x => x.Name).Take(take).Select(x => new LookupOptionDto { Id = x.Id, Name = x.Name, Detail = x.Phone }).ToListAsync();
            }
            case "medicine":
            {
                var q = _context.Medicines.Where(x => x.HospitalId == h && x.IsActive);
                if (!string.IsNullOrEmpty(t)) q = q.Where(x => x.Name.ToLower().Contains(t) || x.MedicineCode.ToLower().Contains(t) || (x.GenericName != null && x.GenericName.ToLower().Contains(t)));
                var rows = await q.OrderBy(x => x.Name).Take(take).ToListAsync();
                return rows.Select(x => new LookupOptionDto
                {
                    Id = x.Id, Name = x.Name,
                    Detail = string.Join(" · ", new[] { x.Form, string.IsNullOrWhiteSpace(x.StorageFloor) && string.IsNullOrWhiteSpace(x.StorageRack) && string.IsNullOrWhiteSpace(x.StorageBox) ? null
                        : string.Join(" ", new[] { string.IsNullOrWhiteSpace(x.StorageFloor) ? null : "F" + x.StorageFloor, string.IsNullOrWhiteSpace(x.StorageRack) ? null : "R" + x.StorageRack, string.IsNullOrWhiteSpace(x.StorageBox) ? null : "B" + x.StorageBox }.Where(v => v != null)) }.Where(v => v != null)),
                }).ToList();
            }
            default:
                throw AppException.Http(400, new { message = "Unknown list." });
        }
    }
}
