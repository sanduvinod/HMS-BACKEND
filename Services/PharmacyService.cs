using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Security;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class PharmacyService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly INumberSequence _numbers;
    private readonly IAuditLog _audit;
    private readonly IDoctorAccess _doctors;

    public PharmacyService(IAppDbContext context, ICurrentUserService currentUser, INumberSequence numbers, IAuditLog audit, IDoctorAccess? doctors = null)
    {
        _doctors = doctors ?? NoDoctorAccess.Instance;
        _context = context;
        _currentUser = currentUser;
        _numbers = numbers;
        _audit = audit;
    }

    private Guid HospitalId => _currentUser.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public async Task<List<MedicineBatchDto>> GetStock()
    {
        var hospitalId = HospitalId;
        return await _context.MedicineBatches.Where(b => b.HospitalId == hospitalId)
            .OrderBy(b => b.Medicine.Name).ThenBy(b => b.ExpiryDate)
            .Select(b => new MedicineBatchDto
            {
                Id = b.Id, MedicineId = b.MedicineId, MedicineName = b.Medicine.Name, Form = b.Medicine.Form, Unit = b.Medicine.Unit,
                ReorderLevel = b.Medicine.ReorderLevel, BatchNumber = b.BatchNumber, ExpiryDate = b.ExpiryDate, Quantity = b.Quantity,
                ReceivedQuantity = b.ReceivedQuantity, Rate = b.Rate, Category = b.Category, Supplier = b.Supplier, ReceivedAtUtc = b.ReceivedAtUtc
            }).ToListAsync();
    }

    private static string StatusOf(MedicineBatch b, int reorder, DateOnly today)
        => b.ExpiryDate < today ? "Expired" : b.Quantity == 0 ? "Out of stock" : b.Quantity <= reorder ? "Low stock" : b.ExpiryDate <= today.AddDays(90) ? "Expiring soon" : "In stock";

    public async Task<StockPageDto> GetStockPage(StockQuery q)
    {
        var hospitalId = HospitalId;
        var today = Today;
        var soon = today.AddDays(90);
        var page = Math.Max(1, q.Page);
        var size = Math.Clamp(q.PageSize, 1, 100);
        var all = _context.MedicineBatches.Where(b => b.HospitalId == hospitalId);
        var query = all;
        if (q.MedicineId.HasValue) query = query.Where(b => b.MedicineId == q.MedicineId);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var t = q.Search.Trim().ToLower();
            query = query.Where(b => b.Medicine.Name.ToLower().Contains(t) || b.BatchNumber.ToLower().Contains(t) || b.Medicine.MedicineCode.ToLower().Contains(t)
                || (b.Medicine.GenericName != null && b.Medicine.GenericName.ToLower().Contains(t)) || (b.Medicine.Manufacturer != null && b.Medicine.Manufacturer.ToLower().Contains(t))
                || (b.Medicine.StorageRack != null && b.Medicine.StorageRack.ToLower().Contains(t)));
        }
        IQueryable<MedicineBatch> WithStatus(IQueryable<MedicineBatch> src, string status) => status switch
        {
            "Expired" => src.Where(b => b.ExpiryDate < today),
            "Out of stock" => src.Where(b => b.ExpiryDate >= today && b.Quantity == 0),
            "Low stock" => src.Where(b => b.ExpiryDate >= today && b.Quantity > 0 && b.Quantity <= b.Medicine.ReorderLevel),
            "Expiring soon" => src.Where(b => b.ExpiryDate >= today && b.Quantity > b.Medicine.ReorderLevel && b.ExpiryDate <= soon),
            "In stock" => src.Where(b => b.ExpiryDate > soon && b.Quantity > b.Medicine.ReorderLevel),
            _ => src,
        };
        if (!string.IsNullOrWhiteSpace(q.Status)) query = WithStatus(query, q.Status.Trim());
        var total = await query.CountAsync();
        var ordered = string.Equals(q.SortBy, "received", StringComparison.OrdinalIgnoreCase)
            ? query.OrderByDescending(b => b.ReceivedAtUtc)
            : query.OrderBy(b => b.Medicine.Name).ThenBy(b => b.ExpiryDate);
        var rows = await ordered.Skip((page - 1) * size).Take(size).Select(b => new { Batch = b, Med = b.Medicine }).ToListAsync();

        var catIds = rows.SelectMany(x => new[] { x.Med.MajorCategoryId, x.Med.MinorCategoryId }).Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();
        var cats = catIds.Count == 0 ? new Dictionary<Guid, string>() : await _context.MedicineCategories.Where(c => catIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);
        string? Cat(Guid? id) => id.HasValue && cats.TryGetValue(id.Value, out var n) ? n : null;

        var counts = new Dictionary<string, int>();
        foreach (var s in new[] { "In stock", "Low stock", "Expiring soon", "Expired", "Out of stock" })
            counts[s] = await WithStatus(all, s).CountAsync();

        return new StockPageDto
        {
            Items = rows.Select(x => new StockBatchDto
            {
                Id = x.Batch.Id, MedicineId = x.Batch.MedicineId, MedicineName = x.Med.Name, Form = x.Med.Form, Unit = x.Med.Unit, ReorderLevel = x.Med.ReorderLevel,
                BatchNumber = x.Batch.BatchNumber, ExpiryDate = x.Batch.ExpiryDate, Quantity = x.Batch.Quantity, ReceivedQuantity = x.Batch.ReceivedQuantity, Rate = x.Batch.Rate,
                Category = x.Batch.Category, Supplier = x.Batch.Supplier, ReceivedAtUtc = x.Batch.ReceivedAtUtc, InvoiceReference = x.Batch.InvoiceReference,
                MedicineCode = x.Med.MedicineCode, GenericName = x.Med.GenericName, Manufacturer = x.Med.Manufacturer,
                MajorCategoryName = Cat(x.Med.MajorCategoryId), MinorCategoryName = Cat(x.Med.MinorCategoryId),
                StorageLabel = string.Join(" · ", new[] { string.IsNullOrWhiteSpace(x.Med.StorageFloor) ? null : "Floor " + x.Med.StorageFloor, string.IsNullOrWhiteSpace(x.Med.StorageRack) ? null : "Rack " + x.Med.StorageRack, string.IsNullOrWhiteSpace(x.Med.StorageBox) ? null : "Box " + x.Med.StorageBox }.Where(v => v != null)),
                Status = StatusOf(x.Batch, x.Med.ReorderLevel, today),
            }).ToList(),
            TotalCount = total, TotalAll = await all.CountAsync(), StatusCounts = counts, Page = page, PageSize = size,
        };
    }

    public async Task<MedicineBatchDto> ReceiveBatch(ReceiveBatchRequest request)
    {
        var hospitalId = HospitalId;
        var medicine = await _context.Medicines.FirstOrDefaultAsync(m => m.Id == request.MedicineId && m.HospitalId == hospitalId && m.IsActive)
            ?? throw AppException.Http(400, new { message = "Select a catalogue medicine." });
        var batchNumber = (request.BatchNumber ?? "").Trim();
        if (batchNumber.Length == 0 || batchNumber.Length > 60 || request.ExpiryDate < Today || request.Quantity < 1 || request.Rate <= 0)
            throw AppException.Http(400, new { message = "Complete the batch, a valid expiry, a positive whole quantity and a selling rate above zero." });
        if (request.Quantity > 1_000_000 || request.Rate > 1_000_000m || request.ExpiryDate > Today.AddYears(15))
            throw AppException.Http(400, new { message = "Quantity and rate can be at most 10,00,000, and the expiry at most 15 years ahead." });
        string supplierName;
        if (request.SupplierId.HasValue)
        {
            var sup = await _context.PharmacySuppliers.FirstOrDefaultAsync(s => s.Id == request.SupplierId && s.HospitalId == hospitalId && s.IsActive)
                ?? throw AppException.Http(400, new { message = "Choose a supplier from the list." });
            supplierName = sup.Name;
        }
        else if (!string.IsNullOrWhiteSpace(request.Supplier)) supplierName = request.Supplier.Trim();
        else throw AppException.Http(400, new { message = "Choose the supplier." });
        var invoice = request.InvoiceReference?.Trim();
        if (invoice is { Length: > 60 }) throw AppException.Http(400, new { message = "The invoice reference can be at most 60 characters." });
        if (await _context.MedicineBatches.AnyAsync(b => b.HospitalId == hospitalId && b.MedicineId == medicine.Id && b.BatchNumber.ToLower() == batchNumber.ToLower()))
            throw AppException.Http(409, new { message = "This medicine/batch already exists. Enter a new batch number." });

        var batch = new MedicineBatch
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId, MedicineId = medicine.Id, BatchNumber = batchNumber, ExpiryDate = request.ExpiryDate,
            ReceivedQuantity = request.Quantity, Quantity = request.Quantity, Rate = request.Rate,
            Category = string.IsNullOrWhiteSpace(request.Category) ? (await MajorName(medicine) ?? "Pharmacy") : request.Category.Trim(),
            Supplier = supplierName, SupplierId = request.SupplierId, InvoiceReference = string.IsNullOrEmpty(invoice) ? null : invoice, ReceivedAtUtc = DateTime.UtcNow
        };
        _context.MedicineBatches.Add(batch);
        medicine.StockQuantity += request.Quantity;
        _audit.Record("pharmacy.batch_received", nameof(MedicineBatch), batch.Id.ToString(),
            new { medicine.Name, batch.BatchNumber, batch.Quantity, batch.Supplier });
        await _context.SaveChangesAsync();
        return (await GetStock()).Single(b => b.Id == batch.Id);
    }

    private async Task<string?> MajorName(Medicine m)
        => m.MajorCategoryId.HasValue ? (await _context.MedicineCategories.FirstOrDefaultAsync(c => c.Id == m.MajorCategoryId))?.Name : null;

    private static readonly string[] SaleTypes = { "OP", "IP", "Walk-in" };

    public async Task<PharmacyDashboardDto> GetDashboard(DateOnly? from, DateOnly? to)
    {
        var hospitalId = HospitalId;
        var sales = _context.PharmacySales.Where(s => s.HospitalId == hospitalId);
        sales = await ScopedAsync(sales);
        if (from.HasValue) { var f = DateTime.SpecifyKind(from.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); sales = sales.Where(s => s.SoldAtUtc >= f); }
        if (to.HasValue) { var t = DateTime.SpecifyKind(to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); sales = sales.Where(s => s.SoldAtUtc < t); }
        var byType = await sales.GroupBy(s => s.SaleType).Select(g => new { Type = g.Key, N = g.Count(), Total = g.Sum(x => x.Total) }).ToListAsync();
        var byPay = await sales.GroupBy(s => s.PaymentMode).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        var count = byType.Sum(x => x.N);
        var revenue = byType.Sum(x => x.Total);
        return new PharmacyDashboardDto
        {
            SaleCount = count, Revenue = revenue, AverageBill = count == 0 ? 0 : Math.Round(revenue / count, 2),
            Discounts = await sales.SumAsync(s => (decimal?)s.DiscountAmount) ?? 0,
            ItemsSold = await sales.SelectMany(s => s.Lines).SumAsync(l => (int?)l.Quantity) ?? 0,
            ReturnCount = await sales.SelectMany(s => s.Returns).CountAsync(),
            ByType = SaleTypes.Select(t => new PharmacySaleTypeTotalDto { SaleType = t, Count = byType.FirstOrDefault(x => x.Type == t)?.N ?? 0, Revenue = byType.FirstOrDefault(x => x.Type == t)?.Total ?? 0 }).ToList(),
            ByPayment = byPay.ToDictionary(x => x.Key ?? "Not recorded", x => x.N),
        };
    }

    public async Task<SalesPageDto> GetSalesPage(SalesQuery q)
    {
        var hospitalId = HospitalId;
        var page = Math.Max(1, q.Page); var size = Math.Clamp(q.PageSize, 1, 100);
        var sales = _context.PharmacySales.Where(s => s.HospitalId == hospitalId);
        sales = await ScopedAsync(sales);
        if (!string.IsNullOrWhiteSpace(q.SaleType))
        {
            var type = SaleTypes.FirstOrDefault(t => string.Equals(t, q.SaleType.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw AppException.Http(400, new { message = "Sale type must be OP, IP or Walk-in." });
            sales = sales.Where(s => s.SaleType == type);
        }
        if (q.From.HasValue) { var f = DateTime.SpecifyKind(q.From.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); sales = sales.Where(s => s.SoldAtUtc >= f); }
        if (q.To.HasValue) { var t = DateTime.SpecifyKind(q.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime(); sales = sales.Where(s => s.SoldAtUtc < t); }
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = $"%{q.Search.Trim()}%";
            sales = sales.Where(s => EF.Functions.ILike(s.SaleNumber, term) || EF.Functions.ILike(s.PatientName, term) || EF.Functions.ILike(s.PrescriptionReference, term));
        }
        var total = await sales.CountAsync();
        var rows = await sales.OrderByDescending(s => s.SoldAtUtc).Skip((page - 1) * size).Take(size)
            .Include(s => s.Lines).ThenInclude(l => l.Batch).ThenInclude(b => b.Medicine)
            .Include(s => s.Returns).ToListAsync();
        var admIds = rows.Where(s => s.AdmissionId.HasValue).Select(s => s.AdmissionId!.Value).Distinct().ToList();
        var adms = admIds.Count == 0 ? new Dictionary<Guid, string>() : await _context.Admissions.Where(a => admIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.AdmissionNumber);
        return new SalesPageDto
        {
            TotalCount = total, Page = page, PageSize = size,
            Items = rows.Select(s => { var d = ToDto(s); if (s.AdmissionId is { } id && adms.TryGetValue(id, out var n)) d.AdmissionNumber = n; return d; }).ToList(),
        };
    }

    public async Task<List<PharmacySaleDto>> GetSales()
    {
        var hospitalId = HospitalId;
        var sales = await (await ScopedAsync(_context.PharmacySales.Where(s => s.HospitalId == hospitalId)))
            .Include(s => s.Lines).ThenInclude(l => l.Batch).ThenInclude(b => b.Medicine)
            .Include(s => s.Returns)
            .OrderByDescending(s => s.SoldAtUtc).ToListAsync();
        var admIds = sales.Where(s => s.AdmissionId.HasValue).Select(s => s.AdmissionId!.Value).Distinct().ToList();
        var adms = admIds.Count == 0 ? new Dictionary<Guid, string>() : await _context.Admissions.Where(a => admIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.AdmissionNumber);
        return sales.Select(s => { var d = ToDto(s); if (s.AdmissionId is { } id && adms.TryGetValue(id, out var n)) d.AdmissionNumber = n; return d; }).ToList();
    }

    /// <summary>A restricted doctor only sees sales made to their assigned patients (walk-in sales have no patient, so they are not shown).</summary>
    private async Task<IQueryable<PharmacySale>> ScopedAsync(IQueryable<PharmacySale> sales)
    {
        var mine = await _doctors.AssignedPatientIdsAsync();
        return mine == null ? sales : sales.Where(s => s.PatientId != null && mine.Contains(s.PatientId.Value));
    }

    public async Task<PharmacySaleDto> CreateSale(CreatePharmacySaleRequest request)
    {
        var hospitalId = HospitalId;
        var saleType = SaleTypes.FirstOrDefault(t => string.Equals(t, request.SaleType?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw AppException.Http(400, new { message = "Choose the sale type: OP, IP or Walk-in." });
        Patient? patient = null;
        if (request.PatientId.HasValue || saleType != "Walk-in")
            patient = await _context.Patients.FirstOrDefaultAsync(p => p.Id == request.PatientId && p.HospitalId == hospitalId)
                ?? throw AppException.Http(400, new { message = "Select a patient of this hospital." });
        if (patient != null) await _doctors.EnsurePatientAsync(patient.Id);
        else if (await _doctors.RestrictedDoctorIdAsync() != null) throw AppException.Http(403, new { message = "Walk-in sales are not available to a doctor account." });
        var reference = request.PrescriptionReference?.Trim();
        Prescription? rx = null;
        if (request.PrescriptionId.HasValue)
        {
            rx = await _context.Prescriptions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.PrescriptionId && x.HospitalId == hospitalId)
                ?? throw AppException.Http(400, new { message = "Prescription not found." });
            if (patient == null || rx.PatientId != patient.Id) throw AppException.Http(400, new { message = "That prescription belongs to a different patient." });
            if (rx.Status == "Dispensed") throw AppException.Http(409, new { message = $"{rx.PrescriptionNumber} is already dispensed." });
            // An IP prescription is charged to the admission when it is written; selling it would collect the money twice.
            if (rx.AdmissionId != null && rx.TotalAmount > 0)
                throw AppException.Http(409, new { message = $"{rx.PrescriptionNumber} is already on the IP bill. Mark it dispensed from the queue instead." });
            if (string.IsNullOrEmpty(reference)) reference = rx.PrescriptionNumber;
        }
        if (string.IsNullOrEmpty(reference))
        {
            if (saleType != "Walk-in") throw AppException.Http(400, new { message = "Enter the prescription or reference." });
            reference = "Over the counter";
        }
        var customerName = patient?.FullName ?? (string.IsNullOrWhiteSpace(request.CustomerName) ? "Walk-in customer" : request.CustomerName.Trim());
        if (customerName.Length > 150) throw AppException.Http(400, new { message = "Customer name is too long." });
        var customerPhone = patient == null && !string.IsNullOrWhiteSpace(request.CustomerPhone) ? request.CustomerPhone.Trim() : null;
        if (customerPhone is { Length: > 20 }) throw AppException.Http(400, new { message = "Customer phone is too long." });
        Guid? admissionId = null;
        if (saleType == "IP")
        {
            var adm = await _context.Admissions.FirstOrDefaultAsync(a => a.Id == request.AdmissionId && a.HospitalId == hospitalId)
                ?? throw AppException.Http(400, new { message = "Choose the patient's admission for an IP sale." });
            if (adm.PatientId != patient!.Id) throw AppException.Http(400, new { message = "That admission belongs to a different patient." });
            if (adm.Status != "Admitted") throw AppException.Http(400, new { message = "That admission is no longer active." });
            admissionId = adm.Id;
        }
        else if (request.AdmissionId.HasValue) throw AppException.Http(400, new { message = "An admission can only be linked to an IP sale." });
        var lines = request.Lines ?? new();
        if (lines.Count == 0)
            throw AppException.Http(400, new { message = "Add at least one item." });
        if (lines.Select(l => l.BatchId).Distinct().Count() != lines.Count || lines.Any(l => l.Quantity < 1))
            throw AppException.Http(400, new { message = "Each batch once, with a whole quantity of at least 1." });

        var ids = lines.Select(l => l.BatchId).ToList();
        var batches = await _context.MedicineBatches.Include(b => b.Medicine)
            .Where(b => ids.Contains(b.Id) && b.HospitalId == hospitalId).ToListAsync();
        if (batches.Count != ids.Count)
            throw AppException.Http(400, new { message = "Invalid batch." });

        var subtotal = lines.Sum(l => batches.Single(b => b.Id == l.BatchId).Rate * l.Quantity);
        if (request.DiscountAmount < 0 || request.DiscountAmount > subtotal)
            throw AppException.Http(400, new { message = "Discount must be between zero and the subtotal." });
        var member = patient == null ? new MemberDiscounts.Result(0, "") : await MemberDiscounts.CalculateAsync(_context, hospitalId, patient.Id, DateOnly.FromDateTime(DateTime.Now), new[] { ("Pharmacy", subtotal) });
        var discountReason = MemberDiscounts.Check(request.DiscountAmount, request.DiscountReason, member, _currentUser.Has(Permissions.BillingDiscountOverride));
        var paymentReference = PaymentRules.Check(request.PaymentMode, request.PaymentReference);

        var strategy = _context.Database.CreateExecutionStrategy();
        var saleId = await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _context.Database.BeginTransactionAsync();
            var today = Today;
            foreach (var line in lines)
            {
                var taken = await _context.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE "MedicineBatches" SET "Quantity" = "Quantity" - {line.Quantity}
                    WHERE "Id" = {line.BatchId} AND "HospitalId" = {hospitalId} AND "Quantity" >= {line.Quantity} AND "ExpiryDate" >= {today}
                    """);
                if (taken != 1)
                {
                    await tx.RollbackAsync();
                    var b = batches.Single(x => x.Id == line.BatchId);
                    throw AppException.Http(409, new { code = "STOCK_UNAVAILABLE", message = $"{b.Medicine.Name} batch {b.BatchNumber} is expired or does not have {line.Quantity} in stock." });
                }
                await _context.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE "Medicines" SET "StockQuantity" = GREATEST(0, "StockQuantity" - {line.Quantity}) WHERE "Id" = {batches.Single(x => x.Id == line.BatchId).MedicineId}
                    """);
            }

            if (rx != null) await DispenseAgainstAsync(rx.Id, hospitalId, lines.Select(l => (batches.Single(x => x.Id == l.BatchId).Medicine.Name, l.Quantity)).ToList());

            var year = DateTime.Now.Year;
            var sale = new PharmacySale
            {
                Id = Guid.NewGuid(), HospitalId = hospitalId,
                SaleNumber = $"PH-{year}-{await _numbers.NextAsync(hospitalId, $"pharmacy-sale:{year}"):D5}",
                PatientId = patient?.Id, PatientName = customerName, CustomerPhone = customerPhone, PrescriptionReference = reference,
                Subtotal = subtotal, DiscountAmount = request.DiscountAmount,
                DiscountReason = discountReason,
                Total = subtotal - request.DiscountAmount, SoldAtUtc = DateTime.UtcNow, PaymentMode = request.PaymentMode, PaymentReference = paymentReference,
                SaleType = saleType, AdmissionId = admissionId
            };
            foreach (var line in lines)
            {
                var b = batches.Single(x => x.Id == line.BatchId);
                sale.Lines.Add(new PharmacySaleLine
                {
                    Id = Guid.NewGuid(), HospitalId = hospitalId, SaleId = sale.Id, BatchId = b.Id, MedicineName = b.Medicine.Name,
                    BatchNumber = b.BatchNumber, ExpiryDate = b.ExpiryDate, Rate = b.Rate, Quantity = line.Quantity
                });
            }
            _context.PharmacySales.Add(sale);
            _audit.Record("pharmacy.sale", nameof(PharmacySale), sale.Id.ToString(), new { sale.SaleNumber, sale.Total, Lines = lines.Count });
            await _context.SaveChangesAsync();
            await tx.CommitAsync();
            return sale.Id;
        });
        return (await GetSales()).Single(s => s.Id == saleId);
    }

    /// <summary>Records a return into quarantine. Saleable stock is not changed; refunds are reviewed separately.</summary>
    /// <summary>Records the sold quantities on the prescription. Runs inside the sale's transaction.</summary>
    private async Task DispenseAgainstAsync(Guid prescriptionId, Guid hospitalId, List<(string Medicine, int Quantity)> sold)
    {
        // Locks the row, so two counters cannot dispense the same prescription at once.
        var open = await _context.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "Prescriptions" SET "UpdatedAtUtc" = {DateTime.UtcNow}
            WHERE "Id" = {prescriptionId} AND "HospitalId" = {hospitalId} AND "Status" <> 'Dispensed'
            """);
        if (open != 1) throw AppException.Http(409, new { message = "This prescription is already dispensed." });

        var rx = await _context.Prescriptions.Include(x => x.Items).FirstAsync(x => x.Id == prescriptionId);
        var matched = false;
        foreach (var group in sold.GroupBy(s => s.Medicine.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            var left = group.Sum(s => s.Quantity);
            foreach (var item in rx.Items.Where(i => string.Equals(i.MedicineName.Trim(), group.Key, StringComparison.OrdinalIgnoreCase)))
            {
                matched = true;
                var take = Math.Min(left, Math.Max(0, item.Quantity - item.DispensedQuantity));
                item.DispensedQuantity += take;
                left -= take;
            }
        }
        if (!matched) throw AppException.Http(400, new { message = "None of these items are on the prescription." });
        var complete = rx.Items.All(i => i.DispensedQuantity >= i.Quantity);
        rx.Status = complete ? "Dispensed" : "Partially Dispensed";
        rx.AmountReceived = complete;
    }

    public async Task<PharmacySaleDto> RecordReturn(Guid saleId, PharmacyReturnRequest request)
    {
        var hospitalId = HospitalId;
        var sale = await _context.PharmacySales.Include(s => s.Lines).Include(s => s.Returns)
            .FirstOrDefaultAsync(s => s.Id == saleId && s.HospitalId == hospitalId)
            ?? throw AppException.Http(404, new { message = "Sale not found." });
        if (sale.PatientId.HasValue) await _doctors.EnsurePatientAsync(sale.PatientId.Value);
        else if (await _doctors.RestrictedDoctorIdAsync() != null) throw AppException.Http(404, new { message = "Sale not found." });
        var line = sale.Lines.FirstOrDefault(l => l.Id == request.SaleLineId)
            ?? throw AppException.Http(400, new { message = "Select a sold batch." });
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw AppException.Http(400, new { message = "Enter the return reason." });
        if (request.Quantity < 1 || request.Quantity > line.Quantity - line.ReturnedQuantity)
            throw AppException.Http(400, new { message = "Return quantity exceeds the remaining sold quantity." });

        line.ReturnedQuantity += request.Quantity;
        sale.Returns.Add(new PharmacyReturn
        {
            Id = Guid.NewGuid(), HospitalId = hospitalId, SaleId = sale.Id, SaleLineId = line.Id, Quantity = request.Quantity,
            Reason = request.Reason.Trim(), ReturnedAtUtc = DateTime.UtcNow
        });
        _audit.Record("pharmacy.return", nameof(PharmacySale), sale.Id.ToString(), new { sale.SaleNumber, line.MedicineName, line.BatchNumber, request.Quantity, request.Reason });
        await _context.SaveChangesAsync();
        return (await GetSales()).Single(s => s.Id == sale.Id);
    }

    internal static PharmacySaleDto ToDto(PharmacySale s) => new()
    {
        AllowedActions = RowActions.PharmacySale(),
        ReportIssued = s.ReportIssuedAtUtc != null, ReportIssuedAtUtc = s.ReportIssuedAtUtc,
        Id = s.Id, SaleNumber = s.SaleNumber, PatientId = s.PatientId, PatientName = s.PatientName, CustomerPhone = s.CustomerPhone, PrescriptionReference = s.PrescriptionReference,
        Subtotal = s.Subtotal, DiscountAmount = s.DiscountAmount, DiscountReason = s.DiscountReason, Total = s.Total, SoldAtUtc = s.SoldAtUtc, PaymentMode = s.PaymentMode, PaymentReference = s.PaymentReference, SaleType = s.SaleType, AdmissionId = s.AdmissionId,
        Lines = s.Lines.OrderBy(l => l.MedicineName).Select(l => new PharmacySaleLineDto
        {
            Id = l.Id, BatchId = l.BatchId, MedicineId = l.Batch?.MedicineId ?? Guid.Empty, MedicineName = l.MedicineName,
            Form = l.Batch?.Medicine?.Form ?? "", Unit = l.Batch?.Medicine?.Unit ?? "", BatchNumber = l.BatchNumber, ExpiryDate = l.ExpiryDate,
            Rate = l.Rate, Quantity = l.Quantity, ReturnedQuantity = l.ReturnedQuantity
        }).ToList(),
        Returns = s.Returns.OrderBy(r => r.ReturnedAtUtc).Select(r => new PharmacyReturnDto
        {
            Id = r.Id, SaleLineId = r.SaleLineId, Quantity = r.Quantity, Reason = r.Reason, ReturnedAtUtc = r.ReturnedAtUtc,
            Name = s.Lines.Where(l => l.Id == r.SaleLineId).Select(l => l.MedicineName + " · " + l.BatchNumber).FirstOrDefault() ?? ""
        }).ToList()
    };
}
