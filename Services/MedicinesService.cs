using HMS.Application.Common.Interfaces;
using HMS.Application.Common;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System;

namespace HMS.Application.Services;

public class MedicinesService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly INumberSequence _numbers;

    public MedicinesService(IAppDbContext context, ICurrentUserService currentUserService, INumberSequence numbers)
    {
        _context = context;
        _currentUserService = currentUserService;
        _numbers = numbers;
    }

    public async Task<List<MedicineDto>> GetMedicines(string? search = null, string? form = null)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        var query = _context.Medicines.AsQueryable();

        if (targetHospitalId.HasValue && targetHospitalId != Guid.Empty)
        {
            query = query.Where(m => m.HospitalId == targetHospitalId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(m => m.Name.ToLower().Contains(term) ||
                                     m.MedicineCode.ToLower().Contains(term) ||
                                     (m.GenericName != null && m.GenericName.ToLower().Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(form))
        {
            var f = form.Trim().ToLower();
            query = query.Where(m => m.Form.ToLower() == f);
        }

        var medicines = await query
            .OrderByDescending(m => m.CreatedAtUtc).ThenBy(m => m.Name)
            .Select(m => MapToDto(m))
            .ToListAsync();

        await AttachNames(medicines);
        return medicines;
    }

    public async Task<MedicinePageDto> GetMedicinePage(MedicineQuery q)
    {
        var h = _currentUserService.HospitalId;
        var page = Math.Max(1, q.Page);
        var size = Math.Clamp(q.PageSize, 1, 100);
        var all = _context.Medicines.Where(m => m.HospitalId == h);
        var query = all;
        if (q.MajorCategoryId.HasValue) query = query.Where(m => m.MajorCategoryId == q.MajorCategoryId);
        if (q.MinorCategoryId.HasValue) query = query.Where(m => m.MinorCategoryId == q.MinorCategoryId);
        if (q.ManufacturerId.HasValue) query = query.Where(m => m.ManufacturerId == q.ManufacturerId);
        if (!string.IsNullOrWhiteSpace(q.Form)) { var f = q.Form.Trim().ToLower(); query = query.Where(m => m.Form.ToLower() == f); }
        if (q.Active.HasValue) query = query.Where(m => m.IsActive == q.Active.Value);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var t = q.Search.Trim().ToLower();
            query = query.Where(m => m.Name.ToLower().Contains(t) || m.MedicineCode.ToLower().Contains(t)
                || (m.GenericName != null && m.GenericName.ToLower().Contains(t)) || (m.Manufacturer != null && m.Manufacturer.ToLower().Contains(t)));
        }
        var total = await query.CountAsync();
        var rows = await query.OrderBy(m => m.Name).Skip((page - 1) * size).Take(size).ToListAsync();
        var items = rows.Select(MapToDto).ToList();
        await AttachNames(items);
        return new MedicinePageDto
        {
            Items = items, TotalCount = total, TotalAll = await all.CountAsync(), ActiveCount = await all.CountAsync(m => m.IsActive),
            NoLocation = await all.CountAsync(m => m.StorageFloor == null && m.StorageRack == null && m.StorageBox == null), Page = page, PageSize = size,
        };
    }

    private async Task<MedicineDto> WithNames(Medicine m) { var d = MapToDto(m); await AttachNames(new List<MedicineDto> { d }); return d; }

    private async Task AttachNames(List<MedicineDto> items)
    {
        var ids = items.SelectMany(i => new[] { i.MajorCategoryId, i.MinorCategoryId }).Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();
        if (ids.Count == 0) return;
        var names = await _context.MedicineCategories.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
        foreach (var i in items)
        {
            if (i.MajorCategoryId is { } a && names.TryGetValue(a, out var an)) i.MajorCategoryName = an;
            if (i.MinorCategoryId is { } b && names.TryGetValue(b, out var bn)) i.MinorCategoryName = bn;
        }
    }

    private async Task<string?> CheckLinks(Guid hospitalId, Guid? major, Guid? minor, Guid? manufacturer, string? manufacturerText)
    {
        if (minor.HasValue && !major.HasValue) throw AppException.Http(400, new { message = "Choose the Major category before the Minor category." });
        if (major.HasValue)
        {
            var m = await _context.MedicineCategories.FirstOrDefaultAsync(c => c.Id == major && c.HospitalId == hospitalId);
            if (m == null || m.ParentCategoryId != null) throw AppException.Http(400, new { message = "Choose a valid Major category." });
        }
        if (minor.HasValue)
        {
            var n = await _context.MedicineCategories.FirstOrDefaultAsync(c => c.Id == minor && c.HospitalId == hospitalId);
            if (n == null || n.ParentCategoryId != major) throw AppException.Http(400, new { message = "The Minor category does not belong to the chosen Major category." });
        }
        if (manufacturer.HasValue)
        {
            var mf = await _context.PharmacyManufacturers.FirstOrDefaultAsync(c => c.Id == manufacturer && c.HospitalId == hospitalId)
                     ?? throw AppException.Http(400, new { message = "Choose a valid manufacturer." });
            return mf.Name;
        }
        return string.IsNullOrWhiteSpace(manufacturerText) ? null : manufacturerText.Trim();
    }

    private static string? Place(string? v, string label)
    {
        var t = v?.Trim();
        if (string.IsNullOrEmpty(t)) return null;
        if (t.Length > 40) throw AppException.Http(400, new { message = $"{label} can be at most 40 characters." });
        return t;
    }

    public async Task<MedicineDto> GetMedicine(Guid id)
    {
        var m = await _context.Medicines.FirstOrDefaultAsync(x => x.Id == id);
        if (m == null) throw AppException.Http(404, new { message = "Medicine not found" });

        var dto = MapToDto(m);
        await AttachNames(new List<MedicineDto> { dto });
        return dto;
    }

    public async Task<MedicineDto> CreateMedicine(CreateMedicineRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw AppException.Http(400, new { message = "Medicine name is required." });

        if (request.UnitPrice < 0)
            throw AppException.Http(400, new { message = "Unit price cannot be negative." });

        var targetHospitalId = _currentUserService.HospitalId;
        if (!targetHospitalId.HasValue || targetHospitalId == Guid.Empty)
        {
            throw AppException.Http(400, new { message = "Active hospital context is required." });
        }

        var trimmedName = request.Name.Trim();
        var nameExists = await _context.Medicines.AnyAsync(m => m.HospitalId == targetHospitalId.Value && m.Name.ToLower() == trimmedName.ToLower());
        if (nameExists)
        {
            throw AppException.Http(409, new { message = $"Medicine with name '{trimmedName}' already exists in your inventory." });
        }

        string code = request.MedicineCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(code))
        {
            var medicineHospitalId = targetHospitalId.Value;
            code = await _numbers.NextFreeCodeAsync(medicineHospitalId, "medicine", n => $"MED-{n:D4}",
                c => _context.Medicines.AnyAsync(m => m.HospitalId == medicineHospitalId && m.MedicineCode.ToLower() == c.ToLower()));
        }

        var codeExists = await _context.Medicines.AnyAsync(m => m.HospitalId == targetHospitalId.Value && m.MedicineCode.ToLower() == code.ToLower());
        if (codeExists)
            throw AppException.Http(409, new { message = $"Medicine with code '{code}' already exists." });

        var manufacturerName = await CheckLinks(targetHospitalId.Value, request.MajorCategoryId, request.MinorCategoryId, request.ManufacturerId, request.Manufacturer);
        var med = new Medicine
        {
            MajorCategoryId = request.MajorCategoryId, MinorCategoryId = request.MinorCategoryId, ManufacturerId = request.ManufacturerId,
            StorageFloor = Place(request.StorageFloor, "Floor"), StorageRack = Place(request.StorageRack, "Rack"), StorageBox = Place(request.StorageBox, "Box"),
            Id = Guid.NewGuid(),
            HospitalId = targetHospitalId.Value,
            MedicineCode = code,
            Name = trimmedName,
            GenericName = request.GenericName?.Trim(),
            Form = string.IsNullOrWhiteSpace(request.Form) ? "Tablet" : request.Form.Trim(),
            Unit = string.IsNullOrWhiteSpace(request.Unit) ? "strip" : request.Unit.Trim(),
            Manufacturer = manufacturerName,
            UnitPrice = request.UnitPrice >= 0 ? request.UnitPrice : 0.00m,
            ReorderLevel = request.ReorderLevel >= 0 ? request.ReorderLevel : 20,
            StockQuantity = request.StockQuantity >= 0 ? request.StockQuantity : 0,
            BatchNumber = request.BatchNumber?.Trim(),
            ExpiryDate = request.ExpiryDate,
            DrugSchedule = string.IsNullOrWhiteSpace(request.DrugSchedule) ? "General" : request.DrugSchedule.Trim(),
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.Medicines.Add(med);
        await _context.SaveChangesAsync();

        return await WithNames(med);
    }

    public async Task<MedicineDto> UpdateMedicine(Guid id, UpdateMedicineRequest request)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        var med = await _context.Medicines.FirstOrDefaultAsync(m => m.Id == id && m.HospitalId == targetHospitalId);
        if (med == null) throw AppException.Http(404, new { message = "Medicine not found." });

        if (string.IsNullOrWhiteSpace(request.Name))
            throw AppException.Http(400, new { message = "Medicine name is required." });

        if (request.UnitPrice < 0)
            throw AppException.Http(400, new { message = "Unit price cannot be negative." });

        var trimmedName = request.Name.Trim();
        var duplicateName = await _context.Medicines.AnyAsync(m => m.HospitalId == med.HospitalId && m.Id != id && m.Name.ToLower() == trimmedName.ToLower());
        if (duplicateName)
            throw AppException.Http(409, new { message = $"Another medicine with name '{trimmedName}' already exists." });

        med.Name = trimmedName;
        med.GenericName = request.GenericName?.Trim();
        med.Form = string.IsNullOrWhiteSpace(request.Form) ? "Tablet" : request.Form.Trim();
        med.Unit = string.IsNullOrWhiteSpace(request.Unit) ? "strip" : request.Unit.Trim();
        med.Manufacturer = await CheckLinks(med.HospitalId, request.MajorCategoryId, request.MinorCategoryId, request.ManufacturerId, request.Manufacturer);
        med.MajorCategoryId = request.MajorCategoryId; med.MinorCategoryId = request.MinorCategoryId; med.ManufacturerId = request.ManufacturerId;
        med.StorageFloor = Place(request.StorageFloor, "Floor"); med.StorageRack = Place(request.StorageRack, "Rack"); med.StorageBox = Place(request.StorageBox, "Box");
        med.UnitPrice = request.UnitPrice;
        med.ReorderLevel = request.ReorderLevel;
        med.StockQuantity = request.StockQuantity;
        med.BatchNumber = request.BatchNumber?.Trim();
        med.ExpiryDate = request.ExpiryDate;
        med.DrugSchedule = string.IsNullOrWhiteSpace(request.DrugSchedule) ? "General" : request.DrugSchedule.Trim();
        med.IsActive = request.IsActive;

        await _context.SaveChangesAsync();
        return await WithNames(med);
    }

    public async Task<MedicineDto> AdjustStock(Guid id, StockAdjustmentRequest request)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        var med = await _context.Medicines.FirstOrDefaultAsync(m => m.Id == id && m.HospitalId == targetHospitalId);
        if (med == null) throw AppException.Http(404, new { message = "Medicine not found." });

        if (await _context.MedicineBatches.AnyAsync(b => b.MedicineId == med.Id))
            throw AppException.Http(409, new { code = "BATCH_TRACKED", message = "This medicine is stocked by batch. Receive new stock as a batch in Pharmacy." });
        var newQty = med.StockQuantity + request.QuantityDelta;
        if (newQty < 0)
            throw AppException.Http(400, new { message = $"Cannot reduce stock below zero. Current stock: {med.StockQuantity}." });

        med.StockQuantity = newQty;
        if (!string.IsNullOrWhiteSpace(request.BatchNumber))
            med.BatchNumber = request.BatchNumber.Trim();
        if (request.ExpiryDate.HasValue)
            med.ExpiryDate = request.ExpiryDate.Value;

        await _context.SaveChangesAsync();
        return await WithNames(med);
    }

    public async Task<object?> DeleteMedicine(Guid id)
    {
        var targetHospitalId = _currentUserService.HospitalId;
        var med = await _context.Medicines.FirstOrDefaultAsync(m => m.Id == id && m.HospitalId == targetHospitalId);
        if (med == null) throw AppException.Http(404, new { message = "Medicine not found." });

        _context.Medicines.Remove(med);
        await _context.SaveChangesAsync();

        return null;
    }

    private static MedicineDto MapToDto(Medicine m)
    {
        return new MedicineDto
        {
            Id = m.Id,
            HospitalId = m.HospitalId,
            MedicineCode = m.MedicineCode,
            Name = m.Name,
            GenericName = m.GenericName,
            Form = m.Form,
            Unit = m.Unit,
            Manufacturer = m.Manufacturer,
            UnitPrice = m.UnitPrice,
            ReorderLevel = m.ReorderLevel,
            StockQuantity = m.StockQuantity,
            BatchNumber = m.BatchNumber,
            ExpiryDate = m.ExpiryDate,
            DrugSchedule = m.DrugSchedule,
            IsActive = m.IsActive,
            CreatedAtUtc = m.CreatedAtUtc,
            MajorCategoryId = m.MajorCategoryId, MinorCategoryId = m.MinorCategoryId, ManufacturerId = m.ManufacturerId,
            StorageFloor = m.StorageFloor, StorageRack = m.StorageRack, StorageBox = m.StorageBox,
            StorageLabel = string.Join(" · ", new[] { string.IsNullOrWhiteSpace(m.StorageFloor) ? null : "Floor " + m.StorageFloor, string.IsNullOrWhiteSpace(m.StorageRack) ? null : "Rack " + m.StorageRack, string.IsNullOrWhiteSpace(m.StorageBox) ? null : "Box " + m.StorageBox }.Where(x => x != null))
        };
    }
}
