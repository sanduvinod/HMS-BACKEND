using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

namespace HMS.Infrastructure.Persistence;

public sealed class DatabaseReadyCheck : IHealthCheck
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<DatabaseReadyCheck> _logger;
    private readonly TimeSpan _cacheFor;
    private readonly TimeSpan _timeout;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTime _checkedAtUtc = DateTime.MinValue;
    private HealthCheckResult _last = HealthCheckResult.Unhealthy("Not checked yet.");

    public DatabaseReadyCheck(IServiceScopeFactory scopes, ILogger<DatabaseReadyCheck> logger, TimeSpan? cacheFor = null, TimeSpan? timeout = null)
    {
        _scopes = scopes;
        _logger = logger;
        _cacheFor = cacheFor ?? TimeSpan.FromSeconds(5);
        _timeout = timeout ?? TimeSpan.FromSeconds(3);
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (DateTime.UtcNow - _checkedAtUtc < _cacheFor) return _last;
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (DateTime.UtcNow - _checkedAtUtc < _cacheFor) return _last;
            _last = await RunAsync(cancellationToken);
            _checkedAtUtc = DateTime.UtcNow;
            return _last;
        }
        finally { _gate.Release(); }
    }

    private async Task<HealthCheckResult> RunAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_timeout);
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (!await db.Database.CanConnectAsync(timeout.Token))
                return HealthCheckResult.Unhealthy("Database is not reachable.");
            if ((await db.Database.GetPendingMigrationsAsync(timeout.Token)).Any())
                return HealthCheckResult.Unhealthy("Database has pending migrations.");
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Readiness check failed.");
            return HealthCheckResult.Unhealthy("Database check failed.");
        }
    }
}
