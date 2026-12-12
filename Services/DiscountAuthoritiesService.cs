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

public class DiscountAuthoritiesService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;
    private readonly IAuditLog _audit;

    public DiscountAuthoritiesService(IAppDbContext db, ICurrentUserService user, IAuditLog audit)
    {
        _db = db;
        _user = user;
        _audit = audit;
    }

    private Guid HospitalId => _user.HospitalId ?? throw AppException.Http(403, new { message = "A hospital account is required." });

    private static DiscountAuthorityDto ToDto(DiscountAuthority a) => new()
    {
        Id = a.Id, Name = a.Name, Email = a.Email, Percentage = a.Percentage, Description = a.Description, IsActive = a.IsActive,
    };

    public async Task<List<DiscountAuthorityDto>> GetAll()
    {
        var hospitalId = HospitalId;
        return (await _db.DiscountAuthorities.AsNoTracking().Where(a => a.HospitalId == hospitalId).OrderBy(a => a.Name).ToListAsync()).Select(ToDto).ToList();
    }

    public async Task<DiscountAuthorityPageDto> GetPage(SettingsPageQuery q)
    {
        var hospitalId = HospitalId;
        var page = Math.Max(1, q.Page); var size = Math.Clamp(q.PageSize, 1, 100);
        var all = _db.DiscountAuthorities.AsNoTracking().Where(a => a.HospitalId == hospitalId);
        var query = all;
        var search = (q.Search ?? "").Trim().ToLower();
        if (search.Length > 0) query = query.Where(a => a.Name.ToLower().Contains(search) || (a.Email ?? "").ToLower().Contains(search) || (a.Description ?? "").ToLower().Contains(search));
        if (q.Status is "Active" or "Inactive") { var on = q.Status == "Active"; query = query.Where(a => a.IsActive == on); }
        var desc = string.Equals(q.SortOrder, "desc", StringComparison.OrdinalIgnoreCase);
        query = (q.SortBy ?? "name").ToLower() switch
        {
            "percentage" => desc ? query.OrderByDescending(a => a.Percentage).ThenBy(a => a.Name) : query.OrderBy(a => a.Percentage).ThenBy(a => a.Name),
            "status" => desc ? query.OrderByDescending(a => a.IsActive).ThenBy(a => a.Name) : query.OrderBy(a => a.IsActive).ThenBy(a => a.Name),
            "email" => desc ? query.OrderByDescending(a => a.Email) : query.OrderBy(a => a.Email),
            _ => desc ? query.OrderByDescending(a => a.Name) : query.OrderBy(a => a.Name),
        };
        var totalAll = await all.CountAsync();
        var active = await all.CountAsync(a => a.IsActive);
        var highest = totalAll == 0 ? 0 : await all.Where(a => a.IsActive).Select(a => (decimal?)a.Percentage).MaxAsync() ?? 0;
        var totalCount = await query.CountAsync();
        var rows = await query.Skip((page - 1) * size).Take(size).ToListAsync();
        return new DiscountAuthorityPageDto { Items = rows.Select(ToDto).ToList(), TotalCount = totalCount, TotalAll = totalAll, ActiveCount = active, InactiveCount = totalAll - active, HighestPercentage = highest, Page = page, PageSize = size };
    }

    public async Task<DiscountAuthorityDto> Save(Guid? id, SaveDiscountAuthorityRequest r)
    {
        var hospitalId = HospitalId;
        var name = (r.Name ?? "").Trim();
        var email = string.IsNullOrWhiteSpace(r.Email) ? null : r.Email.Trim();
        if (name.Length < 2 || name.Length > 120)
            throw AppException.Http(400, new { message = "Enter the authority's name (2 to 120 characters)." });
        if (email != null && (email.Length > 200 || !System.Text.RegularExpressions.Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$")))
            throw AppException.Http(400, new { message = "Enter a valid email address or leave it blank." });
        if (r.Percentage < 0 || r.Percentage > 100 || r.Percentage != Math.Round(r.Percentage, 2))
            throw AppException.Http(400, new { message = "Percentage must be between 0 and 100, with up to two decimals." });
        var lower = name.ToLower();
        if (await _db.DiscountAuthorities.AnyAsync(a => a.HospitalId == hospitalId && a.Id != (id ?? Guid.Empty) && a.Name.ToLower() == lower))
            throw AppException.Http(409, new { message = "An authority with this name already exists." });

        DiscountAuthority authority;
        if (id.HasValue)
        {
            authority = await _db.DiscountAuthorities.FirstOrDefaultAsync(a => a.Id == id.Value && a.HospitalId == hospitalId)
                ?? throw AppException.Http(404, new { message = "Authority not found." });
        }
        else
        {
            authority = new DiscountAuthority { Id = Guid.NewGuid(), HospitalId = hospitalId };
            _db.DiscountAuthorities.Add(authority);
        }
        var changes = new List<object>();
        void Diff(string field, string? from, string? to) { if (!string.Equals(from ?? "", to ?? "", StringComparison.Ordinal)) changes.Add(new { Field = field, From = string.IsNullOrEmpty(from) ? "—" : from, To = string.IsNullOrEmpty(to) ? "—" : to }); }
        var newDescription = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        Diff("Name", id.HasValue ? authority.Name : null, name);
        Diff("Email", authority.Email, email);
        Diff("Percentage", id.HasValue ? authority.Percentage.ToString("0.##") : null, r.Percentage.ToString("0.##"));
        Diff("Description", authority.Description, newDescription);
        Diff("Status", id.HasValue ? (authority.IsActive ? "Active" : "Inactive") : null, r.IsActive ? "Active" : "Inactive");
        authority.Name = name;
        authority.Email = email;
        authority.Percentage = r.Percentage;
        authority.Description = string.IsNullOrWhiteSpace(r.Description) ? null : r.Description.Trim();
        authority.IsActive = r.IsActive;
        _audit.Record(id.HasValue ? "discount_authority.updated" : "discount_authority.created", nameof(DiscountAuthority), authority.Id.ToString(),
            new { by = _user.Username, changes });
        await _db.SaveChangesAsync();
        return ToDto(authority);
    }
}
