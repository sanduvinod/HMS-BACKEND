using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HMS.Application.Common.Interfaces;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HMS.Application.Services;

public sealed class SubscriptionExpiryNotifier : BackgroundService
{
    private static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<SubscriptionExpiryNotifier> _logger;

    public SubscriptionExpiryNotifier(IServiceScopeFactory scopes, ILogger<SubscriptionExpiryNotifier> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); } catch (OperationCanceledException) { return; }
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await RunOnce(stoppingToken); }
            catch (Exception ex) when (ex is not OperationCanceledException) { _logger.LogWarning(ex, "Subscription expiry check failed."); }
            try { await Task.Delay(TimeSpan.FromHours(6), stoppingToken); } catch (OperationCanceledException) { return; }
        }
    }

    internal const string RunLockSql = "SELECT pg_try_advisory_xact_lock(hashtextextended('subscription-expiry-notifier', 0)) AS \"Value\"";

    public async Task<bool> RunOnce(CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var ran = false;
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            ran = false;
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (!await db.Database.SqlQueryRaw<bool>(RunLockSql).SingleAsync(ct)) return;
            ran = true;
            await Check(db, ct);
            await tx.CommitAsync(ct);
        });
        return ran;
    }

    private async Task Check(IAppDbContext db, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var due = await db.HospitalSubscriptions.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.Status == "Active" && s.EndDate <= now.AddDays(7) && s.EndDate >= now.AddDays(-1))
            .Select(s => new { s.Id, s.HospitalId, s.EndDate, s.PlanName, Hospital = s.Hospital.Name })
            .ToListAsync(ct);
        var added = 0;
        var keys = due.Select(s => $"{s.Id}:{s.EndDate:yyyyMMdd}").ToList();
        var already = (await db.Notifications.Where(n => n.EntityType == "SubscriptionExpiry" && keys.Contains(n.EntityId!)).Select(n => n.EntityId).Distinct().ToListAsync(ct)).ToHashSet();
        foreach (var s in due)
        {
            var key = $"{s.Id}:{s.EndDate:yyyyMMdd}";
            if (already.Contains(key)) continue;
            var days = (int)Math.Ceiling((s.EndDate - now).TotalDays);
            var when = s.EndDate.ToString("dd MMM yyyy", India);
            var title = days > 0 ? $"Subscription expires in {days} day{(days == 1 ? "" : "s")}" : "Subscription expired";
            var text = days > 0 ? $"{s.Hospital} · {s.PlanName} ends on {when}" : $"{s.Hospital} · {s.PlanName} ended on {when}";
            db.Notifications.Add(new Notification
            {
                HospitalId = null, MenuKey = "superadmin-subscriptions", Module = "Subscriptions", Title = title, Message = text,
                EntityType = "SubscriptionExpiry", EntityId = key, Link = "/superadmin/subscriptions", ActorName = "System", CreatedAtUtc = now,
            });
            db.Notifications.Add(new Notification
            {
                HospitalId = s.HospitalId, MenuKey = "settings", Module = "Settings", Title = title,
                Message = days > 0 ? $"Your subscription ({s.PlanName}) ends on {when}. Please renew to avoid interruption." : $"Your subscription ({s.PlanName}) ended on {when}.",
                EntityType = "SubscriptionExpiry", EntityId = key, ActorName = "System", CreatedAtUtc = now,
            });
            added++;
        }
        if (added > 0)
        {
            await db.SaveChangesAsync(ct);
            _logger.LogInformation("[NOTIFICATIONS] {Count} subscription expiry alert(s) raised.", added);
        }
    }
}
