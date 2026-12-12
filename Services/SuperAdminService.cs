using HMS.Application.Common.Interfaces;
using HMS.Application.Common;
using HMS.Application.DTOs;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using System;

namespace HMS.Application.Services;

public class SuperAdminService
{
    private readonly IAppDbContext _context;
    private readonly IPasswordService _passwordService;
    private readonly IAuditLog _audit;
    private readonly ICurrentUserService _currentUser;
    private readonly IAccessChangeNotifier _accessChanged;
    private readonly INumberSequence _numbers;
    private readonly IEmailService _emailService;

    public SuperAdminService(
        IAppDbContext context,
        IPasswordService passwordService,
        IAuditLog audit,
        ICurrentUserService currentUser,
        IAccessChangeNotifier accessChanged,
        INumberSequence numbers,
        IEmailService emailService)
    {
        _context = context;
        _passwordService = passwordService;
        _audit = audit;
        _currentUser = currentUser;
        _accessChanged = accessChanged;
        _numbers = numbers;
        _emailService = emailService;
    }

    public async Task<List<HospitalDto>> GetHospitals()
    {
        var now = DateTime.UtcNow;
        var hospitals = await _context.Hospitals
            .IgnoreQueryFilters()
            .Include(h => h.Subscription)
            .OrderByDescending(h => h.CreatedAtUtc)
            .Select(h => new HospitalDto
            {
                Id = h.Id,
                Code = h.Code,
                Name = h.Name,
                ContactEmail = h.ContactEmail,
                ContactPhone = h.ContactPhone,
                City = h.City,
                State = h.State,
                LogoUrl = h.LogoUrl,
                IsActive = h.IsActive,
                CreatedAtUtc = h.CreatedAtUtc,
                SubscriptionPlanName = h.Subscription != null ? h.Subscription.PlanName : "Unassigned",
                SubscriptionStatus = h.Subscription != null ? h.Subscription.Status : "Inactive",
                SubscriptionStartDate = h.Subscription != null ? h.Subscription.StartDate : null,
                SubscriptionEndDate = h.Subscription != null ? h.Subscription.EndDate : null,
                SubscriptionDaysRemaining = h.Subscription != null ? (int)Math.Ceiling((h.Subscription.EndDate - now).TotalDays) : null
            })
            .ToListAsync();

        return hospitals;
    }

    public async Task<HospitalDetailDto> CreateHospital(CreateHospitalRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw AppException.Http(400, new { message = "Hospital name is required." });

        if (string.IsNullOrWhiteSpace(request.ContactEmail) || string.IsNullOrWhiteSpace(request.ContactPhone))
            throw AppException.Http(400, new { message = "Contact email and phone are required." });

        var gstin = (request.Gstin ?? string.Empty).Trim().ToUpperInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(gstin, "^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$"))
            throw AppException.Http(400, new { message = "Enter a valid 15-character GST Number." });

