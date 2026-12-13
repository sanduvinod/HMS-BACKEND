using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HMS.Application.Common;
using HMS.Application.Common.Interfaces;
using HMS.Application.DTOs;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Services;

public class SettingsService
{
    public static readonly IReadOnlyList<string> DefaultDepartments = new[] { "Administration", "Front office", "Nursing", "Laboratory", "Radiology", "Pharmacy", "Housekeeping", "Medical" };
    public static readonly IReadOnlyList<string> DefaultJobRoles = new[] { "Administrator", "Receptionist", "Nurse", "Lab technician", "Radiology technician", "Pharmacist", "Housekeeping staff", "Doctor" };
    public static readonly IReadOnlyList<string> DefaultCategories = new[] { "Consultation", "Laboratory", "Radiology", "Procedure", "Pharmacy", "Nursing" };
    public static readonly IReadOnlyList<string> Modules = new[]
    {
        "Dashboard", "Patients", "Appointments", "OP Billing", "IP Billing", "Admissions & Beds", "Laboratory", "Radiology", "Pharmacy",
        "Nursing", "Housekeeping", "Employees", "Memberships", "Doctor payments", "Tasks", "MRD", "Insurance / TPA",
        "Operation theatre", "Equipment", "Settings",
    };

    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly IAuditLog _audit;

