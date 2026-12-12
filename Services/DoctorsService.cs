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

public class DoctorsService
{
    private readonly IAppDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly INumberSequence _numbers;

    public DoctorsService(IAppDbContext context, ICurrentUserService currentUserService, INumberSequence numbers)
    {
        _context = context;
        _currentUserService = currentUserService;
        _numbers = numbers;
    }

    public async Task<List<DoctorDto>> GetDoctors()
    {
        var doctors = await _context.Doctors
            .Include(d => d.Employee)
            .Include(d => d.TariffSchedules.Where(t => t.IsCurrent))
            .Include(d => d.WeeklySchedules.Where(s => s.IsActive))
            .OrderByDescending(d => d.CreatedAtUtc).ThenByDescending(d => d.DoctorCode)
            .ToListAsync();

        var canManage = _currentUserService.Has(Permissions.DoctorsManage);
        return doctors.Select(d => ToDto(d, canManage)).ToList();
    }

    private static DoctorDto ToDto(Doctor d, bool canManage)
    {
        var currentTariff = d.TariffSchedules.FirstOrDefault(t => t.IsCurrent);
        var dto = new DoctorDto
        {
            Id = d.Id,
            HospitalId = d.HospitalId,
            EmployeeId = d.EmployeeId,
            DoctorCode = d.DoctorCode,
            FullName = d.Employee != null ? $"{d.Employee.FirstName} {d.Employee.LastName}".Trim() : string.Empty,
            Phone = d.Employee?.Phone ?? string.Empty,
            Email = d.Employee?.Email,
            Specialization = d.Specialization,
            Qualification = d.Qualification,
            MedicalCouncilRegNo = d.MedicalCouncilRegNo,
            SlotDurationMinutes = d.SlotDurationMinutes,
            IsActive = d.IsActive,
            CreatedAtUtc = d.CreatedAtUtc,
            CurrentOpConsultationFee = currentTariff?.OpConsultationFee ?? 0,
            CurrentIpVisitFee = currentTariff?.IpVisitFee ?? 0,
            CurrentEmergencyFee = currentTariff?.EmergencyFee ?? 0,
            CurrentHospitalOpSharePercentage = currentTariff?.HospitalOpSharePercentage ?? 0,
            CurrentHospitalIpSharePercentage = currentTariff?.HospitalIpSharePercentage ?? 0,
            CurrentHospitalDiagnosticSharePercentage = currentTariff?.HospitalDiagnosticSharePercentage ?? 0,
            CurrentHospitalPharmacySharePercentage = currentTariff?.HospitalPharmacySharePercentage ?? 0,
            Schedules = d.WeeklySchedules.Select(s => new DoctorScheduleSlotDto
            {
                DayOfWeek = s.DayOfWeek,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                MaxTokens = s.MaxTokens,
                RoomNumber = s.RoomNumber
            }).ToList(),
            NationalId = canManage ? d.Employee?.NationalId : null,
            PanNumber = canManage ? d.Employee?.PanNumber : null,
            BankName = canManage ? d.Employee?.BankName : null,
            BankAccountNumber = canManage ? d.Employee?.BankAccountNumber : null,
            BankIfsc = canManage ? d.Employee?.BankIfsc : null,
            LicenceFileKeys = canManage ? d.Employee?.LicenceFileKeys ?? System.Array.Empty<string>() : System.Array.Empty<string>(),
            CertificateFileKeys = canManage ? d.Employee?.CertificateFileKeys ?? System.Array.Empty<string>() : System.Array.Empty<string>(),
            BankDetailFileKeys = canManage ? d.Employee?.BankDetailFileKeys ?? System.Array.Empty<string>() : System.Array.Empty<string>()
        };
        FeeShare.Read(currentTariff, dto);
        return dto;
    }

