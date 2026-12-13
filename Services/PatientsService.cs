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
using System.Threading;

namespace HMS.Application.Services;

public class PatientsService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly INumberSequence _numbers;

    private readonly IDoctorAccess _doctors;

    public PatientsService(IAppDbContext context, ICurrentUserService currentUserService, INumberSequence numbers, IDoctorAccess? doctors = null)
    {
        _context = context;
        _currentUserService = currentUserService;
        _numbers = numbers;
        _doctors = doctors ?? NoDoctorAccess.Instance;
    }

    internal static int? ComputeAge(DateOnly? dobValue, int? ageYears)
    {
        if (dobValue is not DateOnly dob) return ageYears;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var years = today.Year - dob.Year;
        if (dob > today.AddYears(-years)) years--;
        return Math.Max(years, 0);
    }

    internal static PatientDto ToDto(Patient p)
    {
        var age = ComputeAge(p.Dob, p.AgeYears);
        return new PatientDto
        {
            Id = p.Id,
            HospitalId = p.HospitalId,
            Uhid = p.Uhid,
            FullName = p.FullName,
            Dob = p.Dob,
            Age = age,
            Title = p.Title,
            Gender = p.Gender,
            BloodGroup = p.BloodGroup,
            Phone = p.Phone,
            AlternatePhone = p.AlternatePhone,
            Email = p.Email,
            NationalId = p.NationalId,
            Occupation = p.Occupation,
            RegistrationId = p.ReferralDoctorId,
            RegistrationName = p.RegistrationName,
            RegistrationPhone = p.RegistrationPhone,
            AddressLine1 = p.AddressLine1,
            City = p.City,
            PostalCode = p.PostalCode,
            EmergencyContactName = p.EmergencyContactName,
            EmergencyContactPhone = p.EmergencyContactPhone,
            RegisteredDate = p.RegisteredDate,
            IsActive = p.IsActive
        };
    }

    /// <summary>The hospital's patients; a doctor gets only the patients currently assigned to them.</summary>
    private async Task<IQueryable<Patient>> HospitalPatients()
    {
        var targetHospitalId = _currentUserService.HospitalId;
        var query = _context.Patients.AsQueryable();
        if (targetHospitalId.HasValue && targetHospitalId != Guid.Empty)
            query = query.Where(p => p.HospitalId == targetHospitalId.Value);
        var assigned = await _doctors.AssignedPatientIdsAsync();
        if (assigned != null) query = query.Where(p => assigned.Contains(p.Id));
        return query;
    }

    private static IQueryable<Patient> Search(IQueryable<Patient> query, string? search) =>
        string.IsNullOrWhiteSpace(search) ? query : query.Where(SearchMatches(search));

    private static System.Linq.Expressions.Expression<Func<Patient, bool>> SearchMatches(string search)
    {
        var q = search.Trim().ToLower();
        return p =>
            p.Uhid.ToLower().Contains(q) ||
            p.FullName.ToLower().Contains(q) ||
            p.Phone.Contains(q) ||
            (p.City != null && p.City.ToLower().Contains(q));
    }

    public async Task<List<PatientDto>> GetPatients(string? search = null, CancellationToken ct = default)
    {
        var patients = await Search((await HospitalPatients()).AsNoTracking(), search)
            .OrderByDescending(p => p.CreatedAtUtc)
            .Select(p => new PatientDto
            {
                Id = p.Id, HospitalId = p.HospitalId, Uhid = p.Uhid, FullName = p.FullName, Dob = p.Dob, Age = p.AgeYears,
                Title = p.Title, Gender = p.Gender, BloodGroup = p.BloodGroup, Phone = p.Phone, AlternatePhone = p.AlternatePhone, Email = p.Email,
                NationalId = p.NationalId, Occupation = p.Occupation, RegistrationId = p.ReferralDoctorId, RegistrationName = p.RegistrationName, RegistrationPhone = p.RegistrationPhone, AddressLine1 = p.AddressLine1,
                City = p.City, PostalCode = p.PostalCode, EmergencyContactName = p.EmergencyContactName,
                EmergencyContactPhone = p.EmergencyContactPhone, RegisteredDate = p.RegisteredDate, IsActive = p.IsActive,
            })
            .ToListAsync(ct);
        foreach (var dto in patients) dto.Age = ComputeAge(dto.Dob, dto.Age);
        return patients;
    }

    public async Task<PatientPageDto> GetPatientPage(PatientListQuery request, CancellationToken ct = default)
    {
        var page = Math.Max(request.Page, 1);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var all = await HospitalPatients();

        var dated = all;
        if (request.From is DateOnly from) dated = dated.Where(p => p.RegisteredDate >= from);
        if (request.To is DateOnly to) dated = dated.Where(p => p.RegisteredDate <= to);
        var searched = Search(dated, request.Search);

        var query = searched;
        var hasGender = !string.IsNullOrWhiteSpace(request.Gender);
        var genderFilter = hasGender ? request.Gender!.Trim().ToLower() : "";
        if (hasGender) query = query.Where(p => p.Gender.ToLower() == genderFilter);

        var hasFrom = request.From is not null; var fromDate = request.From ?? default;
        var hasTo = request.To is not null; var toDate = request.To ?? default;
        var hasSearch = !string.IsNullOrWhiteSpace(request.Search);
        var q = hasSearch ? request.Search!.Trim().ToLower() : "";
        var baseRows = await all
            .GroupBy(p => p.Gender)
            .Select(g => new
            {
                Gender = g.Key,
                All = g.Count(),
                Period = g.Count(p => (!hasFrom || p.RegisteredDate >= fromDate) && (!hasTo || p.RegisteredDate <= toDate)),
                PeriodGender = g.Count(p => (!hasFrom || p.RegisteredDate >= fromDate) && (!hasTo || p.RegisteredDate <= toDate)
                    && (!hasGender || p.Gender.ToLower() == genderFilter)),
            })
            .ToListAsync(ct);

        var matchRows = new List<(string? Gender, int Matching, int MatchingGender)>();
        if (hasSearch)
        {
            var found = await Search(dated, request.Search)
                .GroupBy(p => p.Gender)
                .Select(g => new { Gender = g.Key, Matching = g.Count(), MatchingGender = g.Count(p => !hasGender || p.Gender.ToLower() == genderFilter) })
                .ToListAsync(ct);
            matchRows = found.Select(r => (r.Gender, r.Matching, r.MatchingGender)).ToList();
        }
        else matchRows = baseRows.Select(r => (r.Gender, r.Period, r.PeriodGender)).ToList();

        var totalAll = baseRows.Sum(r => r.All);
        var periodCount = baseRows.Sum(r => r.Period);
        var total = matchRows.Sum(r => r.MatchingGender);
        var genderCounts = matchRows.Where(r => r.Matching > 0).GroupBy(r => (r.Gender ?? "").Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(r => r.Matching), StringComparer.OrdinalIgnoreCase);

        var desc = !string.Equals(request.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<Patient> ordered = (request.SortBy ?? "registered").Trim().ToLowerInvariant() switch
        {
            "name" => desc ? query.OrderByDescending(p => p.FullName) : query.OrderBy(p => p.FullName),
            "uhid" => desc ? query.OrderByDescending(p => p.Uhid) : query.OrderBy(p => p.Uhid),
            "phone" => desc ? query.OrderByDescending(p => p.Phone) : query.OrderBy(p => p.Phone),
            "city" => desc ? query.OrderByDescending(p => p.City) : query.OrderBy(p => p.City),
            _ => desc ? query.OrderByDescending(p => p.CreatedAtUtc) : query.OrderBy(p => p.CreatedAtUtc),
        };

        var rows = await ordered.ThenBy(p => p.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync(ct);

        return new PatientPageDto
        {
            Items = rows.Select(ToDto).ToList(),
            TotalCount = total,
            TotalAll = totalAll,
            PeriodCount = periodCount,
            GenderCounts = genderCounts,
            Page = page,
            PageSize = pageSize,
        };
    }

    private static void ValidateAge(DateOnly? dob, int? age)
    {
        if (dob is DateOnly d)
        {
            return;
        }
        if (age == null) return;
        if (age < 0 || age > 130)
            throw AppException.Http(400, new { message = "Age must be between 0 and 130 years." });
    }

    public async Task<PatientDto> CreatePatient(CreatePatientRequest request)
    {
        if (_currentUserService.HospitalId == null)
            throw AppException.Http(400, new { message = "Hospital context is required." });

        var hospitalId = _currentUserService.HospitalId.Value;

        if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.Phone))
            throw AppException.Http(400, new { message = "Full name and phone are required." });

        ValidateAge(request.Dob, request.Age);

        if (!System.Text.RegularExpressions.Regex.IsMatch(request.Phone.Trim(), @"^\+?[0-9]{7,15}$"))
            throw AppException.Http(400, new { message = "Invalid phone format. Must be 7-15 digits." });

        var title = PatientTitles.Normalise(request.Title);
        if (title == null)
            throw AppException.Http(400, new { message = "Choose a title: Mr., Mrs., Ms. or Master." });
        // The title only pre-fills the gender; a gender the user picked themselves (Male, Female, Other) wins.
        var gender = string.IsNullOrWhiteSpace(request.Gender) ? PatientTitles.GenderOf(title) : PatientTitles.NormaliseGender(request.Gender);
        if (gender == null)
            throw AppException.Http(400, new { message = "Gender must be Male, Female, Other, or Not specified." });

        var dupName = request.FullName.Trim();
        var dupPhone = request.Phone.Trim();
        var dupNationalId = request.NationalId?.Trim();
        if (!string.IsNullOrWhiteSpace(dupNationalId))
        {
            var duplicate = await _context.Patients
                .Where(p => p.HospitalId == hospitalId
                    && p.Phone == dupPhone
                    && p.NationalId == dupNationalId
                    && p.FullName.ToLower() == dupName.ToLower())
                .Select(p => new { p.Uhid, p.Dob })
                .FirstOrDefaultAsync();

            if (duplicate != null)
            {
                var sameDob = duplicate.Dob == request.Dob;
                throw AppException.Http(409, new
                {
                    message = sameDob
                        ? $"This patient is already registered as {duplicate.Uhid}."
                        : $"A patient with the same name, mobile number and Aadhaar number is already registered as "
                          + $"{duplicate.Uhid}"
                          + (duplicate.Dob is DateOnly dupDob ? $" with date of birth {dupDob:yyyy-MM-dd}" : "") + ". "
                          + "Update that record instead of creating a new one."
                });
            }
        }

        string uhid = request.Uhid?.Trim().ToUpper() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(uhid))
        {
            var year = DateTime.UtcNow.Year;
            uhid = await _numbers.NextFreeCodeAsync(hospitalId, $"uhid:{year}", n => $"UHID-{year}-{n:D5}",
                c => _context.Patients.AnyAsync(p => p.HospitalId == hospitalId && p.Uhid == c));
        }

        var uhidExists = await _context.Patients.AnyAsync(p => p.HospitalId == hospitalId && p.Uhid == uhid);
        if (uhidExists)
            throw AppException.Http(409, new { message = $"UHID '{uhid}' already exists in this hospital." });

        var referral = await ResolveReferralAsync(hospitalId, request.RegistrationId, request.RegistrationName, request.RegistrationPhone);
        var patient = new Patient
        {
            Id = Guid.NewGuid(),
            HospitalId = hospitalId,
            Uhid = uhid,
            FullName = request.FullName.Trim(),
            Dob = request.Dob,
            AgeYears = request.Dob == null ? request.Age : null,
            Title = title,
            Gender = gender,
            BloodGroup = request.BloodGroup?.Trim(),
            Phone = request.Phone.Trim(),
            AlternatePhone = string.IsNullOrWhiteSpace(request.AlternatePhone) ? null : request.AlternatePhone.Trim(),
            Email = request.Email?.Trim(),
            NationalId = request.NationalId?.Trim(),
            Occupation = request.Occupation?.Trim(),
            ReferralDoctorId = referral.Id,
            RegistrationName = referral.Name,
            RegistrationPhone = referral.Phone,
            AddressLine1 = request.AddressLine1?.Trim(),
            City = request.City?.Trim(),
            PostalCode = request.PostalCode?.Trim(),
            EmergencyContactName = request.EmergencyContactName?.Trim(),
            EmergencyContactPhone = request.EmergencyContactPhone?.Trim(),
            RegisteredDate = DateOnly.FromDateTime(DateTime.UtcNow),
            IsActive = true
        };

        _context.Patients.Add(patient);
        await _context.SaveChangesAsync();

        return ToDto(patient);
    }

    public async Task<PatientDto> GetPatientById(Guid id)
    {
        var p = await (await HospitalPatients()).FirstOrDefaultAsync(p => p.Id == id);
        if (p == null)
            throw AppException.Http(404, new { message = "Patient not found." });

        return ToDto(p);
    }

    /// <summary>
    /// The registered referral doctor a patient is recorded under. A registration id must name an active registration of this
    /// hospital and its name and phone are copied from it (the caller's copy is never trusted). Only a name (older clients)
    /// is matched to a registration by name and phone; an empty value clears the referral.
    /// </summary>
    private async Task<(Guid? Id, string? Name, string? Phone)> ResolveReferralAsync(Guid hospitalId, Guid? id, string? name, string? phone)
    {
        if (id is { } rid && rid != Guid.Empty)
        {
            var doctor = await _context.ReferralDoctors.AsNoTracking().FirstOrDefaultAsync(r => r.Id == rid && r.HospitalId == hospitalId && r.IsActive)
                ?? throw AppException.Http(400, new { message = "Choose a registered referral doctor from the Registration list." });
            return (doctor.Id, doctor.Name, string.IsNullOrWhiteSpace(doctor.Phone) ? null : doctor.Phone);
        }
        var typed = name?.Trim();
        if (string.IsNullOrEmpty(typed)) return (null, null, null);
        var digits = new string((phone ?? "").Where(char.IsDigit).ToArray());
        var candidates = await _context.ReferralDoctors.AsNoTracking().Where(r => r.HospitalId == hospitalId && r.IsActive && r.Name.ToLower() == typed.ToLower()).ToListAsync();
        var match = candidates.FirstOrDefault(r => digits.Length == 0 || new string((r.Phone ?? "").Where(char.IsDigit).ToArray()) == digits)
            ?? throw AppException.Http(400, new { message = "Choose a registered referral doctor from the Registration list." });
        return (match.Id, match.Name, string.IsNullOrWhiteSpace(match.Phone) ? null : match.Phone);
    }

    public async Task<PatientDto> UpdatePatient(Guid id, UpdatePatientRequest request)
    {
        var patient = await (await HospitalPatients()).FirstOrDefaultAsync(p => p.Id == id);
        if (patient == null) throw AppException.Http(404, new { message = "Patient not found." });

        if (!string.IsNullOrWhiteSpace(request.FullName)) patient.FullName = request.FullName.Trim();
        if (request.Dob != null)
        {
            ValidateAge(request.Dob, null);
            patient.Dob = request.Dob;
            patient.AgeYears = null;
        }
        else if (request.ClearDob || (patient.Dob == null && request.Age != null))
        {
            ValidateAge(null, request.Age);
            patient.Dob = null;
            patient.AgeYears = request.Age;
        }
        if (request.Title != null)
        {
            patient.Title = PatientTitles.Normalise(request.Title)
                ?? throw AppException.Http(400, new { message = "Choose a title: Mr., Mrs., Ms. or Master." });
        }
        if (request.Gender != null)
        {
            patient.Gender = PatientTitles.NormaliseGender(request.Gender)
                ?? throw AppException.Http(400, new { message = "Invalid gender." });
        }
        if (request.BloodGroup != null) patient.BloodGroup = request.BloodGroup.Trim();
        if (request.NationalId != null) patient.NationalId = request.NationalId.Trim();
        if (request.Occupation != null) patient.Occupation = request.Occupation.Trim();
        if (request.RegistrationId != null || request.RegistrationName != null)
        {
            var referral = await ResolveReferralAsync(patient.HospitalId, request.RegistrationId, request.RegistrationName, request.RegistrationPhone);
            patient.ReferralDoctorId = referral.Id;
            patient.RegistrationName = referral.Name;
            patient.RegistrationPhone = referral.Phone;
        }
        if (!string.IsNullOrWhiteSpace(request.Phone))
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(request.Phone.Trim(), @"^\+?[0-9]{7,15}$"))
                throw AppException.Http(400, new { message = "Invalid phone format. Must be 7-15 digits." });
            patient.Phone = request.Phone.Trim();
        }
        if (request.AlternatePhone != null)
            patient.AlternatePhone = string.IsNullOrWhiteSpace(request.AlternatePhone) ? null : request.AlternatePhone.Trim();
        if (request.Email != null) patient.Email = request.Email.Trim();
        if (request.AddressLine1 != null) patient.AddressLine1 = request.AddressLine1.Trim();
        if (request.City != null) patient.City = request.City.Trim();
        if (request.PostalCode != null) patient.PostalCode = request.PostalCode.Trim();
        if (request.EmergencyContactName != null) patient.EmergencyContactName = request.EmergencyContactName.Trim();
        if (request.EmergencyContactPhone != null) patient.EmergencyContactPhone = request.EmergencyContactPhone.Trim();

        patient.UpdatedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return ToDto(patient);
    }

    public async Task<object?> DeletePatient(Guid id)
    {
        var patient = await (await HospitalPatients()).FirstOrDefaultAsync(p => p.Id == id);
        if (patient == null) throw AppException.Http(404, new { message = "Patient not found." });

        _context.Patients.Remove(patient);
        await _context.SaveChangesAsync();
        return new { message = "Patient record deactivated successfully." };
    }
}