    public SettingsService(IAppDbContext db, ICurrentUserService user, IAuditLog audit)
    {
        _db = db;
        _user = user;
        _audit = audit;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });

    public static void AddDefaults(IAppDbContext db, Guid hospitalId)
    {
        var order = 0;
        foreach (var d in DefaultDepartments) db.HospitalListItems.Add(new HospitalListItem { Id = Guid.NewGuid(), HospitalId = hospitalId, Kind = "Department", Name = d, SortOrder = order++ });
        foreach (var r in DefaultJobRoles) db.HospitalListItems.Add(new HospitalListItem { Id = Guid.NewGuid(), HospitalId = hospitalId, Kind = "JobRole", Name = r, SortOrder = order++ });
        foreach (var c in DefaultCategories) db.HospitalListItems.Add(new HospitalListItem { Id = Guid.NewGuid(), HospitalId = hospitalId, Kind = "Category", Name = c, SortOrder = order++ });
        RegistrationFee.AddDefault(db, hospitalId, order++);
    }

    public async Task<HospitalListsDto> GetLists()
    {
        var hospitalId = HospitalId;
        var items = await _db.HospitalListItems.Where(i => i.HospitalId == hospitalId).OrderBy(i => i.SortOrder).ThenBy(i => i.CreatedAtUtc).ToListAsync();
        var referrals = await _db.ReferralDoctors.Where(r => r.HospitalId == hospitalId && r.IsActive).OrderByDescending(r => r.CreatedAtUtc).ThenBy(r => r.Name).ToListAsync();
        return new HospitalListsDto
        {
            Departments = items.Where(i => i.Kind == "Department").Select(i => new DepartmentItemDto { Name = i.Name, Modules = i.Modules.ToList() }).ToList(),
            JobRoles = items.Where(i => i.Kind == "JobRole").Select(i => new JobRoleItemDto { Name = i.Name, Department = i.Department, Module = i.Module }).ToList(),
            Categories = items.Where(i => i.Kind == "Category").Select(i => i.Name).ToList(),
            Referrals = referrals.Select(ToDto).ToList(),
            Modules = Modules.ToList(),
        };
    }

    public static readonly string[] ProtectedCategories = { "Laboratory", "Radiology", RegistrationFee.Category };

    private static void EnsureCategoryEditable(string name)
    {
        if (ProtectedCategories.Contains(name, StringComparer.OrdinalIgnoreCase))
            throw AppException.Http(409, new { message = $"The {name} category is built in and cannot be renamed or deleted." });
    }

    public async Task<HospitalListsDto> RenameCategory(string name, AddListItemRequest r)
    {
        var hospitalId = HospitalId;
        var newName = (r.Name ?? "").Trim();
        if (newName.Length < 2 || newName.Length > 80) throw AppException.Http(400, new { message = "Enter a category name between 2 and 80 characters." });
        EnsureCategoryEditable(name);
        var item = await _db.HospitalListItems.FirstOrDefaultAsync(i => i.HospitalId == hospitalId && i.Kind == "Category" && i.Name == name)
            ?? throw AppException.Http(404, new { message = "Category not found." });
        if (await _db.HospitalListItems.AnyAsync(i => i.HospitalId == hospitalId && i.Kind == "Category" && i.Id != item.Id && i.Name.ToLower() == newName.ToLower()))
            throw AppException.Http(409, new { message = "A category with this name already exists." });
        var services = await _db.BillableServices.Where(s => s.HospitalId == hospitalId && s.Category == item.Name).ToListAsync();
        var existing = await _db.BillableServices.Where(s => s.HospitalId == hospitalId && s.Category == newName).Select(s => s.Name.ToLower()).ToListAsync();
        if (services.Select(s => s.Name.ToLower()).Intersect(existing).Any())
            throw AppException.Http(409, new { message = "Two services would end up with the same name in this category." });
        var old = item.Name;
        item.Name = newName;
        foreach (var s in services) s.Category = newName;
        _audit.Record("category.renamed", nameof(HospitalListItem), item.Id.ToString(), new { by = _user.Username, changes = new[] { new { Field = "Name", From = old, To = newName } } });
        await _db.SaveChangesAsync();
        return await GetLists();
    }

    public async Task<HospitalListsDto> DeleteCategory(string name)
    {
        var hospitalId = HospitalId;
        EnsureCategoryEditable(name);
        var item = await _db.HospitalListItems.FirstOrDefaultAsync(i => i.HospitalId == hospitalId && i.Kind == "Category" && i.Name == name)
            ?? throw AppException.Http(404, new { message = "Category not found." });
        var used = await _db.BillableServices.CountAsync(s => s.HospitalId == hospitalId && s.Category == item.Name);
        if (used > 0) throw AppException.Http(409, new { message = $"{used} service(s) use this category. Move or delete them first." });
        _db.HospitalListItems.Remove(item);
        _audit.Record("category.deleted", nameof(HospitalListItem), item.Id.ToString(), new { by = _user.Username, changes = new[] { new { Field = "Name", From = item.Name, To = "—" } } });
        await _db.SaveChangesAsync();
        return await GetLists();
    }

    public async Task<HospitalListsDto> AddItem(string kind, AddListItemRequest r)
    {
        var hospitalId = HospitalId;
        var name = (r.Name ?? "").Trim();
        if (name.Length < 2 || name.Length > 80) throw AppException.Http(400, new { message = "Enter a unique name between 2 and 80 characters." });
        var lower = name.ToLower();
        var existing = await _db.HospitalListItems.FirstOrDefaultAsync(i => i.HospitalId == hospitalId && i.Kind == kind && i.Name.ToLower() == lower);
        string? department = null, module = null;
        if (kind == "JobRole")
        {
            department = (r.Department ?? "").Trim();
            // The sidebar module is no longer chosen when a role is created (the permissions decide what the user sees); a value sent by an older
            // client is kept only if it is a real module, and an existing role keeps the module it already has.
            module = (r.Module ?? "").Trim();
            module = Modules.Contains(module) ? module : null;
            if (!await _db.HospitalListItems.AnyAsync(i => i.HospitalId == hospitalId && i.Kind == "Department" && i.Name == department))
                throw AppException.Http(400, new { message = "Choose a department for the job role." });
        }
        if (existing != null)
        {
            if (kind != "JobRole")
                throw AppException.Http(409, new { message = "Enter a unique name between 2 and 80 characters." });
            var changes = new List<object>();
            if (!string.Equals(existing.Department, department, StringComparison.Ordinal)) changes.Add(new { Field = "Department", From = existing.Department ?? "—", To = department ?? "—" });
            if (module != null && !string.Equals(existing.Module, module, StringComparison.Ordinal)) changes.Add(new { Field = "Sidebar module", From = existing.Module ?? "—", To = module });
            existing.Department = department;
            if (module != null) existing.Module = module;
            if (changes.Count > 0) await RecordRoleLink(hospitalId, lower, changes);
            await _db.SaveChangesAsync();
            return await GetLists();
        }
        var item = new HospitalListItem { Id = Guid.NewGuid(), HospitalId = hospitalId, Kind = kind, Name = name, Department = department, Module = module };
        item.SortOrder = (await _db.HospitalListItems.Where(i => i.HospitalId == hospitalId).Select(i => (int?)i.SortOrder).MaxAsync() ?? 0) + 1;
        _db.HospitalListItems.Add(item);
        if (kind == "JobRole")
            await RecordRoleLink(hospitalId, lower, new List<object> { new { Field = "Department", From = "—", To = department } });
        else
            _audit.Record(kind == "Department" ? "department.created" : "category.created", nameof(HospitalListItem), item.Id.ToString(), new { by = _user.Username, changes = new[] { new { Field = "Name", From = "—", To = name } } });
        await _db.SaveChangesAsync();
        return await GetLists();
    }

    private async Task RecordRoleLink(Guid hospitalId, string lowerName, List<object> changes)
    {
        var role = await _db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.HospitalId == hospitalId && !r.IsDeleted && r.Name.ToLower() == lowerName);
        if (role != null) _audit.Record("role.department_set", nameof(Role), role.Id.ToString(), new { by = _user.Username, changes });
    }

    public async Task<HospitalListsDto> SetDepartmentModules(string department, SetDepartmentModulesRequest r)
    {
        var hospitalId = HospitalId;
        var item = await _db.HospitalListItems.FirstOrDefaultAsync(i => i.HospitalId == hospitalId && i.Kind == "Department" && i.Name == department)
            ?? throw AppException.Http(404, new { message = "Department not found." });
        var modules = (r.Modules ?? new List<string>()).Distinct().ToList();
        if (modules.Count == 0 || modules.Any(m => !Modules.Contains(m)))
            throw AppException.Http(400, new { message = "Select a department and at least one sidebar module." });
        item.Modules = Modules.Where(modules.Contains).ToList();
        await _db.SaveChangesAsync();
        return await GetLists();
    }

    private static readonly Regex AadhaarRx = new("^[0-9]{12}$");
    private static readonly Regex PanRx = new("^[A-Z]{5}[0-9]{4}[A-Z]$");
    private static readonly Regex IfscRx = new("^[A-Z]{4}0[A-Z0-9]{6}$");
    private static readonly Regex AccountRx = new("^[0-9]{9,18}$");

    private static AppException Bad(string message) => AppException.Http(400, new { message });

    private static string Mask(string? v) => string.IsNullOrEmpty(v) ? "" : v.Length <= 4 ? v : new string('\u2022', v.Length - 4) + v[^4..];

    private static void SetShare(string label, bool percent, decimal? requested, decimal? current, Action<decimal?> set, List<object> changes)
    {
        if (requested.HasValue && (requested < 0 || (percent && requested > 100) || requested != Math.Round(requested.Value, 2)))
            throw Bad(percent ? $"{label} must be between 0 and 100 with up to two decimals." : $"{label} must be 0 or more with up to two decimals.");
        if (requested == current) return;
        changes.Add(new { Field = label, From = current?.ToString("0.##") ?? "\u2014", To = requested?.ToString("0.##") ?? "\u2014" });
        set(requested);
    }

    private static string[] CheckFiles(string[]? requested, string[] stored, Guid hospitalId, string what)
    {
        if (requested == null) return stored;
        if (requested.Length > 20 || requested.Any(k => string.IsNullOrWhiteSpace(k) || k.Contains("..") || !k.StartsWith($"h_{hospitalId}/", StringComparison.Ordinal)))
            throw Bad($"{what} files must be this hospital's uploaded files (maximum 20).");
        var allowed = new[] { ".pdf", ".png", ".jpg", ".jpeg", ".webp", ".gif" };
        if (requested.Any(k => !stored.Contains(k) && !allowed.Contains(System.IO.Path.GetExtension(k).ToLowerInvariant())))
            throw Bad($"{what} files must be PDF or image files.");
        return requested;
    }

    private List<object> ApplyReferral(ReferralDoctor d, SaveReferralDoctorRequest r, bool isNew)
    {
        var changes = new List<object>();
        void Diff(string field, string? from, string? to) { if (!string.Equals(from ?? "", to ?? "", StringComparison.Ordinal)) changes.Add(new { Field = field, From = string.IsNullOrEmpty(from) ? "\u2014" : from, To = string.IsNullOrEmpty(to) ? "\u2014" : to }); }

        var name = (r.Name ?? "").Trim();
        var phone = (r.Phone ?? "").Trim();
        if (name.Length == 0 || name.Length > 150) throw Bad("Enter the referral doctor's registration name.");
        if (phone.Length > 0 && !Regex.IsMatch(phone, "^[6-9][0-9]{9}$")) throw Bad("Enter a valid 10-digit phone number or leave it blank.");
        var notes = (r.Notes ?? "").Trim();
        if (notes.Length > 500) notes = notes[..500];

        var aadhaar = (r.AadhaarNumber ?? "").Replace(" ", "").Trim();
        var pan = (r.PanNumber ?? "").Trim().ToUpperInvariant();
        var bankName = (r.BankName ?? "").Trim();
        var account = (r.BankAccountNumber ?? "").Replace(" ", "").Trim();
        var ifsc = (r.BankIfsc ?? "").Trim().ToUpperInvariant();
        if (!AadhaarRx.IsMatch(aadhaar)) throw Bad("Aadhaar number is required: 12 digits.");
        if (!PanRx.IsMatch(pan)) throw Bad("PAN card number is required: format ABCDE1234F.");
        if (bankName.Length < 2 || bankName.Length > 100) throw Bad("Bank name is required.");
        if (!AccountRx.IsMatch(account)) throw Bad("Bank account number is required: 9 to 18 digits.");
        if (!IfscRx.IsMatch(ifsc)) throw Bad("IFSC code is required: 4 letters, then 0, then 6 letters or digits.");

        Diff("Name", d.Name, name);
        Diff("Phone", d.Phone, phone);
        Diff("Description", d.Notes, notes);
        Diff("Aadhaar number", Mask(d.AadhaarNumber), Mask(aadhaar));
        Diff("PAN number", Mask(d.PanNumber), Mask(pan));
        Diff("Bank name", d.BankName, bankName);
        Diff("Bank account number", Mask(d.BankAccountNumber), Mask(account));
        Diff("IFSC code", d.BankIfsc, ifsc);
        var active = isNew || (r.IsActive ?? d.IsActive);
        if (!isNew) Diff("Status", d.IsActive ? "Active" : "Inactive", active ? "Active" : "Inactive");
        d.Name = name; d.Phone = phone; d.Notes = notes; d.IsActive = active;
        d.AadhaarNumber = aadhaar; d.PanNumber = pan; d.BankName = bankName; d.BankAccountNumber = account; d.BankIfsc = ifsc;
        if (isNew) { d.Kind = "Amount"; d.Value = 0; }

        var certificates = CheckFiles(r.CertificateFileKeys, d.CertificateFileKeys, d.HospitalId, "Certificate");
        var bankFiles = CheckFiles(r.BankDetailFileKeys, d.BankDetailFileKeys, d.HospitalId, "Bank detail");
        Diff("Certificate files", d.CertificateFileKeys.Length.ToString(), certificates.Length.ToString());
        Diff("Bank detail files", d.BankDetailFileKeys.Length.ToString(), bankFiles.Length.ToString());
        d.CertificateFileKeys = certificates; d.BankDetailFileKeys = bankFiles;

        SetShare("OP consultation share (%)", true, r.OpConsultationSharePercentage, d.OpConsultationSharePercentage, v => d.OpConsultationSharePercentage = v, changes);
        SetShare("OP consultation amount", false, r.OpConsultationAmount, d.OpConsultationAmount, v => d.OpConsultationAmount = v, changes);
        SetShare("OP hospital share (%)", true, r.OpHospitalSharePercentage, d.OpHospitalSharePercentage, v => d.OpHospitalSharePercentage = v, changes);
        SetShare("OP hospital amount", false, r.OpHospitalAmount, d.OpHospitalAmount, v => d.OpHospitalAmount = v, changes);
        SetShare("IP consultation share (%)", true, r.IpConsultationSharePercentage, d.IpConsultationSharePercentage, v => d.IpConsultationSharePercentage = v, changes);
        SetShare("IP consultation amount", false, r.IpConsultationAmount, d.IpConsultationAmount, v => d.IpConsultationAmount = v, changes);
        SetShare("IP hospital share (%)", true, r.IpHospitalSharePercentage, d.IpHospitalSharePercentage, v => d.IpHospitalSharePercentage = v, changes);
        SetShare("IP hospital amount", false, r.IpHospitalAmount, d.IpHospitalAmount, v => d.IpHospitalAmount = v, changes);
        SetShare("OP services share (%)", true, r.OpServicesSharePercentage, d.OpServicesSharePercentage, v => d.OpServicesSharePercentage = v, changes);
        SetShare("IP services share (%)", true, r.IpServicesSharePercentage, d.IpServicesSharePercentage, v => d.IpServicesSharePercentage = v, changes);
        SetShare("OP radiology share (%)", true, r.OpRadiologySharePercentage, d.OpRadiologySharePercentage, v => d.OpRadiologySharePercentage = v, changes);
        SetShare("IP radiology share (%)", true, r.IpRadiologySharePercentage, d.IpRadiologySharePercentage, v => d.IpRadiologySharePercentage = v, changes);
        SetShare("OP laboratory share (%)", true, r.OpLaboratorySharePercentage, d.OpLaboratorySharePercentage, v => d.OpLaboratorySharePercentage = v, changes);
        SetShare("IP laboratory share (%)", true, r.IpLaboratorySharePercentage, d.IpLaboratorySharePercentage, v => d.IpLaboratorySharePercentage = v, changes);
        SetShare("OP pharmacy share (%)", true, r.OpPharmacySharePercentage, d.OpPharmacySharePercentage, v => d.OpPharmacySharePercentage = v, changes);
        SetShare("IP pharmacy share (%)", true, r.IpPharmacySharePercentage, d.IpPharmacySharePercentage, v => d.IpPharmacySharePercentage = v, changes);
        return changes;
    }

    public async Task<HospitalListsDto> AddReferral(SaveReferralDoctorRequest r)
    {
        var doctor = new ReferralDoctor { Id = Guid.NewGuid(), HospitalId = HospitalId, Notes = "", Phone = "", Name = "" };
        var changes = ApplyReferral(doctor, r, true);
        _db.ReferralDoctors.Add(doctor);
        _audit.Record("referral.created", nameof(ReferralDoctor), doctor.Id.ToString(), new { by = _user.Username, changes });
        await _db.SaveChangesAsync();
        return await GetLists();
    }

    public async Task<ReferralDoctorDto> GetReferral(Guid id)
    {
        var hospitalId = HospitalId;
        var doctor = await _db.ReferralDoctors.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id && d.HospitalId == hospitalId) ?? throw AppException.Http(404, new { message = "Referral doctor not found." });
        return ToDto(doctor);
    }

    public async Task<ReferralDoctorDto> UpdateReferral(Guid id, SaveReferralDoctorRequest r)
    {
        var hospitalId = HospitalId;
        var doctor = await _db.ReferralDoctors.FirstOrDefaultAsync(d => d.Id == id && d.HospitalId == hospitalId) ?? throw AppException.Http(404, new { message = "Referral doctor not found." });
        var changes = ApplyReferral(doctor, r, false);
        if (changes.Count > 0) _audit.Record("referral.updated", nameof(ReferralDoctor), doctor.Id.ToString(), new { by = _user.Username, changes });
        await _db.SaveChangesAsync();
        return ToDto(doctor);
    }

    private static (int page, int size) PageOf(SettingsPageQuery q) => (Math.Max(1, q.Page), Math.Clamp(q.PageSize, 1, 100));

    public async Task<RolePageDto> GetRolePage(SettingsPageQuery q)
    {
        var hospitalId = HospitalId;
        var (page, size) = PageOf(q);
        var items = await _db.HospitalListItems.AsNoTracking().Where(i => i.HospitalId == hospitalId && (i.Kind == "JobRole" || i.Kind == "Department")).ToListAsync();
        var jobRoles = items.Where(i => i.Kind == "JobRole").GroupBy(i => i.Name.ToLower()).ToDictionary(g => g.Key, g => g.First());
        var all = _db.Roles.AsNoTracking().Where(r => r.HospitalId == hospitalId && !r.IsDeleted);

        var query = all;
        var search = (q.Search ?? "").Trim().ToLower();
        if (search.Length > 0)
        {
            var byDept = jobRoles.Values.Where(i => (i.Department ?? "").ToLower().Contains(search)).Select(i => i.Name.ToLower()).ToList();
            query = query.Where(r => r.Name.ToLower().Contains(search) || (r.Description ?? "").ToLower().Contains(search) || byDept.Contains(r.Name.ToLower()));
        }
        if (!string.IsNullOrWhiteSpace(q.Department))
        {
            if (q.Department.Trim().ToLower() == "none")
            {
                var assigned = jobRoles.Values.Where(i => !string.IsNullOrEmpty(i.Department)).Select(i => i.Name.ToLower()).ToList();
                query = query.Where(r => !assigned.Contains(r.Name.ToLower()));
            }
            else
            {
                var dept = q.Department.Trim();
                var names = jobRoles.Values.Where(i => i.Department == dept).Select(i => i.Name.ToLower()).ToList();
                query = query.Where(r => names.Contains(r.Name.ToLower()));
            }
        }
        if (q.Status is "Active" or "Inactive") { var on = q.Status == "Active"; query = query.Where(r => r.IsActive == on); }

        var desc = string.Equals(q.SortOrder, "desc", StringComparison.OrdinalIgnoreCase);
        query = (q.SortBy ?? "name").ToLower() switch
        {
            "status" => desc ? query.OrderByDescending(r => r.IsActive).ThenBy(r => r.Name) : query.OrderBy(r => r.IsActive).ThenBy(r => r.Name),
            "users" => desc ? query.OrderByDescending(r => r.Users.Count).ThenBy(r => r.Name) : query.OrderBy(r => r.Users.Count).ThenBy(r => r.Name),
            "permissions" => desc ? query.OrderByDescending(r => r.Permissions.Count).ThenBy(r => r.Name) : query.OrderBy(r => r.Permissions.Count).ThenBy(r => r.Name),
            _ => desc ? query.OrderByDescending(r => r.Name) : query.OrderBy(r => r.Name),
        };

        var totalAll = await all.CountAsync();
        var activeCount = await all.CountAsync(r => r.IsActive);
        var assignments = await all.SumAsync(r => r.Users.Count(u => u.HospitalId == hospitalId));
        var totalCount = await query.CountAsync();
        var rows = await query.Skip((page - 1) * size).Take(size).Select(r => new RoleRowDto
        {
            Id = r.Id, Name = r.Name, Description = r.Description, IsActive = r.IsActive, IsSystem = r.IsSystem, Version = r.RowVersion,
            UserCount = r.Users.Count(u => u.HospitalId == hospitalId),
            Permissions = r.Permissions.Where(p => p.Permission.IsActive).Select(p => p.Permission.Code).OrderBy(c => c).ToList(),
        }).ToListAsync();
        foreach (var row in rows)
        {
            row.PermissionCount = row.Permissions.Count;
            if (jobRoles.TryGetValue(row.Name.ToLower(), out var link)) { row.Department = link.Department; row.Module = link.Module; }
        }
        return new RolePageDto
        {
            Items = rows, TotalCount = totalCount, TotalAll = totalAll, ActiveCount = activeCount, InactiveCount = totalAll - activeCount,
            DepartmentCount = items.Count(i => i.Kind == "Department"), UsersAssigned = assignments, Page = page, PageSize = size,
        };
    }

    public async Task<ReferralPageDto> GetReferralPage(SettingsPageQuery q)
    {
        var hospitalId = HospitalId;
        var (page, size) = PageOf(q);
        var all = _db.ReferralDoctors.AsNoTracking().Where(d => d.HospitalId == hospitalId);
        var query = all;
        var search = (q.Search ?? "").Trim().ToLower();
        if (search.Length > 0) query = query.Where(d => d.Name.ToLower().Contains(search) || d.Phone.Contains(search) || d.Notes.ToLower().Contains(search));
        if (q.Kind is "Amount" or "Percentage") query = query.Where(d => d.Kind == q.Kind);
        if (q.Status is "Active" or "Inactive") { var on = q.Status == "Active"; query = query.Where(d => d.IsActive == on); }
        var desc = string.Equals(q.SortOrder, "desc", StringComparison.OrdinalIgnoreCase);
        query = (q.SortBy ?? "created").ToLower() switch
        {
            "name" => desc ? query.OrderByDescending(d => d.Name) : query.OrderBy(d => d.Name),
            "value" => desc ? query.OrderByDescending(d => d.Value).ThenBy(d => d.Name) : query.OrderBy(d => d.Value).ThenBy(d => d.Name),
            "kind" => desc ? query.OrderByDescending(d => d.Kind).ThenBy(d => d.Name) : query.OrderBy(d => d.Kind).ThenBy(d => d.Name),
            "status" => desc ? query.OrderByDescending(d => d.IsActive).ThenBy(d => d.Name) : query.OrderBy(d => d.IsActive).ThenBy(d => d.Name),
            _ => desc ? query.OrderBy(d => d.CreatedAtUtc) : query.OrderByDescending(d => d.CreatedAtUtc),
        };
        var counts = await all.GroupBy(d => new { d.IsActive, d.Kind }).Select(g => new { g.Key.IsActive, g.Key.Kind, N = g.Count() }).ToListAsync();
        var totalCount = await query.CountAsync();
        var rows = await query.Skip((page - 1) * size).Take(size).ToListAsync();
        return new ReferralPageDto
        {
            Items = rows.Select(ToDto).ToList(), TotalCount = totalCount, TotalAll = counts.Sum(c => c.N),
            ActiveCount = counts.Where(c => c.IsActive).Sum(c => c.N), InactiveCount = counts.Where(c => !c.IsActive).Sum(c => c.N),
            PercentageCount = counts.Where(c => c.Kind == "Percentage").Sum(c => c.N), AmountCount = counts.Where(c => c.Kind == "Amount").Sum(c => c.N),
            Page = page, PageSize = size,
        };
    }

    private sealed record Change(string? Field, string? From, string? To);

    public async Task<PatientHistoryDto> GetHistory(string kind, Guid id)
    {
        var hospitalId = HospitalId;
        string entityType; DateTime created;
        switch (kind)
        {
            case "role":
                entityType = nameof(Role);
                created = (await _db.Roles.AsNoTracking().Where(x => x.Id == id && x.HospitalId == hospitalId).Select(x => (DateTime?)x.CreatedAtUtc).FirstOrDefaultAsync()) ?? throw AppException.Http(404, new { message = "Role not found." });
                break;
            case "referral":
                entityType = nameof(ReferralDoctor);
                created = (await _db.ReferralDoctors.AsNoTracking().Where(x => x.Id == id && x.HospitalId == hospitalId).Select(x => (DateTime?)x.CreatedAtUtc).FirstOrDefaultAsync()) ?? throw AppException.Http(404, new { message = "Referral doctor not found." });
                break;
            case "authority":
                entityType = nameof(DiscountAuthority);
                created = (await _db.DiscountAuthorities.AsNoTracking().Where(x => x.Id == id && x.HospitalId == hospitalId).Select(x => (DateTime?)x.CreatedAtUtc).FirstOrDefaultAsync()) ?? throw AppException.Http(404, new { message = "Authority not found." });
                break;
            case "hospital":
                if (id != hospitalId) throw AppException.Http(404, new { message = "Hospital not found." });
                entityType = nameof(Hospital);
                created = (await _db.Hospitals.AsNoTracking().Where(x => x.Id == id).Select(x => x.CreatedAtUtc).FirstOrDefaultAsync());
                break;
            default: throw AppException.Http(404, new { message = "Unknown record type." });
        }
        var key = id.ToString();
        var events = await _db.AuditEvents.AsNoTracking().Where(e => e.HospitalId == hospitalId && e.EntityType == entityType && e.EntityId == key)
            .OrderByDescending(e => e.OccurredAtUtc).Take(300).ToListAsync();
        var userIds = events.Where(e => e.ActorUserId != null).Select(e => e.ActorUserId!.Value).Distinct().ToList();
        var names = await _db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, Name = string.IsNullOrEmpty(u.FullName) ? u.Username : u.FullName + " (" + u.Username + ")" }).ToDictionaryAsync(u => u.Id, u => u.Name);
        string NameOf(Guid? uid, string? fallback) => uid != null && names.TryGetValue(uid.Value, out var n) ? n : (string.IsNullOrWhiteSpace(fallback) ? "System" : fallback!);

        var entries = events.Select(e =>
        {
            var changes = new List<PatientFieldChangeDto>();
            string? actorName = null;
            if (!string.IsNullOrEmpty(e.DetailsJson))
            {
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(e.DetailsJson);
                    var root = doc.RootElement;
                    if (root.ValueKind == System.Text.Json.JsonValueKind.Object)
                    {
                        foreach (var p in root.EnumerateObject())
                        {
                            var n = p.Name.ToLowerInvariant();
                            if (n == "by") actorName = p.Value.ToString();
                            else if (n == "changes" && p.Value.ValueKind == System.Text.Json.JsonValueKind.Array)
                                foreach (var c in p.Value.EnumerateArray())
                                    changes.Add(new PatientFieldChangeDto { Field = Prop(c, "field"), From = Prop(c, "from"), To = Prop(c, "to") });
                            else if (n == "before" && root.TryGetProperty(p.Name == "Before" ? "After" : "after", out var after) && after.ValueKind == System.Text.Json.JsonValueKind.Object && p.Value.ValueKind == System.Text.Json.JsonValueKind.Object)
                            {
                                foreach (var a in after.EnumerateObject())
                                {
                                    var from = p.Value.TryGetProperty(a.Name, out var b) ? Show(b) : "—";
                                    var to = Show(a.Value);
                                    if (from != to) changes.Add(new PatientFieldChangeDto { Field = Humanize(a.Name), From = from, To = to });
                                }
                            }
                            else if (n is not ("before" or "after")) changes.Add(new PatientFieldChangeDto { Field = Humanize(p.Name), From = "—", To = Show(p.Value) });
                        }
                    }
                }
                catch (System.Text.Json.JsonException) { }
            }
            var label = e.Action.EndsWith(".created") ? "Created" : e.Action.EndsWith(".updated") ? "Updated" : e.Action == "role.department_set" ? "Department changed" : e.Action.EndsWith(".deleted") ? "Retired" : Humanize(e.Action.Split('.').Last());
            return new PatientHistoryEntryDto { AtUtc = e.OccurredAtUtc, By = NameOf(e.ActorUserId, actorName), Action = label, Changes = changes };
        }).ToList();
        var first = events.LastOrDefault();
        return new PatientHistoryDto { RegisteredAtUtc = created, RegisteredBy = first == null ? "System" : NameOf(first.ActorUserId, null), Entries = entries };

        static string Prop(System.Text.Json.JsonElement el, string name)
        {
            foreach (var p in el.EnumerateObject()) if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p.Value.ToString();
            return "";
        }
        static string Show(System.Text.Json.JsonElement v) => v.ValueKind switch
        {
            System.Text.Json.JsonValueKind.Array => v.GetArrayLength() + " item(s)",
            System.Text.Json.JsonValueKind.Object => "…",
            System.Text.Json.JsonValueKind.Null => "—",
            _ => v.ToString(),
        };
        static string Humanize(string s)
        {
            var spaced = Regex.Replace(s.Replace('_', ' '), "(?<=[a-z])(?=[A-Z])", " ").Trim();
            return spaced.Length == 0 ? s : char.ToUpper(spaced[0]) + spaced[1..].ToLower();
        }
    }

    public async Task<HospitalProfileDto> GetProfile()
    {
        var hospitalId = HospitalId;
        var h = await _db.Hospitals.FirstOrDefaultAsync(x => x.Id == hospitalId) ?? throw AppException.Http(404, new { message = "Hospital not found." });
        return ToDto(h);
    }

    public async Task<HospitalProfileDto> UpdateProfile(UpdateHospitalProfileRequest r)
    {
        var hospitalId = HospitalId;
        var h = await _db.Hospitals.FirstOrDefaultAsync(x => x.Id == hospitalId) ?? throw AppException.Http(404, new { message = "Hospital not found." });
        string Req(string? v, string label, int max)
        {
            var t = (v ?? "").Trim();
            if (t.Length == 0 || t.Length > max) throw AppException.Http(400, new { message = $"Enter the {label} (up to {max} characters)." });
            return t;
        }
        string? Opt(string? v, int max)
        {
            var t = (v ?? "").Trim();
            if (t.Length > max) throw AppException.Http(400, new { message = $"A value is longer than {max} characters." });
            return t.Length == 0 ? null : t;
        }
        var name = Req(r.Name, "hospital name", 200);
        var phone = Req(r.ContactPhone, "contact phone", 15);
        if (!Regex.IsMatch(phone, "^[0-9+ -]{8,15}$")) throw AppException.Http(400, new { message = "Enter a valid contact phone number." });
        var email = Req(r.ContactEmail, "contact email", 150);
        if (!MailAddress.TryCreate(email, out _)) throw AppException.Http(400, new { message = "Enter a valid contact email." });
        var gstin = Opt(r.Gstin, 15)?.ToUpperInvariant();
        if (gstin != null && !Regex.IsMatch(gstin, "^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$"))
            throw AppException.Http(400, new { message = "Enter a valid 15-character GSTIN." });
        var postal = Req(r.PostalCode, "PIN code", 10);
        if (!Regex.IsMatch(postal, "^[1-9][0-9]{5}$")) throw AppException.Http(400, new { message = "Enter a valid 6-digit PIN code." });

        var before = ToDto(h);
        h.Name = name;
        h.LegalName = Opt(r.LegalName, 200);
        h.RegistrationNumber = Opt(r.RegistrationNumber, 100);
        h.Gstin = gstin ?? h.Gstin;
        h.ContactPhone = phone;
        h.ContactEmail = email;
        h.EmergencyHelpline = Opt(r.EmergencyHelpline, 15);
        h.AddressLine1 = Req(r.AddressLine1, "address", 200);
        h.AddressLine2 = Opt(r.AddressLine2, 200);
        h.City = Req(r.City, "city", 100);
        h.State = Req(r.State, "state", 100);
        h.PostalCode = postal;
        var logo = Opt(r.LogoUrl, 4_000_000);
        if (logo != null && !logo.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase)
            && (!logo.StartsWith($"h_{hospitalId}/", StringComparison.Ordinal) || logo.Contains("..")))
            throw AppException.Http(400, new { message = "The logo must be an image uploaded for this hospital." });
        h.LogoUrl = logo;
        var after = ToDto(h);
        var changes = new List<object>();
        foreach (var prop in typeof(HospitalProfileDto).GetProperties())
        {
            if (prop.Name is "Id" or "Code") continue;
            var from = prop.GetValue(before)?.ToString() ?? ""; var to = prop.GetValue(after)?.ToString() ?? "";
            if (from == to) continue;
            var field = Regex.Replace(prop.Name, "(?<=[a-z])(?=[A-Z0-9])", " ");
            field = char.ToUpper(field[0]) + field[1..].ToLower();
            changes.Add(prop.Name == "LogoUrl" ? new { Field = "Logo", From = from.Length == 0 ? "—" : "Previous logo", To = to.Length == 0 ? "Removed" : "New logo" }
                : new { Field = field, From = from.Length == 0 ? "—" : from, To = to.Length == 0 ? "—" : to });
        }
        if (changes.Count > 0) _audit.Record("hospital.updated", nameof(Hospital), h.Id.ToString(), new { by = _user.Username, changes });
        await _db.SaveChangesAsync();
        return ToDto(h);
    }

    private static ReferralDoctorDto ToDto(ReferralDoctor r) => new()
    {
        Id = r.Id, Name = r.Name, Phone = r.Phone, Kind = r.Kind, Value = r.Value, Notes = r.Notes, IsActive = r.IsActive, OpConsultationSharePercentage = r.OpConsultationSharePercentage, OpConsultationAmount = r.OpConsultationAmount, OpHospitalSharePercentage = r.OpHospitalSharePercentage, OpHospitalAmount = r.OpHospitalAmount, IpConsultationSharePercentage = r.IpConsultationSharePercentage, IpConsultationAmount = r.IpConsultationAmount, IpHospitalSharePercentage = r.IpHospitalSharePercentage, IpHospitalAmount = r.IpHospitalAmount, OpServicesSharePercentage = r.OpServicesSharePercentage, IpServicesSharePercentage = r.IpServicesSharePercentage, OpRadiologySharePercentage = r.OpRadiologySharePercentage, IpRadiologySharePercentage = r.IpRadiologySharePercentage, OpLaboratorySharePercentage = r.OpLaboratorySharePercentage, IpLaboratorySharePercentage = r.IpLaboratorySharePercentage, OpPharmacySharePercentage = r.OpPharmacySharePercentage, IpPharmacySharePercentage = r.IpPharmacySharePercentage,
        AadhaarNumber = r.AadhaarNumber, PanNumber = r.PanNumber, BankName = r.BankName, BankAccountNumber = r.BankAccountNumber, BankIfsc = r.BankIfsc,
        CertificateFileKeys = r.CertificateFileKeys, BankDetailFileKeys = r.BankDetailFileKeys,
    };

    private static HospitalProfileDto ToDto(Hospital h) => new()
    {
        Id = h.Id, Code = h.Code, Name = h.Name, LegalName = h.LegalName, RegistrationNumber = h.RegistrationNumber, Gstin = h.Gstin,
        ContactEmail = h.ContactEmail, ContactPhone = h.ContactPhone, EmergencyHelpline = h.EmergencyHelpline, AddressLine1 = h.AddressLine1,
        AddressLine2 = h.AddressLine2, City = h.City, State = h.State, PostalCode = h.PostalCode, LogoUrl = h.LogoUrl,
    };
}
