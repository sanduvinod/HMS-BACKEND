using System;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using HMS.API.Hubs;
using HMS.API.Security;
using HMS.API.Services;
using HMS.Application.Common.Interfaces;
using HMS.Application.Security;
using HMS.Application.Services;
using HMS.Infrastructure.Persistence;
using HMS.Infrastructure.Services;

namespace HMS.API.Common;

public static class ServiceExtensions
{
    public static string WithPoolSettings(string connectionString, IConfiguration configuration)
    {
        var builder = new Npgsql.NpgsqlConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.ApplicationName)) builder.ApplicationName = "hms-api";
        var max = configuration.GetValue<int?>("Database:MaxPoolSize");
        if (max is > 0 && !connectionString.Contains("Maximum Pool Size", StringComparison.OrdinalIgnoreCase) && !connectionString.Contains("MaxPoolSize", StringComparison.OrdinalIgnoreCase))
            builder.MaxPoolSize = max.Value;
        return builder.ConnectionString;
    }

    public static IServiceCollection AddDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connStr = WithPoolSettings(DbInitializer.ResolveConnectionString(configuration), configuration);
        services.AddDbContext<AppDbContext>(options =>
        {
            options.UseNpgsql(connStr, npgsqlOptions =>
            {
                npgsqlOptions.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null);
            });
            // Invoice lines and prescription items are only ever read through their filtered parent (invoice / prescription), so
            // the parent's hospital and soft-delete filter already applies to them; a second filter would only add joins.
            options.ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));
        });

        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());
        return services;
    }

    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<RequestAccess>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddSingleton<AccessSnapshotCache>();
        services.AddScoped<IAccessSnapshotLoader, AccessSnapshotLoader>();
        services.AddScoped<IAuditLog, AuditLog>();
        services.AddScoped<HMS.Application.Common.INumberSequence, HMS.Application.Common.NumberSequence>();
        services.AddScoped<AccessAdministratorGuard>();
        services.AddScoped<IAccessAdministrationService, AccessAdministrationService>();
        services.AddScoped<IAuthService, AuthService>();

        services.AddScoped<HMS.Application.Common.Interfaces.IDoctorAccess, HMS.Application.Services.DoctorAccessService>();
        services.AddScoped<HMS.Application.Services.DoctorAssignmentsService>();
        services.AddScoped<HMS.Application.Services.AdmissionsService>();
        services.AddScoped<HMS.Application.Services.AppointmentsService>();
        services.AddScoped<HMS.Application.Services.BedsService>();
        services.AddScoped<HMS.Application.Services.DoctorsService>();
        services.AddScoped<HMS.Application.Services.EmployeesService>();
        services.AddScoped<HMS.Application.Services.MedicinesService>();
        services.AddScoped<HMS.Application.Services.PharmacyMastersService>();
        services.AddScoped<HMS.Application.Services.OpBillingService>();
        services.AddScoped<HMS.Application.Services.PatientsService>();
        services.AddScoped<HMS.Application.Services.PharmacyService>();
        services.AddScoped<HMS.Application.Services.BulkInvoiceService>();
        services.AddScoped<HMS.Application.Services.NursingService>();
        services.AddScoped<HMS.Application.Services.NursingCareService>();
        services.AddScoped<HMS.Application.Services.DoctorWorkspaceService>();
        services.AddScoped<HMS.Application.Services.HousekeepingService>();
        services.AddScoped<HMS.Application.Services.MembershipsService>();
        services.AddScoped<HMS.Application.Services.FinanceService>();
        services.AddScoped<HMS.Application.Services.PayoutService>();
        services.AddScoped<HMS.Application.Services.WorkTasksService>();
        services.AddScoped<HMS.Application.Services.RegistersService>();
        services.AddScoped<HMS.Application.Services.SettingsService>();
        services.AddScoped<HMS.Application.Services.ConsultationsService>();
        services.AddScoped<HMS.Application.Services.ReportsService>();
        services.AddScoped<HMS.Application.Services.AnalyticsService>();
        services.AddScoped<HMS.Application.Services.AnalyticsInsightsService>();
        services.AddScoped<HMS.Application.Services.DashboardLiveService>();
        services.AddScoped<HMS.Application.Services.BillableServicesService>();
        services.AddScoped<HMS.Application.Services.DiscountAuthoritiesService>();
        services.AddScoped<HMS.Application.Services.DiagnosticsService>();
        services.AddScoped<HMS.Application.Services.DiagnosticCatalogService>();
        services.AddScoped<HMS.Application.Services.PrescriptionsService>();
        services.AddScoped<HMS.Application.Services.RoomsService>();
        services.AddScoped<HMS.Application.Services.SuperAdminService>();
        services.AddScoped<HMS.Application.Services.HospitalModuleService>();
        services.AddScoped<HMS.Application.Services.CreationsService>();
        services.AddScoped<HMS.Application.Services.NotificationsService>();
        services.AddScoped<HMS.Application.Services.NotificationCompactor>();
        services.AddHostedService<HMS.Application.Services.NotificationCompactionWorker>();
        services.AddScoped<HMS.Application.Services.FloorsService>();
        services.AddScoped<HMS.Application.Services.PatientHistoryService>();
        services.AddScoped<HMS.Application.Services.DoctorHistoryService>();
        services.AddScoped<HMS.Application.Services.EmployeeHistoryService>();
        services.AddScoped<HMS.Application.Services.OpInvoiceHistoryService>();
        services.AddHostedService<HMS.Application.Services.SubscriptionExpiryNotifier>();

        services.AddSingleton<HubConnectionRegistry>();
        services.AddSingleton<HubConnectionRevalidator>();
        services.AddSingleton<IAccessChangeNotifier>(sp => sp.GetRequiredService<HubConnectionRevalidator>());
        services.AddHostedService(sp => sp.GetRequiredService<HubConnectionRevalidator>());
        services.AddSingleton<IRealtimeNotifier, SignalRRealtimeNotifier>();
        services.AddScoped<IPasswordService, PasswordService>();
        services.AddScoped<IJwtService, JwtService>();
        services.AddScoped<IEmailService, EmailService>();
        services.AddSingleton<IStorageService, S3StorageService>();
        services.AddSignalR(options => options.AddFilter<HubAccessFilter>());

        return services;
    }

    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwtSecret = configuration["Jwt:Secret"] ?? "";
        if (string.IsNullOrWhiteSpace(jwtSecret) || Encoding.UTF8.GetByteCount(jwtSecret) < 32)
            throw new InvalidOperationException("Configure Jwt:Secret with at least 32 bytes using environment configuration.");

        var jwtIssuer = configuration["Jwt:Issuer"] ?? "HMS";
        var jwtAudience = configuration["Jwt:Audience"] ?? "HMS-Clients";

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = jwtIssuer,
                ValidAudience = jwtAudience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
                ClockSkew = TimeSpan.Zero
            };
            options.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var principal = context.Principal;
                    var id = principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                    if (!Guid.TryParse(id, out var userId))
                    {
                        context.Fail("Invalid account.");
                        return;
                    }
                    var loader = context.HttpContext.RequestServices.GetRequiredService<IAccessSnapshotLoader>();
                    var result = await loader.LoadAsync(userId, principal!.FindFirst("security_stamp")?.Value,
                        principal.FindFirst("hospital_id")?.Value, context.HttpContext.RequestAborted);
                    if (!result.Succeeded)
                    {
                        context.Fail("Account or session is no longer valid. Sign in again.");
                        return;
                    }
                    context.HttpContext.RequestServices.GetRequiredService<RequestAccess>().Current = result.Snapshot;
                },
                OnMessageReceived = context =>
                {
                    var accessToken = context.Request.Query["access_token"];
                    var path = context.HttpContext.Request.Path;
                    if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                    {
                        context.Token = accessToken;
                    }
                    return Task.CompletedTask;
                }
            };
        });

        services.AddScoped<IAuthorizationHandler, PermissionHandler>();
        services.AddScoped<IAuthorizationHandler, PlatformAdminHandler>();
        services.AddScoped<IAuthorizationHandler, PlatformPermissionHandler>();
        services.AddScoped<IAuthorizationHandler, AnyPermissionHandler>();
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
        });

        return services;
    }

    public static IServiceCollection AddSwaggerDocumentation(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("v1", new OpenApiInfo { Title = "Hospital Management System API", Version = "v1" });
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Description = "JWT Authorization header using Bearer scheme. Enter 'Bearer {token}'",
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.ApiKey,
                Scheme = "Bearer"
            });
            c.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "Bearer"
                        }
                    },
                    Array.Empty<string>()
                }
            });
        });
        return services;
    }

    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwordService = scope.ServiceProvider.GetRequiredService<IPasswordService>();
        var logger = scope.ServiceProvider.GetService<ILogger<AppDbContext>>() ?? (ILogger)app.Logger;
        try
        {
            await DbInitializer.InitializeAsync(context, passwordService, app.Configuration, logger, app.Environment);
            Console.WriteLine("[DB INITIALIZATION] PostgreSQL connection verified, schema verified, permissions synced, platform administrator present.");
        }
        catch (Exception ex)
        {
            app.Logger.LogCritical(ex, "Database initialization failed.");
            throw;
        }
    }
}
