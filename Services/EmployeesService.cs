using HMS.Application.Common.Interfaces;
using HMS.Application.Common;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System;

namespace HMS.Application.Services;

public class EmployeesService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly IPasswordService _passwordService;
    private readonly AccessAdministratorGuard _accessGuard;
    private readonly IAuditLog _audit;
    private readonly IAccessChangeNotifier _accessChanged;
    private readonly INumberSequence _numbers;
    private readonly IEmailService _email;

    public EmployeesService(IAppDbContext context, ICurrentUserService currentUserService, IPasswordService passwordService, AccessAdministratorGuard accessGuard, IAuditLog audit, IAccessChangeNotifier accessChanged, INumberSequence numbers, IEmailService email)
    {
        _email = email;
        _context = context;
        _currentUserService = currentUserService;
        _passwordService = passwordService;
        _accessGuard = accessGuard;
        _audit = audit;
        _accessChanged = accessChanged;
        _numbers = numbers;
    }

    private static readonly System.Linq.Expressions.Expression<Func<Employee, EmployeeDto>> ToListDto = e => new EmployeeDto
    {
        Id = e.Id,
        HospitalId = e.HospitalId,
        EmployeeCode = e.EmployeeCode,
        FirstName = e.FirstName,
        LastName = e.LastName,
        Gender = e.Gender,
        Dob = e.Dob,
        Department = e.Department,
        Designation = e.Designation,
        JoiningDate = e.JoiningDate,
        Salary = e.Salary,
        Phone = e.Phone,
        Email = e.Email,
        NationalId = e.NationalId,
        PanNumber = e.PanNumber,
        BankName = e.BankName,
        BankAccountNumber = e.BankAccountNumber,
        BankIfsc = e.BankIfsc,
        LicenceFileKeys = e.LicenceFileKeys,
        BankDetailFileKeys = e.BankDetailFileKeys,
        ShiftStart = e.ShiftStart,
        ShiftEnd = e.ShiftEnd,
        IsActive = e.IsActive,
        CreatedAtUtc = e.CreatedAtUtc,
        UserId = e.UserId,
        SystemUsername = e.User != null ? e.User.Username : null,
        MustChangePassword = e.User != null && e.User.MustChangePassword,
        Roles = e.User != null ? e.User.Roles.Where(r => !r.Role.IsDeleted).Select(r => r.Role.Name).OrderBy(n => n).ToList() : new List<string>()
    };

    public async Task<List<EmployeeDto>> GetEmployees()
    {
        return await _context.Employees
            .OrderByDescending(e => e.CreatedAtUtc).ThenByDescending(e => e.EmployeeCode)
            .Select(ToListDto)
            .ToListAsync();
    }

    public async Task<EmployeePageDto> GetEmployeePage(EmployeeListQuery q)
    {
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var all = _context.Employees.AsQueryable();
        var scoped = all;
        var term = q.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term))
            scoped = scoped.Where(e => (e.FirstName + " " + e.LastName).ToLower().Contains(term) || e.EmployeeCode.ToLower().Contains(term)
                || e.Phone.Contains(term) || (e.Email != null && e.Email.ToLower().Contains(term)) || e.Designation.ToLower().Contains(term));
        if (!string.IsNullOrWhiteSpace(q.Department)) { var dep = q.Department.Trim(); scoped = scoped.Where(e => e.Department == dep); }
        if (q.From.HasValue) scoped = scoped.Where(e => e.JoiningDate >= q.From.Value);
        if (q.To.HasValue) scoped = scoped.Where(e => e.JoiningDate <= q.To.Value);

        var active = await scoped.CountAsync(e => e.IsActive);
        var periodCount = await scoped.CountAsync();
        var statusCounts = new Dictionary<string, int> { ["Active"] = active, ["Inactive"] = periodCount - active };

        var filtered = scoped;
        if (string.Equals(q.Status, "Active", StringComparison.OrdinalIgnoreCase)) filtered = filtered.Where(e => e.IsActive);
        else if (string.Equals(q.Status, "Inactive", StringComparison.OrdinalIgnoreCase)) filtered = filtered.Where(e => !e.IsActive);
        var totalCount = string.IsNullOrWhiteSpace(q.Status) ? periodCount : await filtered.CountAsync();
        var totalAll = await all.CountAsync();
        var departments = await all.Select(e => e.Department).Distinct().OrderBy(x => x).ToListAsync();

        var desc = !string.Equals(q.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<Employee> ordered = (q.SortBy?.ToLowerInvariant()) switch
        {
            "name" => desc ? filtered.OrderByDescending(e => e.FirstName).ThenByDescending(e => e.LastName) : filtered.OrderBy(e => e.FirstName).ThenBy(e => e.LastName),
            "code" => desc ? filtered.OrderByDescending(e => e.EmployeeCode) : filtered.OrderBy(e => e.EmployeeCode),
            "department" => desc ? filtered.OrderByDescending(e => e.Department) : filtered.OrderBy(e => e.Department),
            "role" => desc ? filtered.OrderByDescending(e => e.Designation) : filtered.OrderBy(e => e.Designation),
            "status" => desc ? filtered.OrderByDescending(e => e.IsActive) : filtered.OrderBy(e => e.IsActive),
            "joined" => desc ? filtered.OrderByDescending(e => e.JoiningDate) : filtered.OrderBy(e => e.JoiningDate),
            _ => desc ? filtered.OrderByDescending(e => e.CreatedAtUtc) : filtered.OrderBy(e => e.CreatedAtUtc),
        };
        var items = await ordered.ThenBy(e => e.Id).Skip((page - 1) * pageSize).Take(pageSize).Select(ToListDto).ToListAsync();

        return new EmployeePageDto
        {
            Items = items, TotalCount = totalCount, TotalAll = totalAll, PeriodCount = periodCount,
            StatusCounts = statusCounts, Departments = departments, Page = page, PageSize = pageSize,
        };
    }

    public async Task<EmployeeDto> GetEmployee(Guid id)
    {
        return await _context.Employees.Where(e => e.Id == id).Select(ToListDto).FirstOrDefaultAsync()
            ?? throw AppException.Http(404, new { message = "Employee not found." });
    }

    public async Task<EmployeeDto> CreateEmployee(CreateEmployeeRequest request)
    {
        if (_currentUserService.HospitalId == null)
            throw AppException.Http(400, new { message = "Hospital context is required." });

        var hospitalId = _currentUserService.HospitalId.Value;

        var roleIds = (request.RoleIds ?? new List<Guid>()).Distinct().ToList();
        var roleNames = new List<string>();
        if (roleIds.Count > 0)
        {
            if (!request.CreateLoginUser)
                throw AppException.Http(400, new { code = "VALIDATION_FAILED", message = "Roles can only be assigned when a login is created." });
            if (!_currentUserService.Has(Permissions.UsersManage))
                throw AppException.Http(403, new { code = "FORBIDDEN", message = "Assigning roles needs the 'Manage user access' permission." });
            var roles = await _context.Roles
                .Where(r => roleIds.Contains(r.Id) && r.HospitalId == hospitalId && !r.IsDeleted && r.IsActive)
                .Select(r => r.Name).ToListAsync();
            if (roles.Count != roleIds.Count)
                throw AppException.Http(400, new { code = "VALIDATION_FAILED", message = "One or more roles do not exist or are inactive in this hospital." });
            roleNames = roles.OrderBy(n => n).ToList();
        }

        var validationError = ValidateProfile(request, hospitalId);
        if (validationError != null) throw AppException.Http(400, new { message = validationError });
        await EnsureUniqueContactAsync(null, request.Phone, request.Email);

        string empCode = request.EmployeeCode?.Trim().ToUpper() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(empCode))
        {
            empCode = await _numbers.NextFreeCodeAsync(hospitalId, "employee", n => $"EMP-{n:D3}",
                c => _context.Employees.AnyAsync(e => e.HospitalId == hospitalId && e.EmployeeCode == c));
        }

        var codeExists = await _context.Employees.AnyAsync(e => e.HospitalId == hospitalId && e.EmployeeCode == empCode);
        if (codeExists)
            throw AppException.Http(409, new { message = $"Employee code '{empCode}' already exists in this hospital." });

        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            HospitalId = hospitalId,
            EmployeeCode = empCode,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Gender = request.Gender.Trim(),
            Dob = request.Dob,
            Department = request.Department.Trim(),
            Designation = request.Designation.Trim(),
            JoiningDate = request.JoiningDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Salary = request.Salary,
            Phone = request.Phone.Trim(),
            Email = request.Email?.Trim(),
            NationalId = request.NationalId?.Trim(),
            PanNumber = request.PanNumber?.Trim(),
            BankName = request.BankName?.Trim(),
            BankAccountNumber = request.BankAccountNumber?.Trim(),
            BankIfsc = request.BankIfsc?.Trim(),
            LicenceFileKeys = request.LicenceFileKeys,
            BankDetailFileKeys = request.BankDetailFileKeys ?? Array.Empty<string>(),
            ShiftStart = request.ShiftStart,
            ShiftEnd = request.ShiftEnd,
            IsActive = true
        };

        string? tempPassword = null;
        string? username = null;
        User? user = null;
        if (request.CreateLoginUser)
        {
            var stem = empCode.ToLower().Replace("-", "_");
            for (var attempt = 0; ; attempt++)
            {
                var candidate = $"{stem}_{RandomNumberGenerator.GetInt32(10000, 100000)}";
                if (!await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.Username.ToLower() == candidate.ToLower())) { username = candidate; break; }
                if (attempt >= 20) throw AppException.Http(409, new { message = "Could not assign a free login name. Try again." });
            }
            tempPassword = TemporaryPasswords.New();
            string email = !string.IsNullOrWhiteSpace(employee.Email) ? employee.Email : $"{username}@hospital.local";

            user = new User
            {
                Id = Guid.NewGuid(),
                HospitalId = hospitalId,
                Username = username,
                Email = email,
                Phone = employee.Phone,
                MustChangePassword = true,
                IsActive = true,
                PasswordHash = _passwordService.HashPassword(tempPassword)
            };

            _context.Users.Add(user);
            employee.UserId = user.Id;
            foreach (var roleId in roleIds)
                _context.UserRoles.Add(new UserRole { HospitalId = hospitalId, UserId = user.Id, RoleId = roleId, AssignedByUserId = _currentUserService.UserId });
        }

        _context.Employees.Add(employee);
        _audit.Record("employee.created", nameof(Employee), employee.Id.ToString(),
            new { employee.EmployeeCode, LoginCreated = user != null, Username = user?.Username, Roles = roleNames });
        await _context.SaveChangesAsync();

        var credentialsEmailed = false;
        if (user != null && tempPassword != null && !string.IsNullOrWhiteSpace(employee.Email) && employee.Email.Contains('@'))
        {
            var hospitalName = await _context.Hospitals.IgnoreQueryFilters()
                .Where(h => h.Id == hospitalId).Select(h => h.Name).FirstOrDefaultAsync() ?? "Hospital";
            var sent = await _email.SendStaffCredentialsAsync(employee.Email.Trim(), hospitalName,
                $"{employee.FirstName} {employee.LastName}".Trim(), user.Username, tempPassword, _email.AppUrl("/login"), isReset: false);
            credentialsEmailed = sent.Success && !(sent.MessageId ?? "").StartsWith("DEV-");
            _audit.Record("user.login_emailed", nameof(User), user.Id.ToString(),
                new { user.Username, Delivered = sent.Success, Error = sent.Success ? null : sent.ErrorMessage });
            await _context.SaveChangesAsync();
        }

        return new EmployeeDto
        {
            Id = employee.Id,
            HospitalId = employee.HospitalId,
            EmployeeCode = employee.EmployeeCode,
            FirstName = employee.FirstName,
            LastName = employee.LastName,
            Gender = employee.Gender,
            Dob = employee.Dob,
            Department = employee.Department,
            Designation = employee.Designation,
            JoiningDate = employee.JoiningDate,
            Salary = employee.Salary,
            Phone = employee.Phone,
            Email = employee.Email,
            NationalId = employee.NationalId,
            PanNumber = employee.PanNumber,
            BankName = employee.BankName,
            BankAccountNumber = employee.BankAccountNumber,
            BankIfsc = employee.BankIfsc,
            LicenceFileKeys = employee.LicenceFileKeys,
            BankDetailFileKeys = employee.BankDetailFileKeys,
            ShiftStart = employee.ShiftStart,
            ShiftEnd = employee.ShiftEnd,
            IsActive = employee.IsActive,
            UserId = employee.UserId,
            SystemUsername = user?.Username,
            Roles = roleNames,
            GeneratedTemporaryPassword = tempPassword,
            CredentialsEmailed = credentialsEmailed
        };
    }

    private async Task EnsureUniqueContactAsync(Guid? exceptId, string? phone, string? email)
    {
        var ph = phone?.Trim() ?? "";
        var em = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLower();
        var clash = await _context.Employees.AnyAsync(e => (exceptId == null || e.Id != exceptId)
            && ((ph != "" && e.Phone == ph) || (em != null && e.Email != null && e.Email.ToLower() == em)));
        if (clash) throw AppException.Http(409, new { message = "Another employee already uses this mobile number or email." });
    }

    private static string? ValidateProfile(EmployeeProfileRequest request, Guid hospitalId)
    {
        if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.Department) || string.IsNullOrWhiteSpace(request.Designation))
            return "Name, department and designation are required.";
        if (request.Salary < 0) return "Salary cannot be negative.";
        if (!System.Text.RegularExpressions.Regex.IsMatch(request.Phone?.Trim() ?? "", @"^\+?[0-9]{7,15}$"))
            return "Enter a valid phone number.";
        if (string.IsNullOrWhiteSpace(request.NationalId) || !System.Text.RegularExpressions.Regex.IsMatch(request.NationalId.Trim(), @"^[0-9]{12}$"))
            return "Aadhaar is required (12 digits).";
        if (string.IsNullOrWhiteSpace(request.PanNumber) || !System.Text.RegularExpressions.Regex.IsMatch(request.PanNumber.Trim(), @"^[A-Z]{5}[0-9]{4}[A-Z]$"))
            return "PAN is required (format ABCDE1234F).";
        if (string.IsNullOrWhiteSpace(request.BankName) || request.BankName.Trim().Length < 2)
            return "Bank name is required.";
        if (string.IsNullOrWhiteSpace(request.BankAccountNumber) || !System.Text.RegularExpressions.Regex.IsMatch(request.BankAccountNumber.Trim(), @"^[0-9]{9,18}$"))
            return "Bank account number is required (9–18 digits).";
        if (string.IsNullOrWhiteSpace(request.BankIfsc) || !System.Text.RegularExpressions.Regex.IsMatch(request.BankIfsc.Trim(), @"^[A-Z]{4}0[A-Z0-9]{6}$"))
            return "IFSC is required (format ABCD0123456).";
        if (request.LicenceFileKeys == null || request.LicenceFileKeys.Length == 0)
            return "Upload at least one certificate or ID document.";
        if (request.LicenceFileKeys == null || request.LicenceFileKeys.Length > 20 || request.LicenceFileKeys.Any(k => string.IsNullOrWhiteSpace(k) || !k.StartsWith($"h_{hospitalId}/", StringComparison.Ordinal) || k.Contains("..")))
            return "Licence keys must refer to this hospital's uploaded files (maximum 20).";
        if (request.BankDetailFileKeys is { } bank)
        {
            var allowed = new[] { ".pdf", ".png", ".jpg", ".jpeg", ".webp" };
            if (bank.Length > 1 || bank.Any(k => string.IsNullOrWhiteSpace(k) || !k.StartsWith($"h_{hospitalId}/", StringComparison.Ordinal) || k.Contains("..")))
                return "The bank document must be one file uploaded for this hospital.";
            if (bank.Any(k => !allowed.Contains(System.IO.Path.GetExtension(k).ToLowerInvariant())))
                return "The bank document must be a PDF or image file.";
        }
        return null;
    }

    public async Task<object?> UpdateEmployee(Guid id, UpdateEmployeeProfileRequest request)
    {
        var employee = await _context.Employees.FirstOrDefaultAsync(e => e.Id == id);
        if (employee == null) throw AppException.Http(404, new { message = "Employee not found." });
        var error = ValidateProfile(request, employee.HospitalId);
        if (error != null) throw AppException.Http(400, new { message = error });
        await EnsureUniqueContactAsync(employee.Id, request.Phone, request.Email);

        var changes = new List<object>();
        void Diff(string field, string? from, string? to)
        {
            from = string.IsNullOrWhiteSpace(from) ? "—" : from.Trim();
            to = string.IsNullOrWhiteSpace(to) ? "—" : to.Trim();
            if (from != to) changes.Add(new { field, from, to });
        }
        static string Mask(string? v) => string.IsNullOrWhiteSpace(v) ? "" : v.Length > 4 ? "XXXX " + v[^4..] : v;
        Diff("Employee Name", $"{employee.FirstName} {employee.LastName}".Trim(), $"{request.FirstName.Trim()} {request.LastName?.Trim()}".Trim());
        Diff("Mobile Number", employee.Phone, request.Phone);
        Diff("Email", employee.Email, request.Email);
        Diff("Department", employee.Department, request.Department);
        Diff("Job Role", employee.Designation, request.Designation);
        if (request.JoiningDate.HasValue) Diff("Joining Date", employee.JoiningDate.ToString("dd MMM yyyy"), request.JoiningDate.Value.ToString("dd MMM yyyy"));
        Diff("Aadhaar Number", Mask(employee.NationalId), Mask(request.NationalId));
        Diff("PAN Number", employee.PanNumber, request.PanNumber);
        Diff("Bank Name", employee.BankName, request.BankName);
        Diff("Bank Account Number", Mask(employee.BankAccountNumber), Mask(request.BankAccountNumber));
        Diff("IFSC Code", employee.BankIfsc, request.BankIfsc);
        Diff("Certificates", employee.LicenceFileKeys.Length.ToString(), request.LicenceFileKeys.Length.ToString());
        if (request.BankDetailFileKeys != null) Diff("Bank Document", employee.BankDetailFileKeys.Length.ToString(), request.BankDetailFileKeys.Length.ToString());
        if (changes.Count > 0)
            _audit.Record("employee.updated", nameof(Employee), employee.Id.ToString(), new { by = _currentUserService.Username, changes });

        employee.FirstName = request.FirstName.Trim();
        employee.LastName = request.LastName.Trim();
        employee.Department = request.Department.Trim();
        employee.Designation = request.Designation.Trim();
        employee.Phone = request.Phone.Trim();
        employee.Email = request.Email?.Trim();
        employee.NationalId = request.NationalId?.Trim();
        employee.PanNumber = request.PanNumber?.Trim();
        employee.BankName = request.BankName?.Trim();
        employee.BankAccountNumber = request.BankAccountNumber?.Trim();
        employee.BankIfsc = request.BankIfsc?.Trim();
        employee.LicenceFileKeys = request.LicenceFileKeys;
        if (request.BankDetailFileKeys != null) employee.BankDetailFileKeys = request.BankDetailFileKeys;
        if (request.JoiningDate.HasValue) employee.JoiningDate = request.JoiningDate.Value;
        employee.Salary = request.Salary;
        employee.Dob = request.Dob;
        employee.Gender = request.Gender.Trim();
        employee.ShiftStart = request.ShiftStart;
        employee.ShiftEnd = request.ShiftEnd;
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<object?> ToggleStatus(Guid id, string? reason = null)
    {
        var hospitalId = _currentUserService.HospitalId;
        if (hospitalId == null) throw AppException.Http(403, new { code = "FORBIDDEN", message = "A hospital account is required." });

        var isActive = await _accessGuard.RunAsync(hospitalId.Value, async () =>
        {
            var employee = await _context.Employees.Include(e => e.User).FirstOrDefaultAsync(e => e.Id == id)
                ?? throw AppException.NotFound("Employee not found.");

            employee.IsActive = !employee.IsActive;
            if (employee.User != null)
            {
                employee.User.IsActive = employee.IsActive;
                employee.User.SecurityStamp = Guid.NewGuid().ToString("N");
            }
            _audit.Record(employee.IsActive ? "employee.activated" : "employee.deactivated", nameof(Employee), employee.Id.ToString(),
                new { employee.EmployeeCode, employee.UserId, Reason = reason?.Trim() });
            return employee.IsActive;
        });
        _accessChanged.AccessChanged(hospitalId);

        return new { message = $"Employee {(isActive ? "activated" : "deactivated")}.", isActive };
    }
}