    public async Task<DoctorPageDto> GetDoctorPage(DoctorListQuery q)
    {
        var page = Math.Max(q.Page, 1);
        var pageSize = Math.Clamp(q.PageSize, 1, 100);

        var all = _context.Doctors.AsQueryable();
        var scoped = all;
        var term = q.Search?.Trim().ToLower();
        if (!string.IsNullOrEmpty(term))
            scoped = scoped.Where(d => d.DoctorCode.ToLower().Contains(term) || d.Specialization.ToLower().Contains(term)
                || (d.Employee != null && ((d.Employee.FirstName + " " + d.Employee.LastName).ToLower().Contains(term) || d.Employee.Phone.Contains(term))));
        if (!string.IsNullOrWhiteSpace(q.Specialization)) { var sp = q.Specialization.Trim(); scoped = scoped.Where(d => d.Specialization == sp); }
        if (q.From.HasValue) { var f = q.From.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc); scoped = scoped.Where(d => d.CreatedAtUtc >= f); }
        if (q.To.HasValue) { var t = q.To.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc); scoped = scoped.Where(d => d.CreatedAtUtc < t); }

        var active = await scoped.CountAsync(d => d.IsActive);
        var periodCount = await scoped.CountAsync();
        var statusCounts = new Dictionary<string, int> { ["Active"] = active, ["Inactive"] = periodCount - active };

        var filtered = scoped;
        if (string.Equals(q.Status, "Active", StringComparison.OrdinalIgnoreCase)) filtered = filtered.Where(d => d.IsActive);
        else if (string.Equals(q.Status, "Inactive", StringComparison.OrdinalIgnoreCase)) filtered = filtered.Where(d => !d.IsActive);
        var totalCount = string.IsNullOrWhiteSpace(q.Status) ? periodCount : await filtered.CountAsync();
        var totalAll = await all.CountAsync();
        var specializations = await all.Select(d => d.Specialization).Distinct().OrderBy(x => x).ToListAsync();

        var desc = !string.Equals(q.SortOrder, "asc", StringComparison.OrdinalIgnoreCase);
        IOrderedQueryable<Doctor> ordered = (q.SortBy?.ToLowerInvariant()) switch
        {
            "name" => desc ? filtered.OrderByDescending(d => d.Employee!.FirstName).ThenByDescending(d => d.Employee!.LastName)
                           : filtered.OrderBy(d => d.Employee!.FirstName).ThenBy(d => d.Employee!.LastName),
            "code" => desc ? filtered.OrderByDescending(d => d.DoctorCode) : filtered.OrderBy(d => d.DoctorCode),
            "specialty" => desc ? filtered.OrderByDescending(d => d.Specialization) : filtered.OrderBy(d => d.Specialization),
            "status" => desc ? filtered.OrderByDescending(d => d.IsActive) : filtered.OrderBy(d => d.IsActive),
            _ => desc ? filtered.OrderByDescending(d => d.CreatedAtUtc) : filtered.OrderBy(d => d.CreatedAtUtc),
        };
        var rows = await ordered.ThenBy(d => d.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Include(d => d.Employee)
            .Include(d => d.TariffSchedules.Where(t => t.IsCurrent))
            .Include(d => d.WeeklySchedules.Where(s => s.IsActive))
            .ToListAsync();

        var canManage = _currentUserService.Has(Permissions.DoctorsManage);
        return new DoctorPageDto
        {
            Items = rows.Select(d => ToDto(d, canManage)).ToList(),
            TotalCount = totalCount,
            TotalAll = totalAll,
            PeriodCount = periodCount,
            StatusCounts = statusCounts,
            Specializations = specializations,
            Page = page,
            PageSize = pageSize,
        };
    }

    public async Task<DoctorDto> GetDoctor(Guid id)
    {
        var d = await _context.Doctors
            .Include(x => x.Employee)
            .Include(x => x.TariffSchedules.Where(t => t.IsCurrent))
            .Include(x => x.WeeklySchedules.Where(s => s.IsActive))
            .FirstOrDefaultAsync(x => x.Id == id)
            ?? throw AppException.Http(404, new { message = "Doctor not found." });
        return ToDto(d, _currentUserService.Has(Permissions.DoctorsManage));
    }

    public async Task<DoctorDto> CreateDoctor(CreateDoctorRequest request)
    {
        if (_currentUserService.HospitalId == null)
            throw AppException.Http(400, new { message = "Hospital context is required." });

        var hospitalId = _currentUserService.HospitalId.Value;
        RequireDoctorFields(request);

        string docCode = request.DoctorCode?.Trim().ToUpper() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(docCode))
        {
            docCode = await _numbers.NextFreeCodeAsync(hospitalId, "doctor", n => $"DOC-{n:D3}",
                c => _context.Doctors.AnyAsync(d => d.HospitalId == hospitalId && d.DoctorCode == c));
        }

        var codeExists = await _context.Doctors.AnyAsync(d => d.HospitalId == hospitalId && d.DoctorCode == docCode);
        if (codeExists)
            throw AppException.Http(409, new { message = $"Doctor code '{docCode}' already exists in this hospital." });

        Guid employeeId;
        if (request.EmployeeId.HasValue && request.EmployeeId != Guid.Empty)
        {
            employeeId = request.EmployeeId.Value;
        }
        else
        {
            var empCode = await _numbers.NextFreeCodeAsync(hospitalId, "employee", n => $"EMP-{n:D3}",
                c => _context.Employees.AnyAsync(e => e.HospitalId == hospitalId && e.EmployeeCode == c));
            var newEmployee = new Employee
            {
                Id = Guid.NewGuid(),
                HospitalId = hospitalId,
                EmployeeCode = empCode,
                FirstName = request.FirstName?.Trim() ?? "Dr.",
                LastName = request.LastName?.Trim() ?? docCode,
                Gender = !string.IsNullOrWhiteSpace(request.Gender) ? request.Gender.Trim() : "Other",
                Department = "Medical",
                Designation = "Doctor",
                Phone = request.Phone?.Trim() ?? "0000000000",
                Email = request.Email?.Trim(),
                JoiningDate = DateOnly.FromDateTime(DateTime.UtcNow),
                IsActive = true
            };
            ApplyIdentity(newEmployee, request, hospitalId);
            _context.Employees.Add(newEmployee);
            employeeId = newEmployee.Id;
        }

        var doctor = new Doctor
        {
            Id = Guid.NewGuid(),
            HospitalId = hospitalId,
            EmployeeId = employeeId,
            DoctorCode = docCode,
            Specialization = request.Specialization.Trim(),
            Qualification = request.Qualification!.Trim(),
            MedicalCouncilRegNo = request.MedicalCouncilRegNo!.Trim(),
            SlotDurationMinutes = request.SlotDurationMinutes > 0 ? request.SlotDurationMinutes : 15,
            IsActive = true
        };

        var initialTariff = new DoctorTariffSchedule
        {
            Id = Guid.NewGuid(),
            HospitalId = hospitalId,
            DoctorId = doctor.Id,
            EffectiveFromDate = DateOnly.FromDateTime(DateTime.UtcNow),
            EffectiveToDate = null,
            OpConsultationFee = request.OpConsultationFee,
            IpVisitFee = request.IpVisitFee,
            EmergencyFee = request.EmergencyFee,
            HospitalOpSharePercentage = request.HospitalOpSharePercentage,
            HospitalIpSharePercentage = request.HospitalIpSharePercentage,
            HospitalDiagnosticSharePercentage = request.HospitalDiagnosticSharePercentage,
            HospitalPharmacySharePercentage = request.HospitalPharmacySharePercentage,
            IsCurrent = true,
            RevisionNote = "Initial Tariff Setup"
        };
        FeeShare.Write(initialTariff, request);
        doctor.TariffSchedules.Add(initialTariff);

        if (request.Schedules != null && request.Schedules.Any())
        {
            foreach (var s in request.Schedules)
            {
                doctor.WeeklySchedules.Add(new DoctorWeeklySchedule
                {
                    Id = Guid.NewGuid(),
                    DoctorId = doctor.Id,
                    DayOfWeek = s.DayOfWeek,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    MaxTokens = s.MaxTokens,
                    RoomNumber = s.RoomNumber,
                    IsActive = true
                });
            }
        }

        _context.Doctors.Add(doctor);
        RecordHistory(hospitalId, doctor.Id, "doctor.created", null);
        await _context.SaveChangesAsync();

        return new DoctorDto
        {
            Id = doctor.Id,
            HospitalId = doctor.HospitalId,
            EmployeeId = doctor.EmployeeId,
            DoctorCode = doctor.DoctorCode,
            FullName = $"{request.FirstName} {request.LastName}".Trim(),
            Phone = request.Phone ?? string.Empty,
            Email = request.Email,
            Specialization = doctor.Specialization,
            Qualification = doctor.Qualification,
            MedicalCouncilRegNo = doctor.MedicalCouncilRegNo,
            SlotDurationMinutes = doctor.SlotDurationMinutes,
            IsActive = doctor.IsActive,
            CurrentOpConsultationFee = initialTariff.OpConsultationFee,
            CurrentIpVisitFee = initialTariff.IpVisitFee,
            CurrentEmergencyFee = initialTariff.EmergencyFee,
            CurrentHospitalOpSharePercentage = initialTariff.HospitalOpSharePercentage,
            CurrentHospitalIpSharePercentage = initialTariff.HospitalIpSharePercentage,
            CurrentHospitalDiagnosticSharePercentage = initialTariff.HospitalDiagnosticSharePercentage,
            CurrentHospitalPharmacySharePercentage = initialTariff.HospitalPharmacySharePercentage
        };
    }

    public async Task<DoctorTariffScheduleDto> UpdateTariff(Guid id, UpdateDoctorTariffRequest request)
    {
        var doctor = await _context.Doctors
            .Include(d => d.TariffSchedules)
            .FirstOrDefaultAsync(d => d.Id == id);

        if (doctor == null)
            throw AppException.Http(404, new { message = "Doctor not found." });

        var hospitalOp = request.HospitalOpSharePercentage;
        var hospitalIp = request.HospitalIpSharePercentage;
        FeeShare.Apply(request, request.OpConsultationFee, request.IpVisitFee, ref hospitalOp, ref hospitalIp);
        request.HospitalOpSharePercentage = hospitalOp;
        request.HospitalIpSharePercentage = hospitalIp;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var effectiveFrom = request.EffectiveFromDate;
        var isEffectiveNow = effectiveFrom <= today;

        if (isEffectiveNow)
        {
            var previousCurrent = doctor.TariffSchedules.FirstOrDefault(t => t.IsCurrent);
            if (previousCurrent != null)
            {
                previousCurrent.IsCurrent = false;
                previousCurrent.EffectiveToDate = effectiveFrom > previousCurrent.EffectiveFromDate
                    ? effectiveFrom.AddDays(-1)
                    : effectiveFrom;
            }
        }

        var newTariff = new DoctorTariffSchedule
        {
            Id = Guid.NewGuid(),
            HospitalId = doctor.HospitalId,
            DoctorId = doctor.Id,
            EffectiveFromDate = effectiveFrom,
            EffectiveToDate = null,
            OpConsultationFee = request.OpConsultationFee,
            IpVisitFee = request.IpVisitFee,
            EmergencyFee = request.EmergencyFee,
            HospitalOpSharePercentage = request.HospitalOpSharePercentage,
            HospitalIpSharePercentage = request.HospitalIpSharePercentage,
            HospitalDiagnosticSharePercentage = request.HospitalDiagnosticSharePercentage,
            HospitalPharmacySharePercentage = request.HospitalPharmacySharePercentage,
            IsCurrent = isEffectiveNow,
            RevisionNote = request.RevisionNote?.Trim() ?? $"Rate revision effective {effectiveFrom:yyyy-MM-dd}"
        };
        FeeShare.Write(newTariff, request);

        _context.DoctorTariffSchedules.Add(newTariff);
        await _context.SaveChangesAsync();

        return new DoctorTariffScheduleDto
        {
            Id = newTariff.Id,
            EffectiveFromDate = newTariff.EffectiveFromDate,
            EffectiveToDate = newTariff.EffectiveToDate,
            OpConsultationFee = newTariff.OpConsultationFee,
            IpVisitFee = newTariff.IpVisitFee,
            EmergencyFee = newTariff.EmergencyFee,
            HospitalOpSharePercentage = newTariff.HospitalOpSharePercentage,
            HospitalIpSharePercentage = newTariff.HospitalIpSharePercentage,
            HospitalDiagnosticSharePercentage = newTariff.HospitalDiagnosticSharePercentage,
            HospitalPharmacySharePercentage = newTariff.HospitalPharmacySharePercentage,
            IsCurrent = newTariff.IsCurrent,
            RevisionNote = newTariff.RevisionNote,
            CreatedAtUtc = newTariff.CreatedAtUtc,
            OpConsultationDoctorAmount = newTariff.OpConsultationDoctorAmount, OpConsultationHospitalAmount = newTariff.OpConsultationHospitalAmount,
            IpConsultationDoctorAmount = newTariff.IpConsultationDoctorAmount, IpConsultationHospitalAmount = newTariff.IpConsultationHospitalAmount,
            OpServicesSharePercentage = newTariff.OpServicesSharePercentage, IpServicesSharePercentage = newTariff.IpServicesSharePercentage,
            OpRadiologySharePercentage = newTariff.OpRadiologySharePercentage, IpRadiologySharePercentage = newTariff.IpRadiologySharePercentage,
            OpLaboratorySharePercentage = newTariff.OpLaboratorySharePercentage, IpLaboratorySharePercentage = newTariff.IpLaboratorySharePercentage,
            OpPharmacySharePercentage = newTariff.OpPharmacySharePercentage, IpPharmacySharePercentage = newTariff.IpPharmacySharePercentage
        };
    }

    public async Task<List<DoctorTariffScheduleDto>> GetTariffHistory(Guid id)
    {
        var tariffs = await _context.DoctorTariffSchedules
            .Where(t => t.DoctorId == id)
            .OrderByDescending(t => t.EffectiveFromDate)
            .ThenByDescending(t => t.CreatedAtUtc)
            .Select(t => new DoctorTariffScheduleDto
            {
                Id = t.Id,
                EffectiveFromDate = t.EffectiveFromDate,
                EffectiveToDate = t.EffectiveToDate,
                OpConsultationFee = t.OpConsultationFee,
                IpVisitFee = t.IpVisitFee,
                EmergencyFee = t.EmergencyFee,
                HospitalOpSharePercentage = t.HospitalOpSharePercentage,
                HospitalIpSharePercentage = t.HospitalIpSharePercentage,
                HospitalDiagnosticSharePercentage = t.HospitalDiagnosticSharePercentage,
                HospitalPharmacySharePercentage = t.HospitalPharmacySharePercentage,
                OpConsultationDoctorAmount = t.OpConsultationDoctorAmount, OpConsultationHospitalAmount = t.OpConsultationHospitalAmount,
                IpConsultationDoctorAmount = t.IpConsultationDoctorAmount, IpConsultationHospitalAmount = t.IpConsultationHospitalAmount,
                OpServicesSharePercentage = t.OpServicesSharePercentage, IpServicesSharePercentage = t.IpServicesSharePercentage,
                OpRadiologySharePercentage = t.OpRadiologySharePercentage, IpRadiologySharePercentage = t.IpRadiologySharePercentage,
                OpLaboratorySharePercentage = t.OpLaboratorySharePercentage, IpLaboratorySharePercentage = t.IpLaboratorySharePercentage,
                OpPharmacySharePercentage = t.OpPharmacySharePercentage, IpPharmacySharePercentage = t.IpPharmacySharePercentage,
                IsCurrent = t.IsCurrent,
                RevisionNote = t.RevisionNote,
                CreatedAtUtc = t.CreatedAtUtc
            })
            .ToListAsync();

        return tariffs;
    }

    public async Task<DoctorDto> UpdateDoctor(Guid id, UpdateDoctorRequest request)
    {
        var doctor = await _context.Doctors
            .Include(d => d.Employee)
            .Include(d => d.TariffSchedules.Where(t => t.IsCurrent))
            .Include(d => d.WeeklySchedules)
            .FirstOrDefaultAsync(d => d.Id == id)
            ?? throw AppException.Http(404, new { message = "Doctor not found." });
        RequireDoctorFields(request);

        var changes = new List<object>();
        void Diff(string field, string? from, string? to)
        {
            from = string.IsNullOrWhiteSpace(from) ? "—" : from.Trim();
            to = string.IsNullOrWhiteSpace(to) ? "—" : to.Trim();
            if (from != to) changes.Add(new { field, from, to });
        }
        static string Mask(string? v) => string.IsNullOrWhiteSpace(v) ? "" : v.Length > 4 ? "XXXX " + v[^4..] : v;
        var emp = doctor.Employee;
        if (emp != null)
        {
            Diff("Doctor Name", $"{emp.FirstName} {emp.LastName}".Trim(), $"{(string.IsNullOrWhiteSpace(request.FirstName) ? emp.FirstName : request.FirstName.Trim())} {(request.LastName ?? emp.LastName).Trim()}".Trim());
            Diff("Aadhaar Number", Mask(emp.NationalId), Mask(string.IsNullOrWhiteSpace(request.NationalId) ? emp.NationalId : request.NationalId));
            Diff("PAN Number", emp.PanNumber, string.IsNullOrWhiteSpace(request.PanNumber) ? emp.PanNumber : request.PanNumber!.Trim().ToUpperInvariant());
            Diff("Bank Name", emp.BankName, string.IsNullOrWhiteSpace(request.BankName) ? emp.BankName : request.BankName);
            Diff("Bank Account Number", Mask(emp.BankAccountNumber), Mask(string.IsNullOrWhiteSpace(request.BankAccountNumber) ? emp.BankAccountNumber : request.BankAccountNumber));
            Diff("IFSC Code", emp.BankIfsc, string.IsNullOrWhiteSpace(request.BankIfsc) ? emp.BankIfsc : request.BankIfsc!.Trim().ToUpperInvariant());
            if (request.LicenceFileKeys != null) Diff("Certificates", emp.LicenceFileKeys.Length.ToString(), request.LicenceFileKeys.Length.ToString());
            if (request.CertificateFileKeys != null) Diff("Other Certificates", emp.CertificateFileKeys.Length.ToString(), request.CertificateFileKeys.Length.ToString());
            if (request.BankDetailFileKeys != null) Diff("Bank Details Files", emp.BankDetailFileKeys.Length.ToString(), request.BankDetailFileKeys.Length.ToString());
        }
        Diff("Specialty", doctor.Specialization, request.Specialization);
        Diff("Qualification", doctor.Qualification, request.Qualification);
        Diff("Registration Number", doctor.MedicalCouncilRegNo, request.MedicalCouncilRegNo);
        Diff("Status", doctor.IsActive ? "Active" : "Inactive", request.IsActive ? "Active" : "Inactive");
        var cur = doctor.TariffSchedules.FirstOrDefault(t => t.IsCurrent);
        if (cur != null)
        {
            Diff("OP Consultation Fee", cur.OpConsultationFee.ToString("0.##"), request.OpConsultationFee.ToString("0.##"));
            Diff("IP Consultation Fee", cur.IpVisitFee.ToString("0.##"), request.IpVisitFee.ToString("0.##"));
            Diff("OP Share (%)", (100 - cur.HospitalOpSharePercentage).ToString("0.##"), (100 - request.HospitalOpSharePercentage).ToString("0.##"));
            Diff("IP Share (%)", (100 - cur.HospitalIpSharePercentage).ToString("0.##"), (100 - request.HospitalIpSharePercentage).ToString("0.##"));
            static string N(decimal? v) => v?.ToString("0.##") ?? "";
            Diff("OP Consultation Amount", N(cur.OpConsultationDoctorAmount), N(request.OpConsultationDoctorAmount));
            Diff("IP Consultation Amount", N(cur.IpConsultationDoctorAmount), N(request.IpConsultationDoctorAmount));
            Diff("OP Services Share (%)", N(cur.OpServicesSharePercentage), N(request.OpServicesSharePercentage));
            Diff("IP Services Share (%)", N(cur.IpServicesSharePercentage), N(request.IpServicesSharePercentage));
            Diff("OP Radiology Share (%)", N(cur.OpRadiologySharePercentage), N(request.OpRadiologySharePercentage));
            Diff("IP Radiology Share (%)", N(cur.IpRadiologySharePercentage), N(request.IpRadiologySharePercentage));
            Diff("OP Laboratory Share (%)", N(cur.OpLaboratorySharePercentage), N(request.OpLaboratorySharePercentage));
            Diff("IP Laboratory Share (%)", N(cur.IpLaboratorySharePercentage), N(request.IpLaboratorySharePercentage));
            Diff("OP Pharmacy Share (%)", N(cur.OpPharmacySharePercentage), N(request.OpPharmacySharePercentage));
            Diff("IP Pharmacy Share (%)", N(cur.IpPharmacySharePercentage), N(request.IpPharmacySharePercentage));
        }

        if (doctor.Employee != null)
        {
            if (!string.IsNullOrWhiteSpace(request.FirstName)) doctor.Employee.FirstName = request.FirstName.Trim();
            if (request.LastName != null) doctor.Employee.LastName = request.LastName.Trim();
            if (!string.IsNullOrWhiteSpace(request.Phone)) doctor.Employee.Phone = request.Phone.Trim();
            doctor.Employee.Email = string.IsNullOrWhiteSpace(request.Email) ? doctor.Employee.Email : request.Email.Trim();
            doctor.Employee.IsActive = request.IsActive;
            ApplyIdentity(doctor.Employee, request, doctor.HospitalId);
        }
        doctor.Specialization = request.Specialization.Trim();
        doctor.Qualification = request.Qualification!.Trim();
        doctor.MedicalCouncilRegNo = request.MedicalCouncilRegNo!.Trim();
        doctor.SlotDurationMinutes = request.SlotDurationMinutes;
        doctor.IsActive = request.IsActive;

        if (request.Schedules != null)
        {
            foreach (var old in doctor.WeeklySchedules.Where(w => w.IsActive)) old.IsActive = false;
            foreach (var slot in request.Schedules)
            {
                if (slot.EndTime <= slot.StartTime)
                    throw AppException.Http(400, new { message = "Each working period must end after it starts." });
                doctor.WeeklySchedules.Add(new DoctorWeeklySchedule
                {
                    Id = Guid.NewGuid(), HospitalId = doctor.HospitalId, DoctorId = doctor.Id, DayOfWeek = slot.DayOfWeek,
                    StartTime = slot.StartTime, EndTime = slot.EndTime, MaxTokens = slot.MaxTokens, RoomNumber = slot.RoomNumber, IsActive = true
                });
            }
        }
        if (changes.Count > 0) RecordHistory(doctor.HospitalId, doctor.Id, "doctor.updated", changes);
        await _context.SaveChangesAsync();

        var current = doctor.TariffSchedules.FirstOrDefault(t => t.IsCurrent);
        var feesChanged = current == null
            || current.OpConsultationFee != request.OpConsultationFee || current.IpVisitFee != request.IpVisitFee
            || current.EmergencyFee != request.EmergencyFee
            || current.HospitalOpSharePercentage != request.HospitalOpSharePercentage
            || current.HospitalIpSharePercentage != request.HospitalIpSharePercentage
            || current.HospitalDiagnosticSharePercentage != request.HospitalDiagnosticSharePercentage
            || current.HospitalPharmacySharePercentage != request.HospitalPharmacySharePercentage
            || !FeeShare.Same(current, request);
        if (feesChanged)
        {
            var tariffRequest = new UpdateDoctorTariffRequest
            {
                EffectiveFromDate = DateOnly.FromDateTime(DateTime.UtcNow),
                OpConsultationFee = request.OpConsultationFee, IpVisitFee = request.IpVisitFee, EmergencyFee = request.EmergencyFee,
                HospitalOpSharePercentage = request.HospitalOpSharePercentage, HospitalIpSharePercentage = request.HospitalIpSharePercentage,
                HospitalDiagnosticSharePercentage = request.HospitalDiagnosticSharePercentage,
                HospitalPharmacySharePercentage = request.HospitalPharmacySharePercentage,
                RevisionNote = "Updated from doctor settings"
            };
            FeeShare.Copy(request, tariffRequest);
            await UpdateTariff(id, tariffRequest);
        }
        return (await GetDoctors()).Single(d => d.Id == id);
    }

    private void RecordHistory(Guid hospitalId, Guid doctorId, string action, List<object>? changes)
    {
        _context.AuditEvents.Add(new AuditEvent
        {
            HospitalId = hospitalId, ActorUserId = _currentUserService.UserId, Action = action, EntityType = "Doctor",
            EntityId = doctorId.ToString(), OccurredAtUtc = DateTime.UtcNow,
            DetailsJson = System.Text.Json.JsonSerializer.Serialize(new { by = _currentUserService.Username, changes = changes ?? new List<object>() })
        });
    }

    private static void RequireDoctorFields(CreateDoctorRequest r)
    {
        static bool Blank(string? v) => string.IsNullOrWhiteSpace(v);
        void Fail(string m) => throw AppException.Http(400, new { code = "VALIDATION_FAILED", message = m });
        if (Blank(r.FirstName) || r.FirstName!.Trim().Length < 2) Fail("Doctor name is required (at least 2 characters).");
        if (Blank(r.Specialization)) Fail("Specialty is required.");
        if (Blank(r.Qualification) || r.Qualification!.Trim().Length < 2 || r.Qualification.Trim().Length > 150) Fail("Qualification is required (2 to 150 characters, for example MBBS, MD).");
        if (Blank(r.MedicalCouncilRegNo) || !System.Text.RegularExpressions.Regex.IsMatch(r.MedicalCouncilRegNo!.Trim(), "^[A-Za-z0-9][A-Za-z0-9/ .-]{2,49}$")) Fail("Registration number is required (3 to 50 letters, digits, / - . or spaces).");
        if (r.SlotDurationMinutes is < 5 or > 120) Fail("Slot length must be 5 to 120 minutes.");
        if (r.OpConsultationFee < 0 || r.IpVisitFee < 0) Fail("OP and IP consultation fees are required and cannot be negative.");
        foreach (var share in new[] { r.HospitalOpSharePercentage, r.HospitalIpSharePercentage, r.HospitalDiagnosticSharePercentage, r.HospitalPharmacySharePercentage })
            if (share is < 0 or > 100) Fail("Shares must each be between 0 and 100%.");
        var hospitalOp = r.HospitalOpSharePercentage;
        var hospitalIp = r.HospitalIpSharePercentage;
        FeeShare.Apply(r, r.OpConsultationFee, r.IpVisitFee, ref hospitalOp, ref hospitalIp);
        r.HospitalOpSharePercentage = hospitalOp;
        r.HospitalIpSharePercentage = hospitalIp;
        if (r.Schedules != null)
        {
            if (r.Schedules.Count == 0) Fail("Working hours are required.");
            if (r.Schedules.Any(s => s.EndTime <= s.StartTime)) Fail("Working hours: the 'until' time must be after the 'from' time.");
        }
        if (Blank(r.NationalId) || !System.Text.RegularExpressions.Regex.IsMatch(r.NationalId!.Trim(), "^[0-9]{12}$")) Fail("Aadhaar is required (12 digits).");
        if (Blank(r.PanNumber) || !System.Text.RegularExpressions.Regex.IsMatch(r.PanNumber!.Trim().ToUpperInvariant(), "^[A-Z]{5}[0-9]{4}[A-Z]$")) Fail("PAN is required (format ABCDE1234F).");
        if (Blank(r.BankName)) Fail("Bank name is required.");
        if (Blank(r.BankAccountNumber) || !System.Text.RegularExpressions.Regex.IsMatch(r.BankAccountNumber!.Trim(), "^[0-9]{9,18}$")) Fail("Bank account number is required (9–18 digits).");
        if (Blank(r.BankIfsc) || !System.Text.RegularExpressions.Regex.IsMatch(r.BankIfsc!.Trim().ToUpperInvariant(), "^[A-Z]{4}0[A-Z0-9]{6}$")) Fail("IFSC is required (format ABCD0123456: 4 letters, 0, then 6 letters/digits).");
        if (r.LicenceFileKeys == null || r.LicenceFileKeys.Length == 0) Fail("Upload at least one certificate.");
    }

    private static void ApplyIdentity(Employee employee, CreateDoctorRequest request, Guid hospitalId)
    {
        static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        var nationalId = Clean(request.NationalId);
        var pan = Clean(request.PanNumber)?.ToUpperInvariant();
        var ifsc = Clean(request.BankIfsc)?.ToUpperInvariant();
        if (nationalId != null && !System.Text.RegularExpressions.Regex.IsMatch(nationalId, "^[0-9]{12}$"))
            throw AppException.Http(400, new { message = "Aadhaar must contain 12 digits." });
        if (pan != null && !System.Text.RegularExpressions.Regex.IsMatch(pan, "^[A-Z]{5}[0-9]{4}[A-Z]$"))
            throw AppException.Http(400, new { message = "Invalid PAN format." });
        if (ifsc != null && !System.Text.RegularExpressions.Regex.IsMatch(ifsc, "^[A-Z]{4}0[A-Z0-9]{6}$"))
            throw AppException.Http(400, new { message = "Invalid IFSC format." });
        var keys = request.LicenceFileKeys ?? employee.LicenceFileKeys;
        if (keys.Length > 20 || keys.Any(k => string.IsNullOrWhiteSpace(k) || k.Contains("..") || !k.StartsWith($"h_{hospitalId}/", StringComparison.Ordinal)))
            throw AppException.Http(400, new { message = "Licence files must be this hospital's uploaded files (maximum 20)." });
        if (keys.Any(k => !employee.LicenceFileKeys.Contains(k) && !k.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)))
            throw AppException.Http(400, new { message = "Doctor licences must be PDF files only." });
        employee.NationalId = nationalId ?? employee.NationalId;
        employee.PanNumber = pan ?? employee.PanNumber;
        employee.BankName = Clean(request.BankName) ?? employee.BankName;
        employee.BankAccountNumber = Clean(request.BankAccountNumber) ?? employee.BankAccountNumber;
        employee.BankIfsc = ifsc ?? employee.BankIfsc;
        employee.LicenceFileKeys = keys;
        employee.CertificateFileKeys = CheckExtraFiles(request.CertificateFileKeys, employee.CertificateFileKeys, hospitalId, "Certificate");
        employee.BankDetailFileKeys = CheckExtraFiles(request.BankDetailFileKeys, employee.BankDetailFileKeys, hospitalId, "Bank detail");
    }

    // Optional uploads: this hospital's stored files only, PDF or image, at most 20. Null keeps what is stored.
    private static string[] CheckExtraFiles(string[]? requested, string[] stored, Guid hospitalId, string what)
    {
        if (requested == null) return stored;
        if (requested.Length > 20 || requested.Any(k => string.IsNullOrWhiteSpace(k) || k.Contains("..") || !k.StartsWith($"h_{hospitalId}/", StringComparison.Ordinal)))
            throw AppException.Http(400, new { message = $"{what} files must be this hospital's uploaded files (maximum 20)." });
        var allowed = new[] { ".pdf", ".png", ".jpg", ".jpeg", ".webp", ".gif" };
        if (requested.Any(k => !stored.Contains(k) && !allowed.Contains(System.IO.Path.GetExtension(k).ToLowerInvariant())))
            throw AppException.Http(400, new { message = $"{what} files must be PDF or image files." });
        return requested;
    }
}