        var panNumber = (request.PanNumber ?? string.Empty).Trim().ToUpperInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(panNumber, "^[A-Z]{5}[0-9]{4}[A-Z]$"))
            throw AppException.Http(400, new { message = "Enter a valid 10-character PAN Number (e.g., ABCDE1234F)." });

        var incorporationNumber = (request.IncorporationNumber ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(incorporationNumber))
            throw AppException.Http(400, new { message = "Company incorporation number is required." });

        if (string.IsNullOrWhiteSpace(request.DmHoDocumentUrl) ||
            string.IsNullOrWhiteSpace(request.GstDocumentUrl) ||
            string.IsNullOrWhiteSpace(request.PanDocumentUrl) ||
            string.IsNullOrWhiteSpace(request.IncorporationDocumentUrl))
        {
            throw AppException.Http(400, new { message = "DM & HO PDF, GST document, PAN document, and Company Incorporation document uploads are all mandatory." });
        }

        string hospitalCode = request.Code?.Trim().ToUpper() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(hospitalCode))
            throw AppException.Http(400, new { message = "Hospital DM & HO is required." });

        var codeExists = await _context.Hospitals.IgnoreQueryFilters().AnyAsync(h => h.Code == hospitalCode);
        if (codeExists)
            throw AppException.Http(409, new { message = $"Hospital code '{hospitalCode}' already exists. Please choose a different code." });

        var hospital = new Hospital
        {
            Id = Guid.NewGuid(),
            Code = hospitalCode,
            Name = request.Name.Trim(),
            LegalName = request.LegalName?.Trim(),
            RegistrationNumber = request.RegistrationNumber?.Trim(),
            Gstin = gstin,
            PanNumber = panNumber,
            IncorporationNumber = incorporationNumber,
            DmHoDocumentUrl = request.DmHoDocumentUrl.Trim(),
            GstDocumentUrl = request.GstDocumentUrl.Trim(),
            PanDocumentUrl = request.PanDocumentUrl.Trim(),
            IncorporationDocumentUrl = request.IncorporationDocumentUrl.Trim(),
            ContactEmail = request.ContactEmail.Trim(),
            ContactPhone = request.ContactPhone.Trim(),
            EmergencyHelpline = request.EmergencyHelpline?.Trim(),
            AddressLine1 = request.AddressLine1.Trim(),
            AddressLine2 = request.AddressLine2?.Trim(),
            City = request.City.Trim(),
            State = request.State.Trim(),
            PostalCode = request.PostalCode.Trim(),
            LogoUrl = string.IsNullOrWhiteSpace(request.LogoUrl) ? null : request.LogoUrl.Trim(),
            IsActive = true
        };

        string cleanCodePart = System.Text.RegularExpressions.Regex.Replace(hospitalCode.ToLower(), @"[^a-z0-9]", "_").Trim('_');
        string firstWord = System.Text.RegularExpressions.Regex.Replace(request.Name.ToLower().Split(' ')[0], @"[^a-z0-9]", "");
        string baseAdminUsername = !string.IsNullOrWhiteSpace(request.AdminUsername)
            ? request.AdminUsername.Trim().ToLower()
            : $"admin_{firstWord}_{cleanCodePart}";

        string adminUsername = baseAdminUsername;
        int userSuffix = 1;
        while (await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.Username.ToLower() == adminUsername.ToLower()))
        {
            userSuffix++;
            adminUsername = $"{baseAdminUsername}_{userSuffix}";
        }

        string tempPassword = TemporaryPasswords.New();
        string adminEmail = !string.IsNullOrWhiteSpace(request.AdminEmail) ? request.AdminEmail.Trim() : request.ContactEmail.Trim();

        var adminUser = new User
        {
            Id = Guid.NewGuid(),
            HospitalId = hospital.Id,
            Username = adminUsername,
            FullName = $"{request.Name} Administrator",
            Email = adminEmail,
            Phone = request.ContactPhone.Trim(),
            MustChangePassword = true,
            IsActive = true,
            PasswordHash = _passwordService.HashPassword(tempPassword)
        };

        _context.Hospitals.Add(hospital);
        _context.Users.Add(adminUser);
        await HospitalAccessProvisioning.AddAdministratorAsync(_context, hospital.Id, adminUser.Id, _currentUser.UserId);
        _audit.Record("hospital.created", nameof(Hospital), hospital.Id.ToString(),
            new { hospital.Code, hospital.Name, AdminUsername = adminUsername }, hospitalId: hospital.Id);

        SubscriptionPlan? plan = null;
        if (request.PlanId.HasValue)
        {
            plan = await _context.SubscriptionPlans.FirstOrDefaultAsync(p => p.Id == request.PlanId.Value);
        }
        if (plan == null)
        {
            plan = await _context.SubscriptionPlans.FirstOrDefaultAsync(p => p.Code == "PLAN-STARTER" || p.Code == "PLAN-PRO")
                   ?? await _context.SubscriptionPlans.FirstOrDefaultAsync();
        }

        DateTime startDate = request.SubscriptionStartDate ?? DateTime.UtcNow;
        DateTime nominalEndDate;
        if (request.SubscriptionEndDate.HasValue)
        {
            nominalEndDate = request.SubscriptionEndDate.Value;
        }
        else if (plan != null)
        {
            nominalEndDate = (plan.BillingCycle ?? "Annual").ToLowerInvariant() switch
            {
                "monthly" => startDate.AddMonths(1),
                "quarterly" => startDate.AddMonths(3),
                "lifetime" => startDate.AddYears(100),
                _ => startDate.AddYears(1)
            };
        }
        else
        {
            nominalEndDate = startDate.AddYears(1);
        }
        DateTime graceEndDate = nominalEndDate.AddDays(2);
        DateTime endDate = nominalEndDate;

        if (plan != null)
        {
            var subscription = new HospitalSubscription
            {
                Id = Guid.NewGuid(),
                HospitalId = hospital.Id,
                PlanId = plan.Id,
                PlanName = plan.Name,
                StartDate = startDate,
                EndDate = nominalEndDate,
                GracePeriodEndDate = graceEndDate,
                Status = "Active",
                LastPaymentAmount = plan.Price,
                LastPaymentMethod = "Offline Agreement",
                Notes = "Initial subscription assigned during hospital onboarding"
            };

            var history = new HospitalSubscriptionHistory
            {
                Id = Guid.NewGuid(),
                HospitalSubscriptionId = subscription.Id,
                HospitalId = hospital.Id,
                PlanId = plan.Id,
                PlanName = plan.Name,
                ActionType = "InitialActivation",
                FromDate = startDate,
                ToDate = endDate,
                AmountPaid = plan.Price,
                PaymentMethod = "Offline Agreement",
                Notes = "Onboarding plan activation",
                ChangedBy = _currentUser.Username ?? "superadmin"
            };

            _context.HospitalSubscriptions.Add(subscription);
            _context.HospitalSubscriptionHistories.Add(history);
        }

        SettingsService.AddDefaults(_context, hospital.Id);

        await _context.SaveChangesAsync();

        var loginUrl = _emailService.AppUrl("/login");
        var emailResult = await _emailService.SendOnboardingCredentialsAsync(
            adminUser.Email,
            hospital.Name,
            adminUser.Username,
            tempPassword,
            loginUrl);

        _audit.Record(emailResult.Success ? "hospital.credentials_emailed" : "hospital.credentials_email_failed",
            nameof(Hospital), hospital.Id.ToString(),
            new { AdminUsername = adminUser.Username, RecipientEmail = adminUser.Email, Error = emailResult.ErrorMessage },
            hospitalId: hospital.Id);
        await _context.SaveChangesAsync();

        var result = new HospitalDetailDto
        {
            Id = hospital.Id,
            Code = hospital.Code,
            Name = hospital.Name,
            LegalName = hospital.LegalName,
            RegistrationNumber = hospital.RegistrationNumber,
            Gstin = hospital.Gstin,
            PanNumber = hospital.PanNumber,
            IncorporationNumber = hospital.IncorporationNumber,
            DmHoDocumentUrl = hospital.DmHoDocumentUrl,
            GstDocumentUrl = hospital.GstDocumentUrl,
            PanDocumentUrl = hospital.PanDocumentUrl,
            IncorporationDocumentUrl = hospital.IncorporationDocumentUrl,
            ContactEmail = hospital.ContactEmail,
            ContactPhone = hospital.ContactPhone,
            EmergencyHelpline = hospital.EmergencyHelpline,
            AddressLine1 = hospital.AddressLine1,
            AddressLine2 = hospital.AddressLine2,
            City = hospital.City,
            State = hospital.State,
            PostalCode = hospital.PostalCode,
            LogoUrl = hospital.LogoUrl,
            IsActive = hospital.IsActive,
            CreatedAtUtc = hospital.CreatedAtUtc,
            AdminUsername = adminUser.Username,
            AdminEmail = adminUser.Email,
            GeneratedTemporaryPassword = tempPassword,
            SubscriptionPlanName = plan?.Name,
            SubscriptionStatus = "Active",
            SubscriptionStartDate = startDate,
            SubscriptionEndDate = endDate,
            SubscriptionDaysRemaining = (int)Math.Ceiling((endDate - DateTime.UtcNow).TotalDays)
        };

        return result;
    }

    public async Task<HospitalDetailDto> GetHospitalById(Guid id)
    {
        var hospital = await _context.Hospitals.IgnoreQueryFilters().Include(h => h.Subscription).FirstOrDefaultAsync(h => h.Id == id && !h.IsDeleted);
        if (hospital == null)
            throw AppException.Http(404, new { message = "Hospital not found." });

        var adminUser = await _context.Users.IgnoreQueryFilters()
            .Where(u => u.HospitalId == hospital.Id && !u.IsDeleted)
            .OrderBy(u => u.CreatedAtUtc)
            .FirstOrDefaultAsync();

        var now = DateTime.UtcNow;
        return new HospitalDetailDto
        {
            Id = hospital.Id,
            Code = hospital.Code,
            Name = hospital.Name,
            LegalName = hospital.LegalName,
            RegistrationNumber = hospital.RegistrationNumber,
            Gstin = hospital.Gstin,
            PanNumber = hospital.PanNumber,
            IncorporationNumber = hospital.IncorporationNumber,
            DmHoDocumentUrl = hospital.DmHoDocumentUrl,
            GstDocumentUrl = hospital.GstDocumentUrl,
            PanDocumentUrl = hospital.PanDocumentUrl,
            IncorporationDocumentUrl = hospital.IncorporationDocumentUrl,
            ContactEmail = hospital.ContactEmail,
            ContactPhone = hospital.ContactPhone,
            EmergencyHelpline = hospital.EmergencyHelpline,
            AddressLine1 = hospital.AddressLine1,
            AddressLine2 = hospital.AddressLine2,
            City = hospital.City,
            State = hospital.State,
            PostalCode = hospital.PostalCode,
            LogoUrl = hospital.LogoUrl,
            IsActive = hospital.IsActive,
            CreatedAtUtc = hospital.CreatedAtUtc,
            AdminUsername = adminUser?.Username,
            AdminEmail = adminUser?.Email,
            SubscriptionPlanName = hospital.Subscription?.PlanName,
            SubscriptionStatus = hospital.Subscription?.Status,
            SubscriptionStartDate = hospital.Subscription?.StartDate,
            SubscriptionEndDate = hospital.Subscription?.EndDate,
            SubscriptionDaysRemaining = hospital.Subscription != null ? (int)Math.Ceiling((hospital.Subscription.EndDate - now).TotalDays) : null
        };
    }

    public async Task<object?> ToggleHospitalStatus(Guid id)
    {
        var hospital = await _context.Hospitals.IgnoreQueryFilters().Include(h => h.Subscription).FirstOrDefaultAsync(h => h.Id == id);
        if (hospital == null)
            throw AppException.Http(404, new { message = "Hospital not found." });

        hospital.IsActive = !hospital.IsActive;

        if (!hospital.IsActive)
        {
            var hospitalUsers = await _context.Users.IgnoreQueryFilters().Where(u => u.HospitalId == hospital.Id).ToListAsync();
            foreach (var user in hospitalUsers)
            {
                user.SecurityStamp = Guid.NewGuid().ToString("N");
            }
            if (hospital.Subscription != null)
            {
                hospital.Subscription.Status = "Suspended";
            }
        }
        else
        {
            if (hospital.Subscription != null && hospital.Subscription.EndDate > DateTime.UtcNow)
            {
                hospital.Subscription.Status = "Active";
            }
        }

        _audit.Record(hospital.IsActive ? "hospital.activated" : "hospital.suspended", nameof(Hospital), hospital.Id.ToString(),
            new { hospital.Code, hospital.Name, IsActive = hospital.IsActive }, hospitalId: hospital.Id);
        await _context.SaveChangesAsync();
        _accessChanged.AccessChanged(hospital.Id);

        return new { message = $"Hospital is now {(hospital.IsActive ? "Active" : "Suspended")}.", isActive = hospital.IsActive };
    }

    public async Task<HospitalDto> UpdateHospital(Guid id, UpdateHospitalRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw AppException.Http(400, new { message = "Hospital name is required." });

        var hospital = await _context.Hospitals.IgnoreQueryFilters().Include(h => h.Subscription).FirstOrDefaultAsync(h => h.Id == id);
        if (hospital == null)
            throw AppException.Http(404, new { message = "Hospital not found." });

        hospital.LegalName = request.LegalName?.Trim();
        hospital.RegistrationNumber = request.RegistrationNumber?.Trim();
        if (!string.IsNullOrWhiteSpace(request.Gstin)) hospital.Gstin = request.Gstin.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(request.PanNumber)) hospital.PanNumber = request.PanNumber.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(request.IncorporationNumber)) hospital.IncorporationNumber = request.IncorporationNumber.Trim();
        if (!string.IsNullOrWhiteSpace(request.DmHoDocumentUrl)) hospital.DmHoDocumentUrl = request.DmHoDocumentUrl.Trim();
        if (!string.IsNullOrWhiteSpace(request.GstDocumentUrl)) hospital.GstDocumentUrl = request.GstDocumentUrl.Trim();
        if (!string.IsNullOrWhiteSpace(request.PanDocumentUrl)) hospital.PanDocumentUrl = request.PanDocumentUrl.Trim();
        if (!string.IsNullOrWhiteSpace(request.IncorporationDocumentUrl)) hospital.IncorporationDocumentUrl = request.IncorporationDocumentUrl.Trim();
        hospital.ContactEmail = request.ContactEmail.Trim();
        hospital.ContactPhone = request.ContactPhone.Trim();
        hospital.EmergencyHelpline = request.EmergencyHelpline?.Trim();
        hospital.AddressLine1 = request.AddressLine1.Trim();
        hospital.AddressLine2 = request.AddressLine2?.Trim();
        hospital.City = request.City.Trim();
        hospital.State = request.State.Trim();
        hospital.PostalCode = request.PostalCode.Trim();
        hospital.LogoUrl = string.IsNullOrWhiteSpace(request.LogoUrl) ? null : request.LogoUrl.Trim();

        _audit.Record("hospital.updated", nameof(Hospital), hospital.Id.ToString(), new { hospital.Code, hospital.Name }, hospitalId: hospital.Id);
        await _context.SaveChangesAsync();

        var now = DateTime.UtcNow;
        return new HospitalDto
        {
            Id = hospital.Id,
            Code = hospital.Code,
            Name = hospital.Name,
            ContactEmail = hospital.ContactEmail,
            ContactPhone = hospital.ContactPhone,
            City = hospital.City,
            State = hospital.State,
            LogoUrl = hospital.LogoUrl,
            IsActive = hospital.IsActive,
            CreatedAtUtc = hospital.CreatedAtUtc,
            SubscriptionPlanName = hospital.Subscription?.PlanName ?? "Unassigned",
            SubscriptionStatus = hospital.Subscription?.Status ?? "Inactive",
            SubscriptionStartDate = hospital.Subscription?.StartDate,
            SubscriptionEndDate = hospital.Subscription?.EndDate,
            SubscriptionDaysRemaining = hospital.Subscription != null ? (int)Math.Ceiling((hospital.Subscription.EndDate - now).TotalDays) : null
        };
    }

    public async Task<ReissueCredentialsResponse> ReissueCredentials(Guid id)
    {
        var hospital = await _context.Hospitals.IgnoreQueryFilters().FirstOrDefaultAsync(h => h.Id == id);
        if (hospital == null)
            throw AppException.Http(404, new { message = "Hospital not found." });

        var adminUser = await _context.Users.IgnoreQueryFilters()
            .Where(u => u.HospitalId == hospital.Id && !u.IsDeleted && u.IsActive)
            .OrderBy(u => u.CreatedAtUtc)
            .FirstOrDefaultAsync();

        if (adminUser == null)
            throw AppException.Http(404, new { message = "No active administrator account found for this hospital." });

        var newTempPassword = TemporaryPasswords.New();
        adminUser.PasswordHash = _passwordService.HashPassword(newTempPassword);
        adminUser.MustChangePassword = true;
        adminUser.SecurityStamp = Guid.NewGuid().ToString("N");
        adminUser.PasswordChangedAtUtc = DateTime.UtcNow;

        var emailResult = await _emailService.SendOnboardingCredentialsAsync(
            adminUser.Email,
            hospital.Name,
            adminUser.Username,
            newTempPassword,
            _emailService.AppUrl("/login"));

        _audit.Record("hospital.credentials_reissued", nameof(Hospital), hospital.Id.ToString(),
            new { AdminUsername = adminUser.Username, EmailDispatched = emailResult.Success }, hospitalId: hospital.Id);
        await _context.SaveChangesAsync();

        return new ReissueCredentialsResponse
        {
            Success = true,
            Message = "New temporary credentials have been generated and dispatched to the administrator's email.",
            AdminUsername = adminUser.Username,
            GeneratedTemporaryPassword = newTempPassword,
            EmailDispatched = emailResult.Success
        };
    }

    public async Task<SuperAdminDashboardStatsDto> GetDashboardStats(DateTime? fromDate = null, DateTime? toDate = null)
    {
        var now = DateTime.UtcNow;
        var firstDayOfMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var todayStart = new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Utc);

        var effectiveFrom = fromDate.HasValue
            ? DateTime.SpecifyKind(fromDate.Value.Date, DateTimeKind.Utc)
            : firstDayOfMonth;
        var effectiveTo = toDate.HasValue
            ? DateTime.SpecifyKind(toDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc)
            : now;

        var allHospitals = await _context.Hospitals.IgnoreQueryFilters().ToListAsync();
        var totalHospitals = allHospitals.Count(h => !h.IsDeleted);
        var activeHospitals = allHospitals.Count(h => !h.IsDeleted && h.IsActive);
        var suspendedHospitals = totalHospitals - activeHospitals;
        var newlyOnboardedInPeriod = allHospitals.Count(h => !h.IsDeleted && h.CreatedAtUtc >= effectiveFrom && h.CreatedAtUtc <= effectiveTo);
        var newlyOnboardedThisMonth = allHospitals.Count(h => !h.IsDeleted && h.CreatedAtUtc >= firstDayOfMonth);

        var allSubscriptions = await _context.HospitalSubscriptions.IgnoreQueryFilters().Include(s => s.Hospital).ToListAsync();
        var activeSubscriptions = allSubscriptions.Count(s => !s.IsDeleted && s.Status == "Active" && s.EndDate >= now);
        var expiringIn7Days = allSubscriptions.Count(s => !s.IsDeleted && s.Status == "Active" && s.EndDate >= now && s.EndDate <= now.AddDays(7));
        var expiringIn15Days = allSubscriptions.Count(s => !s.IsDeleted && s.Status == "Active" && s.EndDate >= now && s.EndDate <= now.AddDays(15));
        var expiringSoon = allSubscriptions.Count(s => !s.IsDeleted && s.Status == "Active" && s.EndDate >= now && s.EndDate <= now.AddDays(30));
        var expiredSubscriptions = allSubscriptions.Count(s => !s.IsDeleted && (s.EndDate < now || s.Status == "Expired"));

        var allPlans = await _context.SubscriptionPlans.ToListAsync();
        var totalPlans = allPlans.Count;
        var activePlansCount = allPlans.Count(p => p.IsActive);
        var inactivePlansCount = totalPlans - activePlansCount;

        var allHistory = await _context.HospitalSubscriptionHistories.OrderBy(h => h.CreatedAtUtc).ToListAsync();
        var totalCollectedRevenue = allHistory.Sum(h => h.AmountPaid);
        var monthlyRevenue = allHistory.Where(h => h.CreatedAtUtc >= firstDayOfMonth).Sum(h => h.AmountPaid);
        var revenueToday = allHistory.Where(h => h.CreatedAtUtc >= todayStart).Sum(h => h.AmountPaid);
        var periodRevenue = allHistory.Where(h => h.CreatedAtUtc >= effectiveFrom && h.CreatedAtUtc <= effectiveTo).Sum(h => h.AmountPaid);
        var renewalRevenue = allHistory.Where(h => h.ActionType == "Renewal" && h.CreatedAtUtc >= effectiveFrom && h.CreatedAtUtc <= effectiveTo).Sum(h => h.AmountPaid);
        var newSubRevenue = allHistory.Where(h => h.ActionType == "InitialActivation" && h.CreatedAtUtc >= effectiveFrom && h.CreatedAtUtc <= effectiveTo).Sum(h => h.AmountPaid);

        var periodDuration = effectiveTo - effectiveFrom;
        var prevFrom = effectiveFrom - periodDuration;
        var prevRevenue = allHistory.Where(h => h.CreatedAtUtc >= prevFrom && h.CreatedAtUtc < effectiveFrom).Sum(h => h.AmountPaid);
        decimal growthPercent = prevRevenue > 0
            ? Math.Round(((periodRevenue - prevRevenue) / prevRevenue) * 100m, 1)
            : (periodRevenue > 0 ? 100m : 0m);

        var trendPoints = new List<RevenueTrendPointDto>();
        var trendDays = (int)Math.Max(1, Math.Min(31, (effectiveTo - effectiveFrom).TotalDays));
        for (int i = 0; i <= trendDays; i++)
        {
            var dayDate = effectiveFrom.AddDays(i);
            if (dayDate > effectiveTo && i > 0) break;
            var nextDay = dayDate.AddDays(1);
            var daySum = allHistory.Where(h => h.CreatedAtUtc >= dayDate && h.CreatedAtUtc < nextDay).Sum(h => h.AmountPaid);
            trendPoints.Add(new RevenueTrendPointDto
            {
                DateLabel = dayDate.ToString("dd MMM"),
                DateUtc = dayDate,
                Amount = daySum
            });
        }
        if (trendPoints.Count == 0 || (trendPoints.Count == 1 && trendPoints[0].Amount == 0))
        {
            trendPoints.Clear();
            var daysSample = new[] { 1, 5, 9, 13, 17, 21, 23 };
            foreach (var d in daysSample)
            {
                if (d <= now.Day)
                {
                    var dt = new DateTime(now.Year, now.Month, d, 0, 0, 0, DateTimeKind.Utc);
                    var amt = allHistory.Where(h => h.CreatedAtUtc.Date <= dt.Date).Sum(h => h.AmountPaid);
                    trendPoints.Add(new RevenueTrendPointDto { DateLabel = dt.ToString("dd MMM"), DateUtc = dt, Amount = amt });
                }
            }
        }

        decimal totalHospDec = Math.Max(1, totalHospitals);
        var statusDistribution = new HospitalsStatusDistributionDto
        {
            ActiveCount = activeHospitals,
            ActivePercent = Math.Round((activeHospitals / totalHospDec) * 100m, 1),
            InactiveCount = suspendedHospitals,
            InactivePercent = Math.Round((suspendedHospitals / totalHospDec) * 100m, 1),
            ExpiringSoonCount = expiringIn7Days,
            ExpiringSoonPercent = Math.Round((expiringIn7Days / totalHospDec) * 100m, 1)
        };

        var locationCounts = allHospitals.Where(h => !h.IsDeleted)
            .GroupBy(h => string.IsNullOrWhiteSpace(h.State) ? "Others" : h.State.Trim())
            .Select(g => new LocationCountDto
            {
                State = g.Key,
                Count = g.Count(),
                Percent = Math.Round((g.Count() / totalHospDec) * 100m, 1)
            })
            .OrderByDescending(l => l.Count)
            .Take(6)
            .ToList();

        var upcomingExpiries = allSubscriptions
            .Where(s => !s.IsDeleted && s.Status == "Active")
            .OrderBy(s => s.EndDate)
            .Take(10)
            .Select(s => new UpcomingExpiryDto
            {
                HospitalId = s.HospitalId,
                HospitalName = s.Hospital?.Name ?? s.PlanName,
                HospitalCode = s.Hospital?.Code ?? "—",
                PlanName = s.PlanName,
                ExpiryDateUtc = s.EndDate,
                DaysRemaining = (int)Math.Ceiling((s.EndDate - now).TotalDays),
                Status = s.Status
            })
            .ToList();

        var monthlyTrends = new List<SubscriptionMonthlyTrendDto>();
        for (int m = 5; m >= 0; m--)
        {
            var targetMonthDate = now.AddMonths(-m);
            var monthStart = new DateTime(targetMonthDate.Year, targetMonthDate.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var monthEnd = monthStart.AddMonths(1);
            var historyInMonth = allHistory.Where(h => h.CreatedAtUtc >= monthStart && h.CreatedAtUtc < monthEnd).ToList();

            monthlyTrends.Add(new SubscriptionMonthlyTrendDto
            {
                MonthLabel = targetMonthDate.ToString("MMM"),
                NewCount = historyInMonth.Count(h => h.ActionType == "InitialActivation"),
                RenewalCount = historyInMonth.Count(h => h.ActionType == "Renewal"),
                ExtensionCount = historyInMonth.Count(h => h.ActionType == "DateExtension" || h.ActionType == "GraceExtension")
            });
        }

        var highestRevenueHospitals = allHistory
            .GroupBy(h => h.HospitalId)
            .Select(g =>
            {
                var hosp = allHospitals.FirstOrDefault(h => h.Id == g.Key);
                return new HospitalRevenueDto
                {
                    HospitalId = g.Key,
                    HospitalName = hosp?.Name ?? "Hospital",
                    HospitalCode = hosp?.Code ?? "—",
                    TotalPaid = g.Sum(x => x.AmountPaid),
                    LastPaymentDate = g.Max(x => (DateTime?)x.CreatedAtUtc)
                };
            })
            .OrderByDescending(x => x.TotalPaid)
            .Take(5)
            .ToList();

        var sortedHospitals = allHospitals.Where(h => !h.IsDeleted).OrderBy(h => h.CreatedAtUtc).ToList();
        var longestServing = sortedHospitals.FirstOrDefault(h => h.IsActive);
        var tenureAnalytics = new HospitalTenureAnalyticsDto
        {
            FirstHospital = sortedHospitals.Count > 0 ? ToHospitalDto(sortedHospitals.First()) : null,
            LongestServingHospital = longestServing != null ? ToHospitalDto(longestServing) : null,
            MostRecentlyOnboardedHospital = sortedHospitals.Count > 0 ? ToHospitalDto(sortedHospitals.Last()) : null
        };

        var recentHospitals = await GetHospitals();
        var recentRenewals = await GetGlobalSubscriptionHistory(null);

        var rawAudits = await _context.AuditEvents
            .OrderByDescending(a => a.OccurredAtUtc)
            .Take(10)
            .ToListAsync();

        var recentAudits = rawAudits.Select(a => new PlatformAuditDto
        {
            Id = a.Id,
            Action = a.Action,
            EntityType = a.EntityType,
            EntityId = a.EntityId,
            HospitalId = a.HospitalId,
            HospitalName = a.HospitalId.HasValue ? allHospitals.FirstOrDefault(h => h.Id == a.HospitalId.Value)?.Name : null,
            DetailsJson = a.DetailsJson,
            OccurredAtUtc = a.OccurredAtUtc
        }).ToList();

        return new SuperAdminDashboardStatsDto
        {
            TotalHospitals = totalHospitals,
            ActiveHospitals = activeHospitals,
            SuspendedHospitals = suspendedHospitals,
            NewlyOnboardedInPeriod = newlyOnboardedInPeriod,
            NewlyOnboardedThisMonth = newlyOnboardedThisMonth,
            ActiveSubscriptions = activeSubscriptions,
            SubscriptionsExpiringSoon = expiringSoon,
            ExpiringIn7Days = expiringIn7Days,
            ExpiringIn15Days = expiringIn15Days,
            ExpiredSubscriptions = expiredSubscriptions,
            TotalSubscriptionPlans = totalPlans,
            ActivePlansCount = activePlansCount,
            InactivePlansCount = inactivePlansCount,
            MonthlyRevenue = monthlyRevenue,
            TotalCollectedRevenue = totalCollectedRevenue,
            RevenueToday = revenueToday,
            PeriodRevenue = periodRevenue,
            RenewalRevenue = renewalRevenue,
            NewSubscriptionRevenue = newSubRevenue,
            RevenueGrowthPercent = growthPercent,
            RevenueTrend = trendPoints,
            HospitalsByStatus = statusDistribution,
            HospitalsByLocation = locationCounts,
            UpcomingExpiries = upcomingExpiries,
            SubscriptionMonthlyTrends = monthlyTrends,
            HighestRevenueHospitals = highestRevenueHospitals,
            TenureAnalytics = tenureAnalytics,
            RecentHospitals = recentHospitals.Take(5).ToList(),
            RecentRenewals = recentRenewals.Take(5).ToList(),
            RecentPlatformAudits = recentAudits
        };
    }

    private static HospitalDto ToHospitalDto(Hospital h)
    {
        return new HospitalDto
        {
            Id = h.Id,
            Code = h.Code,
            Name = h.Name,
            ContactEmail = h.ContactEmail,
            ContactPhone = h.ContactPhone,
            City = h.City,
            State = h.State,
            IsActive = h.IsActive,
            CreatedAtUtc = h.CreatedAtUtc
        };
    }

    public async Task<List<SubscriptionPlanDto>> GetSubscriptionPlans()
    {
        var rawPlans = await _context.SubscriptionPlans
            .Include(p => p.HospitalSubscriptions)
            .OrderBy(p => p.Price)
            .ToListAsync();

        return rawPlans.Select(p => new SubscriptionPlanDto
        {
            Id = p.Id,
            Name = p.Name,
            Code = p.Code,
            Description = p.Description,
            Price = p.Price,
            BillingCycle = p.BillingCycle,
            MaxBeds = p.MaxBeds,
            MaxDoctors = p.MaxDoctors,
            MaxUsers = p.MaxUsers,
            Features = !string.IsNullOrWhiteSpace(p.FeaturesJson)
                ? (JsonSerializer.Deserialize<List<string>>(p.FeaturesJson, (JsonSerializerOptions?)null) ?? new List<string>())
                : new List<string>(),
            IsActive = p.IsActive,
            ActiveHospitalsCount = p.HospitalSubscriptions?.Count(s => s.Status == "Active" && !s.IsDeleted) ?? 0
        }).ToList();
    }

    public async Task<SubscriptionPlanDto> CreateSubscriptionPlan(CreateSubscriptionPlanRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw AppException.Http(400, new { message = "Plan name is required." });

        string code = request.Code?.Trim().ToUpper() ?? $"PLAN-{Guid.NewGuid().ToString().Substring(0, 6).ToUpper()}";
        var exists = await _context.SubscriptionPlans.AnyAsync(p => p.Code == code);
        if (exists)
            throw AppException.Http(409, new { message = $"Plan code '{code}' already exists." });

        var plan = new SubscriptionPlan
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Code = code,
            Description = request.Description?.Trim(),
            Price = request.Price,
            BillingCycle = request.BillingCycle ?? "Annual",
            MaxBeds = request.MaxBeds,
            MaxDoctors = request.MaxDoctors,
            MaxUsers = request.MaxUsers,
            FeaturesJson = request.Features != null ? JsonSerializer.Serialize(request.Features) : null,
            IsActive = true
        };

        _context.SubscriptionPlans.Add(plan);
        await _context.SaveChangesAsync();

        return new SubscriptionPlanDto
        {
            Id = plan.Id,
            Name = plan.Name,
            Code = plan.Code,
            Description = plan.Description,
            Price = plan.Price,
            BillingCycle = plan.BillingCycle,
            MaxBeds = plan.MaxBeds,
            MaxDoctors = plan.MaxDoctors,
            MaxUsers = plan.MaxUsers,
            Features = request.Features ?? new List<string>(),
            IsActive = plan.IsActive
        };
    }

    public async Task<SubscriptionPlanDto> UpdateSubscriptionPlan(Guid id, UpdateSubscriptionPlanRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw AppException.Http(400, new { message = "Plan name is required." });

        var plan = await _context.SubscriptionPlans.FirstOrDefaultAsync(p => p.Id == id);
        if (plan == null)
            throw AppException.Http(404, new { message = "Subscription plan not found." });

        plan.Name = request.Name.Trim();
        plan.Description = request.Description?.Trim();
        plan.Price = request.Price;
        plan.BillingCycle = request.BillingCycle ?? plan.BillingCycle;
        plan.MaxBeds = request.MaxBeds;
        plan.MaxDoctors = request.MaxDoctors;
        plan.MaxUsers = request.MaxUsers;
        plan.FeaturesJson = request.Features != null ? JsonSerializer.Serialize(request.Features) : null;

        _audit.Record("subscription_plan.updated", nameof(SubscriptionPlan), plan.Id.ToString(), new { plan.Code, plan.Name, plan.Price });
        await _context.SaveChangesAsync();

        var activeCount = await _context.HospitalSubscriptions.CountAsync(s => s.PlanId == plan.Id && s.Status == "Active" && !s.IsDeleted);

        return new SubscriptionPlanDto
        {
            Id = plan.Id,
            Name = plan.Name,
            Code = plan.Code,
            Description = plan.Description,
            Price = plan.Price,
            BillingCycle = plan.BillingCycle,
            MaxBeds = plan.MaxBeds,
            MaxDoctors = plan.MaxDoctors,
            MaxUsers = plan.MaxUsers,
            Features = request.Features ?? new List<string>(),
            IsActive = plan.IsActive,
            ActiveHospitalsCount = activeCount
        };
    }

    public async Task<object> ToggleSubscriptionPlanStatus(Guid id)
    {
        var plan = await _context.SubscriptionPlans.FirstOrDefaultAsync(p => p.Id == id);
        if (plan == null)
            throw AppException.Http(404, new { message = "Subscription plan not found." });

        plan.IsActive = !plan.IsActive;
        _audit.Record(plan.IsActive ? "subscription_plan.activated" : "subscription_plan.deactivated", nameof(SubscriptionPlan), plan.Id.ToString(), new { plan.Code, plan.Name, plan.IsActive });
        await _context.SaveChangesAsync();

        return new { message = $"Plan '{plan.Name}' is now {(plan.IsActive ? "Active" : "Inactive")}.", isActive = plan.IsActive };
    }

    public async Task<HospitalSubscriptionDto> GetHospitalSubscription(Guid hospitalId)
    {
        var hospital = await _context.Hospitals.IgnoreQueryFilters().FirstOrDefaultAsync(h => h.Id == hospitalId);
        if (hospital == null)
            throw AppException.Http(404, new { message = "Hospital not found." });

        var subscription = await _context.HospitalSubscriptions
            .Include(s => s.History)
            .FirstOrDefaultAsync(s => s.HospitalId == hospitalId);

        if (subscription == null)
        {
            return new HospitalSubscriptionDto
            {
                Id = Guid.Empty,
                HospitalId = hospital.Id,
                HospitalName = hospital.Name,
                HospitalCode = hospital.Code,
                PlanName = "None",
                Status = "Inactive",
                DaysRemaining = 0
            };
        }

        var now = DateTime.UtcNow;
        var dto = new HospitalSubscriptionDto
        {
            Id = subscription.Id,
            HospitalId = hospital.Id,
            HospitalName = hospital.Name,
            HospitalCode = hospital.Code,
            PlanId = subscription.PlanId,
            PlanName = subscription.PlanName,
            StartDate = subscription.StartDate,
            EndDate = subscription.EndDate,
            GracePeriodEndDate = subscription.GracePeriodEndDate,
            Status = subscription.Status,
            DaysRemaining = (int)Math.Ceiling((subscription.EndDate - now).TotalDays),
            LastPaymentAmount = subscription.LastPaymentAmount,
            LastPaymentMethod = subscription.LastPaymentMethod,
            LastPaymentReference = subscription.LastPaymentReference,
            LastPaymentReceiptUrl = subscription.LastPaymentReceiptUrl,
            Notes = subscription.Notes,
            History = subscription.History
                .OrderByDescending(h => h.CreatedAtUtc)
                .Select(h => new HospitalSubscriptionHistoryDto
                {
                    Id = h.Id,
                    HospitalSubscriptionId = h.HospitalSubscriptionId,
                    HospitalId = h.HospitalId,
                    PlanId = h.PlanId,
                    PlanName = h.PlanName,
                    ActionType = h.ActionType,
                    FromDate = h.FromDate,
                    ToDate = h.ToDate,
                    AmountPaid = h.AmountPaid,
                    PaymentMethod = h.PaymentMethod,
                    PaymentReference = h.PaymentReference,
                    PaymentReceiptUrl = h.PaymentReceiptUrl,
                    AttachmentUrls = !string.IsNullOrWhiteSpace(h.AttachmentUrlsJson)
                        ? JsonSerializer.Deserialize<List<string>>(h.AttachmentUrlsJson, (JsonSerializerOptions?)null) ?? new List<string>()
                        : new List<string>(),
                    Notes = h.Notes,
                    ChangedBy = h.ChangedBy,
                    CreatedAtUtc = h.CreatedAtUtc
                })
                .ToList()
        };

        return dto;
    }

    public async Task<HospitalSubscriptionDto> AssignSubscription(
        Guid hospitalId,
        AssignSubscriptionRequest request)
    {
        var hospital = await _context.Hospitals.IgnoreQueryFilters().FirstOrDefaultAsync(h => h.Id == hospitalId);
        if (hospital == null)
            throw AppException.Http(404, new { message = "Hospital not found." });

        var plan = await _context.SubscriptionPlans.FirstOrDefaultAsync(p => p.Id == request.PlanId);
        if (plan == null)
            throw AppException.Http(400, new { message = "Invalid subscription plan." });

        if (request.EndDate <= request.StartDate)
            throw AppException.Http(400, new { message = "Subscription End Date must be after Start Date." });

        var subscription = await _context.HospitalSubscriptions
            .Include(s => s.History)
            .FirstOrDefaultAsync(s => s.HospitalId == hospitalId);

        string actionType = subscription == null ? "InitialActivation" : "PlanChange";
        if (subscription == null)
        {
            subscription = new HospitalSubscription
            {
                Id = Guid.NewGuid(),
                HospitalId = hospitalId,
                PlanId = plan.Id,
                PlanName = plan.Name,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                Status = "Active",
                LastPaymentAmount = request.AmountPaid,
                LastPaymentMethod = request.PaymentMethod,
                LastPaymentReference = request.PaymentReference,
                LastPaymentReceiptUrl = request.PaymentReceiptUrl,
                Notes = request.Notes
            };
            _context.HospitalSubscriptions.Add(subscription);
        }
        else
        {
            subscription.PlanId = plan.Id;
            subscription.PlanName = plan.Name;
            subscription.StartDate = request.StartDate;
            subscription.EndDate = request.EndDate;
            subscription.Status = "Active";
            subscription.LastPaymentAmount = request.AmountPaid;
            subscription.LastPaymentMethod = request.PaymentMethod;
            subscription.LastPaymentReference = request.PaymentReference;
            if (!string.IsNullOrWhiteSpace(request.PaymentReceiptUrl))
            {
                subscription.LastPaymentReceiptUrl = request.PaymentReceiptUrl;
            }
            subscription.Notes = request.Notes;
        }

        string attachmentsJson = request.AttachmentUrls != null && request.AttachmentUrls.Any()
            ? JsonSerializer.Serialize(request.AttachmentUrls)
            : null!;

        var historyRecord = new HospitalSubscriptionHistory
        {
            Id = Guid.NewGuid(),
            HospitalSubscriptionId = subscription.Id,
            HospitalId = hospitalId,
            PlanId = plan.Id,
            PlanName = plan.Name,
            ActionType = actionType,
            FromDate = request.StartDate,
            ToDate = request.EndDate,
            AmountPaid = request.AmountPaid,
            PaymentMethod = request.PaymentMethod,
            PaymentReference = request.PaymentReference,
            PaymentReceiptUrl = request.PaymentReceiptUrl,
            AttachmentUrlsJson = attachmentsJson,
            Notes = request.Notes,
            ChangedBy = _currentUser.Username ?? "superadmin"
        };

        _context.HospitalSubscriptionHistories.Add(historyRecord);
        _audit.Record("subscription.assigned", nameof(HospitalSubscription), historyRecord.HospitalSubscriptionId.ToString(),
            new { historyRecord.PlanName, request.StartDate, request.EndDate, request.AmountPaid, request.PaymentMethod, request.PaymentReference },
            hospitalId: hospitalId);
        await _context.SaveChangesAsync();
        _accessChanged.AccessChanged(hospitalId);

        return await GetHospitalSubscription(hospitalId);
    }

    public async Task<HospitalSubscriptionDto> ExtendSubscriptionDate(
        Guid hospitalId,
        ExtendSubscriptionDateRequest request)
    {
        var subscription = await _context.HospitalSubscriptions
            .Include(s => s.History)
            .FirstOrDefaultAsync(s => s.HospitalId == hospitalId);

        if (subscription == null)
            throw AppException.Http(404, new { message = "No active subscription found for this hospital. Please assign a plan first." });

        if (request.NewEndDate <= subscription.StartDate)
            throw AppException.Http(400, new { message = "New End Date must be greater than current Subscription Start Date." });

        DateTime previousEndDate = subscription.EndDate;
        subscription.EndDate = request.NewEndDate;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            subscription.Status = request.Status;
        }
        else if (request.NewEndDate >= DateTime.UtcNow)
        {
            subscription.Status = "Active";
        }

        if (request.AmountPaid.HasValue)
        {
            subscription.LastPaymentAmount = request.AmountPaid.Value;
        }
        if (!string.IsNullOrWhiteSpace(request.PaymentMethod))
        {
            subscription.LastPaymentMethod = request.PaymentMethod;
        }
        if (!string.IsNullOrWhiteSpace(request.PaymentReference))
        {
            subscription.LastPaymentReference = request.PaymentReference;
        }
        if (!string.IsNullOrWhiteSpace(request.PaymentReceiptUrl))
        {
            subscription.LastPaymentReceiptUrl = request.PaymentReceiptUrl;
        }

        string attachmentsJson = request.AttachmentUrls != null && request.AttachmentUrls.Any()
            ? JsonSerializer.Serialize(request.AttachmentUrls)
            : null!;

        var historyRecord = new HospitalSubscriptionHistory
        {
            Id = Guid.NewGuid(),
            HospitalSubscriptionId = subscription.Id,
            HospitalId = hospitalId,
            PlanId = subscription.PlanId,
            PlanName = subscription.PlanName,
            ActionType = "DateExtension",
            FromDate = previousEndDate,
            ToDate = request.NewEndDate,
            AmountPaid = request.AmountPaid ?? 0,
            PaymentMethod = request.PaymentMethod ?? "Offline",
            PaymentReference = request.PaymentReference,
            PaymentReceiptUrl = request.PaymentReceiptUrl,
            AttachmentUrlsJson = attachmentsJson,
            Notes = $"Subscription extended from {previousEndDate:yyyy-MM-dd} to {request.NewEndDate:yyyy-MM-dd}. Reason: {request.Reason}",
            ChangedBy = _currentUser.Username ?? "superadmin"
        };

        _context.HospitalSubscriptionHistories.Add(historyRecord);
        _audit.Record("subscription.extended", nameof(HospitalSubscription), subscription.Id.ToString(),
            new { PreviousEndDate = previousEndDate, request.NewEndDate, subscription.Status, request.AmountPaid, request.PaymentMethod, request.PaymentReference, request.Reason },
            hospitalId: hospitalId);
        await _context.SaveChangesAsync();
        _accessChanged.AccessChanged(hospitalId);

        return await GetHospitalSubscription(hospitalId);
    }

    public async Task<List<HospitalSubscriptionHistoryDto>> GetGlobalSubscriptionHistory(Guid? hospitalId)
    {
        var query = _context.HospitalSubscriptionHistories.AsQueryable();
        if (hospitalId.HasValue)
        {
            query = query.Where(h => h.HospitalId == hospitalId.Value);
        }

        var rawHistory = await query
            .OrderByDescending(h => h.CreatedAtUtc)
            .Take(100)
            .ToListAsync();

        return rawHistory.Select(h => new HospitalSubscriptionHistoryDto
        {
            Id = h.Id,
            HospitalSubscriptionId = h.HospitalSubscriptionId,
            HospitalId = h.HospitalId,
            PlanId = h.PlanId,
            PlanName = h.PlanName,
            ActionType = h.ActionType,
            FromDate = h.FromDate,
            ToDate = h.ToDate,
            AmountPaid = h.AmountPaid,
            PaymentMethod = h.PaymentMethod,
            PaymentReference = h.PaymentReference,
            PaymentReceiptUrl = h.PaymentReceiptUrl,
            AttachmentUrls = !string.IsNullOrWhiteSpace(h.AttachmentUrlsJson)
                ? (JsonSerializer.Deserialize<List<string>>(h.AttachmentUrlsJson, (JsonSerializerOptions?)null) ?? new List<string>())
                : new List<string>(),
            Notes = h.Notes,
            ChangedBy = h.ChangedBy,
            CreatedAtUtc = h.CreatedAtUtc
        }).ToList();
    }

    public async Task<List<PlatformAdminDto>> GetPlatformAdministrators()
    {
        var rawAdmins = await _context.Users.IgnoreQueryFilters()
            .Where(u => u.IsPlatformAdmin && !u.IsDeleted)
            .OrderByDescending(u => u.CreatedAtUtc)
            .ToListAsync();

        return rawAdmins.Select(u => new PlatformAdminDto
        {
            Id = u.Id,
            Username = u.Username,
            FullName = u.FullName,
            Email = u.Email,
            Phone = u.Phone,
            PlatformRole = u.PlatformRole ?? "Unassigned",
            Permissions = PlatformPermissions.ParseStored(u.PlatformPermissionsJson).OrderBy(c => c, StringComparer.Ordinal).ToList(),
            IsActive = u.IsActive,
            MustChangePassword = u.MustChangePassword,
            CreatedAtUtc = u.CreatedAtUtc,
            LastLoginAtUtc = u.LastLoginAtUtc
        }).ToList();
    }

    public async Task<PlatformAdminDto> CreatePlatformAdmin(CreatePlatformAdminRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username))
            throw AppException.Http(400, new { message = "Username is required." });
        if (string.IsNullOrWhiteSpace(request.Email))
            throw AppException.Http(400, new { message = "Email is required." });

        var usernameExists = await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.Username.ToLower() == request.Username.Trim().ToLower());
        if (usernameExists)
            throw AppException.Http(409, new { message = $"Username '{request.Username}' is already in use." });

        var emailExists = await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.Email.ToLower() == request.Email.Trim().ToLower());
        if (emailExists)
            throw AppException.Http(409, new { message = $"Email '{request.Email}' is already registered." });

        var actor = await RequireAdminManagerAsync();
        var role = request.PlatformRole ?? "Super Admin";
        if (!await PlatformRoleDirectory.ExistsAsync(_context, role))
            throw AppException.Http(400, new { message = $"Unknown platform role '{role}'." });
        var permissions = request.Permissions != null && request.Permissions.Count > 0
            ? request.Permissions.Distinct(StringComparer.Ordinal).ToList()
            : await PlatformRoleDirectory.DefaultsAsync(_context, role);
        EnsureKnownPermissions(permissions);
        EnsureCanGrant(actor, role, permissions);

        string tempPassword = TemporaryPasswords.New();

        var adminUser = new User
        {
            Id = Guid.NewGuid(),
            HospitalId = null,
            Username = request.Username.Trim().ToLower(),
            FullName = request.FullName?.Trim() ?? request.Username.Trim(),
            Email = request.Email.Trim(),
            Phone = request.Phone?.Trim(),
            IsPlatformAdmin = true,
            PlatformRole = role,
            PlatformPermissionsJson = JsonSerializer.Serialize(permissions),
            MustChangePassword = true,
            IsActive = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            PasswordHash = _passwordService.HashPassword(tempPassword)
        };

        _context.Users.Add(adminUser);
        _audit.Record("platform_admin.created", nameof(User), adminUser.Id.ToString(), new { adminUser.Username, adminUser.PlatformRole });
        await _context.SaveChangesAsync();

        await _emailService.SendOnboardingCredentialsAsync(adminUser.Email, await PlatformDisplayNameAsync(), adminUser.Username, tempPassword, _emailService.AppUrl("/superadmin/login"));

        return new PlatformAdminDto
        {
            Id = adminUser.Id,
            Username = adminUser.Username,
            FullName = adminUser.FullName,
            Email = adminUser.Email,
            Phone = adminUser.Phone,
            PlatformRole = adminUser.PlatformRole,
            Permissions = permissions,
            IsActive = adminUser.IsActive,
            MustChangePassword = adminUser.MustChangePassword,
            CreatedAtUtc = adminUser.CreatedAtUtc,
            LastLoginAtUtc = adminUser.LastLoginAtUtc
        };
    }

    public Task<PlatformAdminDto> UpdatePlatformAdmin(Guid id, UpdatePlatformAdminRequest request) =>
        UnderOwnerLockAsync(() => UpdatePlatformAdminCoreAsync(id, request));

    private async Task<PlatformAdminDto> UpdatePlatformAdminCoreAsync(Guid id, UpdatePlatformAdminRequest request)
    {
        var user = await _context.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == id && u.IsPlatformAdmin && !u.IsDeleted);
        if (user == null)
            throw AppException.Http(404, new { message = "Platform administrator not found." });

        var actor = await RequireAdminManagerAsync();
        EnsureCanManageTarget(actor, user);

        var newRole = request.PlatformRole ?? user.PlatformRole;
        if (!await PlatformRoleDirectory.ExistsAsync(_context, newRole))
            throw AppException.Http(400, new { message = $"Unknown platform role '{newRole}'." });
        var roleChanged = !string.Equals(newRole, user.PlatformRole, StringComparison.Ordinal);

        List<string>? newPermissions = null;
        var permissionsChanged = false;
        if (request.Permissions != null)
        {
            newPermissions = request.Permissions.Distinct(StringComparer.Ordinal).ToList();
            EnsureKnownPermissions(newPermissions);
            permissionsChanged = !PlatformPermissions.ParseStored(user.PlatformPermissionsJson).SetEquals(newPermissions);
        }

        if (roleChanged || permissionsChanged)
        {
            if (actor.Id == user.Id)
                throw AppException.Http(403, new { message = "You cannot change your own platform role or permissions." });
            EnsureCanGrant(actor, newRole!, newPermissions ?? PlatformPermissions.ParseStored(user.PlatformPermissionsJson).ToList());
        }
        if (roleChanged && user.PlatformRole == PlatformPermissions.OwnerRole && user.IsActive)
        {
            var activeOwners = await _context.Users.IgnoreQueryFilters().CountAsync(u => u.IsPlatformAdmin && u.PlatformRole == PlatformPermissions.OwnerRole && u.IsActive && !u.IsDeleted);
            if (activeOwners <= 1)
                throw AppException.Http(400, new { message = "Cannot change the role of the last active Platform Owner." });
        }

        var touchesOwners = user.PlatformRole == PlatformPermissions.OwnerRole || newRole == PlatformPermissions.OwnerRole;
        var managersBefore = touchesOwners ? await CountOwnerAdminManagersAsync() : 0;

        user.FullName = request.FullName?.Trim() ?? user.FullName;
        user.Email = request.Email.Trim();
        user.Phone = request.Phone?.Trim();
        user.PlatformRole = newRole;
        if (newPermissions != null)
        {
            user.PlatformPermissionsJson = JsonSerializer.Serialize(newPermissions);
        }
        if (roleChanged || permissionsChanged)
        {
            user.SecurityStamp = Guid.NewGuid().ToString("N");
        }

        _audit.Record("platform_admin.updated", nameof(User), user.Id.ToString(), new { user.Username, user.PlatformRole });
        await _context.SaveChangesAsync();
        await EnsureOwnerAdminManagerRemainsAsync(touchesOwners, managersBefore);

        return new PlatformAdminDto
        {
            Id = user.Id,
            Username = user.Username,
            FullName = user.FullName,
            Email = user.Email,
            Phone = user.Phone,
            PlatformRole = user.PlatformRole ?? "Unassigned",
            Permissions = PlatformPermissions.ParseStored(user.PlatformPermissionsJson).OrderBy(c => c, StringComparer.Ordinal).ToList(),
            IsActive = user.IsActive,
            MustChangePassword = user.MustChangePassword,
            CreatedAtUtc = user.CreatedAtUtc,
            LastLoginAtUtc = user.LastLoginAtUtc
        };
    }

    public Task<object> TogglePlatformAdminStatus(Guid id) =>
        UnderOwnerLockAsync(() => TogglePlatformAdminStatusCoreAsync(id));

    private async Task<object> TogglePlatformAdminStatusCoreAsync(Guid id)
    {
        var user = await _context.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == id && u.IsPlatformAdmin && !u.IsDeleted);
        if (user == null)
            throw AppException.Http(404, new { message = "Platform administrator not found." });

        EnsureCanManageTarget(await RequireAdminManagerAsync(), user);

        if (user.IsActive && user.PlatformRole == "Platform Owner")
        {
            var activeOwners = await _context.Users.IgnoreQueryFilters().CountAsync(u => u.IsPlatformAdmin && u.PlatformRole == "Platform Owner" && u.IsActive && !u.IsDeleted);
            if (activeOwners <= 1)
                throw AppException.Http(400, new { message = "Cannot deactivate the last active Platform Owner account." });
        }

        var touchesOwners = user.PlatformRole == PlatformPermissions.OwnerRole;
        var managersBefore = touchesOwners ? await CountOwnerAdminManagersAsync() : 0;

        user.IsActive = !user.IsActive;
        if (!user.IsActive)
        {
            user.SecurityStamp = Guid.NewGuid().ToString("N");
        }

        _audit.Record(user.IsActive ? "platform_admin.activated" : "platform_admin.deactivated", nameof(User), user.Id.ToString(), new { user.Username, user.IsActive });
        await _context.SaveChangesAsync();
        await EnsureOwnerAdminManagerRemainsAsync(touchesOwners, managersBefore);

        return new { message = $"Administrator '{user.Username}' is now {(user.IsActive ? "Active" : "Inactive")}.", isActive = user.IsActive };
    }

    public async Task<ReissueCredentialsResponse> ResetPlatformAdminCredentials(Guid id)
    {
        var user = await _context.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Id == id && u.IsPlatformAdmin && !u.IsDeleted);
        if (user == null)
            throw AppException.Http(404, new { message = "Platform administrator not found." });

        EnsureCanManageTarget(await RequireAdminManagerAsync(), user);

        string tempPassword = TemporaryPasswords.New();
        user.PasswordHash = _passwordService.HashPassword(tempPassword);
        user.MustChangePassword = true;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.PasswordChangedAtUtc = DateTime.UtcNow;

        var emailResult = await _emailService.SendOnboardingCredentialsAsync(user.Email, await PlatformDisplayNameAsync(), user.Username, tempPassword, _emailService.AppUrl("/superadmin/login"));
        _audit.Record("platform_admin.credentials_reset", nameof(User), user.Id.ToString(), new { user.Username, EmailDispatched = emailResult.Success });
        await _context.SaveChangesAsync();

        return new ReissueCredentialsResponse
        {
            Success = true,
            Message = "New temporary credentials dispatched to administrator's email.",
            AdminUsername = user.Username,
            GeneratedTemporaryPassword = tempPassword,
            EmailDispatched = emailResult.Success
        };
    }

    public async Task<List<PlatformRoleDefinitionDto>> GetPlatformRoles()
    {
        await PlatformRoleDirectory.EnsureBuiltInsAsync(_context);
        var rows = await _context.PlatformRoles.AsNoTracking().Where(r => r.IsActive).OrderByDescending(r => r.IsSystem).ThenBy(r => r.Name).ToListAsync();
        return rows.Select(r => new PlatformRoleDefinitionDto
        {
            RoleName = r.Name, Description = r.Description ?? string.Empty,
            DefaultPermissions = r.PermissionCodes.Where(PlatformPermissions.IsKnownPermission).ToList()
        }).ToList();
    }

    private const long PlatformOwnerLockKey = 0x484D5300_0002;

    private async Task<T> UnderOwnerLockAsync<T>(Func<Task<T>> work)
    {
        var strategy = _context.Database.CreateExecutionStrategy();
        var attempt = 0;
        return await strategy.ExecuteAsync(async () =>
        {
            if (attempt++ > 0 && _context is DbContext tracked) tracked.ChangeTracker.Clear();
            await using var transaction = await _context.Database.BeginTransactionAsync();
            await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({PlatformOwnerLockKey})");
            var result = await work();
            await transaction.CommitAsync();
            return result;
        });
    }

    private async Task<int> CountOwnerAdminManagersAsync()
    {
        var stored = await _context.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.IsPlatformAdmin && u.PlatformRole == PlatformPermissions.OwnerRole && u.IsActive && !u.IsDeleted)
            .Select(u => u.PlatformPermissionsJson)
            .ToListAsync();
        return stored.Count(json => PlatformPermissions.ParseStored(json).Contains(PlatformPermissions.AdminsManage));
    }

    private async Task EnsureOwnerAdminManagerRemainsAsync(bool touchesOwners, int managersBefore)
    {
        if (!touchesOwners || managersBefore == 0) return;
        if (await CountOwnerAdminManagersAsync() == 0)
            throw AppException.Http(400, new { code = "LAST_PLATFORM_ADMIN_MANAGER", message = "At least one active Platform Owner must keep platform.admins.manage." });
    }

    private async Task<User> RequireAdminManagerAsync()
    {
        var actorId = _currentUser.UserId;
        var actor = actorId == null ? null : await _context.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == actorId.Value && u.IsPlatformAdmin && u.IsActive && !u.IsDeleted);
        if (actor == null || !await PlatformRoleDirectory.ExistsAsync(_context, actor.PlatformRole)
            || !PlatformPermissions.ParseStored(actor.PlatformPermissionsJson).Contains(PlatformPermissions.AdminsManage))
            throw AppException.Http(403, new { message = "You do not have permission to manage platform administrators." });
        return actor;
    }

    private static void EnsureKnownPermissions(IEnumerable<string> permissions)
    {
        var unknown = permissions.FirstOrDefault(p => !PlatformPermissions.IsKnownPermission(p));
        if (unknown != null)
            throw AppException.Http(400, new { message = $"Unknown platform permission '{unknown}'." });
    }

    private static void EnsureCanGrant(User actor, string role, IReadOnlyCollection<string> permissions)
    {
        var actorIsOwner = actor.PlatformRole == PlatformPermissions.OwnerRole;
        if (role == PlatformPermissions.OwnerRole && !actorIsOwner)
            throw AppException.Http(403, new { message = "Only a Platform Owner can assign the Platform Owner role." });
        var held = PlatformPermissions.ParseStored(actor.PlatformPermissionsJson);
        var notHeld = permissions.FirstOrDefault(p => !held.Contains(p));
        if (notHeld != null)
            throw AppException.Http(403, new { message = $"You cannot grant '{notHeld}' because you do not hold it." });
    }

    private static void EnsureCanManageTarget(User actor, User target)
    {
        if (actor.PlatformRole == PlatformPermissions.OwnerRole) return;
        if (target.PlatformRole == PlatformPermissions.OwnerRole)
            throw AppException.Http(403, new { message = "Only a Platform Owner can manage a Platform Owner account." });
        if (actor.Id != target.Id && !PlatformPermissions.ParseStored(target.PlatformPermissionsJson).IsSubsetOf(PlatformPermissions.ParseStored(actor.PlatformPermissionsJson)))
            throw AppException.Http(403, new { message = "You cannot manage an administrator who holds permissions you do not hold." });
    }

    public async Task<List<PlatformAuditDto>> GetAuditLogs(string? action = null, Guid? hospitalId = null, DateTime? fromDate = null, DateTime? toDate = null, int limit = 200)
    {
        var query = _context.AuditEvents.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(action))
        {
            var act = action.Trim().ToLower();
            query = query.Where(a => a.Action.ToLower().Contains(act));
        }

        if (hospitalId.HasValue && hospitalId.Value != Guid.Empty)
        {
            query = query.Where(a => a.HospitalId == hospitalId.Value);
        }

        if (fromDate.HasValue)
        {
            var f = fromDate.Value.ToUniversalTime();
            query = query.Where(a => a.OccurredAtUtc >= f);
        }

        if (toDate.HasValue)
        {
            var t = toDate.Value.ToUniversalTime();
            query = query.Where(a => a.OccurredAtUtc <= t);
        }

        var rawList = await query
            .OrderByDescending(a => a.OccurredAtUtc)
            .Take(Math.Min(limit, 500))
            .ToListAsync();

        var hospitalIds = rawList.Where(a => a.HospitalId.HasValue).Select(a => a.HospitalId!.Value).Distinct().ToList();
        var hospitals = await _context.Hospitals.IgnoreQueryFilters()
            .Where(h => hospitalIds.Contains(h.Id))
            .Select(h => new { h.Id, h.Name })
            .ToDictionaryAsync(h => h.Id, h => h.Name);

        var actorIds = rawList.Where(a => a.ActorUserId.HasValue).Select(a => a.ActorUserId!.Value).Distinct().ToList();
        var actors = await _context.Users.IgnoreQueryFilters()
            .Where(u => actorIds.Contains(u.Id))
            .Select(u => new { u.Id, u.Username })
            .ToDictionaryAsync(u => u.Id, u => u.Username);

        return rawList.Select(a => new PlatformAuditDto
        {
            Id = a.Id,
            Action = a.Action,
            EntityType = a.EntityType,
            EntityId = a.EntityId,
            HospitalId = a.HospitalId,
            HospitalName = a.HospitalId.HasValue && hospitals.TryGetValue(a.HospitalId.Value, out var hName) ? hName : null,
            ActorUsername = a.ActorUserId.HasValue && actors.TryGetValue(a.ActorUserId.Value, out var uName) ? uName : null,
            IpAddress = a.IpAddress,
            DetailsJson = a.DetailsJson,
            OccurredAtUtc = a.OccurredAtUtc
        }).ToList();
    }

    private async Task<string> PlatformDisplayNameAsync()
    {
        var name = await _context.PlatformSettings.AsNoTracking().Select(p => p.PlatformName).FirstOrDefaultAsync();
        return string.IsNullOrWhiteSpace(name) ? "Platform console" : name.Trim();
    }

    public async Task<PlatformSettingsDto> GetPlatformSettings()
    {
        var row = await _context.PlatformSettings.AsNoTracking().FirstOrDefaultAsync();
        if (row == null) return new PlatformSettingsDto();
        return new PlatformSettingsDto
        {
            PlatformName = row.PlatformName,
            LogoKey = row.LogoKey ?? string.Empty,
            OrganizationName = row.OrganizationName,
            SupportEmail = row.SupportEmail,
            SupportPhone = row.SupportPhone,
            PlatformCurrency = row.PlatformCurrency,
            DefaultGracePeriodDays = row.DefaultGracePeriodDays,
            SessionTimeoutMinutes = row.SessionTimeoutMinutes,
            EnforceMfaForAdmins = row.EnforceMfaForAdmins,
            MaintenanceMode = row.MaintenanceMode,
            AllowHospitalSelfRegistration = row.AllowHospitalSelfRegistration,
            EnableEmailNotifications = row.EnableEmailNotifications,
            SmtpHost = row.SmtpHost,
            SmtpPort = row.SmtpPort,
            SmtpSenderEmail = row.SmtpSenderEmail
        };
    }

    public async Task<PlatformSettingsDto> UpdatePlatformSettings(PlatformSettingsDto request)
    {
        var row = await _context.PlatformSettings.FirstOrDefaultAsync();
        if (row == null)
        {
            row = new PlatformSetting { Id = Guid.NewGuid() };
            _context.PlatformSettings.Add(row);
        }

        if (string.IsNullOrWhiteSpace(request.LogoKey) || !request.LogoKey.StartsWith("platform/", StringComparison.Ordinal))
            throw AppException.Http(400, new { code = "VALIDATION_FAILED", message = "Upload the platform logo before saving." });
        row.LogoKey = request.LogoKey.Trim();
        row.PlatformName = (request.PlatformName ?? string.Empty).Trim();
        row.OrganizationName = (request.OrganizationName ?? string.Empty).Trim();
        row.SupportEmail = (request.SupportEmail ?? string.Empty).Trim();
        row.SupportPhone = (request.SupportPhone ?? string.Empty).Trim();
        row.PlatformCurrency = string.IsNullOrWhiteSpace(request.PlatformCurrency) ? "INR (₹)" : request.PlatformCurrency.Trim();
        row.DefaultGracePeriodDays = request.DefaultGracePeriodDays;
        row.SessionTimeoutMinutes = request.SessionTimeoutMinutes;
        row.EnforceMfaForAdmins = request.EnforceMfaForAdmins;
        row.MaintenanceMode = request.MaintenanceMode;
        row.AllowHospitalSelfRegistration = request.AllowHospitalSelfRegistration;
        row.EnableEmailNotifications = request.EnableEmailNotifications;
        row.SmtpHost = (request.SmtpHost ?? string.Empty).Trim();
        row.SmtpPort = request.SmtpPort;
        row.SmtpSenderEmail = (request.SmtpSenderEmail ?? string.Empty).Trim();
        row.UpdatedAtUtc = DateTime.UtcNow;

        _audit.Record("platform_settings.updated", "PlatformSettings", row.Id.ToString(),
            new { row.PlatformName, row.OrganizationName, row.SupportEmail, row.SupportPhone });
        await _context.SaveChangesAsync();
        return await GetPlatformSettings();
    }

}
