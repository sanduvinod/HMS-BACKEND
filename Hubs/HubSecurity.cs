using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using HMS.Application.Common.Interfaces;
using HMS.Application.Security;

namespace HMS.API.Hubs;

public static class HubAccess
{
    public static async Task<AccessLoadResult> LoadAsync(ClaimsPrincipal? user, IAccessSnapshotLoader loader, CancellationToken ct = default)
    {
        var id = user?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(id, out var userId))
            return new(null, "Invalid account.");
        var result = await loader.LoadAsync(userId, user!.FindFirst("security_stamp")?.Value, user.FindFirst("hospital_id")?.Value, ct);
        if (!result.Succeeded) return result;
        if (result.Snapshot!.MustChangePassword)
            return new(null, "Password change required.");
        if (result.Snapshot.SubscriptionExpired)
            return new(null, SubscriptionRules.ExpiredMessage);
        return result;
    }
}

public sealed class HubAccessFilter : IHubFilter
{
    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocationContext, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        await Authorize(invocationContext.Context, invocationContext.ServiceProvider);
        return await next(invocationContext);
    }

    public async Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next)
    {
        await Authorize(context.Context, context.ServiceProvider);
        await next(context);
    }

    private static async Task Authorize(HubCallerContext caller, IServiceProvider services)
    {
        var result = await HubAccess.LoadAsync(caller.User, services.GetRequiredService<IAccessSnapshotLoader>());
        if (!result.Succeeded)
        {
            caller.Abort();
            throw new HubException(result.FailureReason ?? "Access denied.");
        }
        services.GetRequiredService<RequestAccess>().Current = result.Snapshot;
    }
}

public sealed class HubConnectionRegistry
{
    public sealed record Entry(HubCallerContext Context, Guid UserId, Guid HospitalId);

    private readonly ConcurrentDictionary<string, Entry> _connections = new();

    public void Add(HubCallerContext context, Guid userId, Guid hospitalId) =>
        _connections[context.ConnectionId] = new Entry(context, userId, hospitalId);

    public void Remove(string connectionId) => _connections.TryRemove(connectionId, out _);

    public Entry[] Snapshot(Guid? hospitalId = null) =>
        _connections.Values.Where(e => hospitalId == null || e.HospitalId == hospitalId).ToArray();
}

public sealed class HubConnectionRevalidator : BackgroundService, IAccessChangeNotifier
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    private readonly HubConnectionRegistry _registry;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<HubConnectionRevalidator> _logger;
    private readonly SemaphoreSlim _wake = new(0);
    private readonly ConcurrentQueue<Guid?> _pending = new();

    private readonly AccessSnapshotCache _snapshotCache;

    public HubConnectionRevalidator(HubConnectionRegistry registry, IServiceScopeFactory scopes, ILogger<HubConnectionRevalidator> logger, AccessSnapshotCache snapshotCache)
    {
        _snapshotCache = snapshotCache;
        _registry = registry;
        _scopes = scopes;
        _logger = logger;
    }

    public void AccessChanged(Guid? hospitalId)
    {
        _snapshotCache.Invalidate(hospitalId);
        _pending.Enqueue(hospitalId);
        _wake.Release();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await _wake.WaitAsync(Interval, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
            if (stoppingToken.IsCancellationRequested) break;
            while (_pending.TryDequeue(out _)) { }
            try
            {
                await RevalidateAllAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Live connection re-check failed.");
            }
        }
    }

    public async Task<int> RevalidateAllAsync(CancellationToken ct = default)
    {
        var closed = 0;
        foreach (var entry in _registry.Snapshot())
        {
            using var scope = _scopes.CreateScope();
            var result = await HubAccess.LoadAsync(entry.Context.User, scope.ServiceProvider.GetRequiredService<IAccessSnapshotLoader>(), ct);
            if (result.Succeeded && result.Snapshot!.HospitalId == entry.HospitalId) continue;
            entry.Context.Abort();
            _registry.Remove(entry.Context.ConnectionId);
            closed++;
        }
        return closed;
    }
}

public sealed class SignalRRealtimeNotifier : IRealtimeNotifier
{
    private readonly IHubContext<QueueHub> _hub;
    public SignalRRealtimeNotifier(IHubContext<QueueHub> hub) => _hub = hub;

    public Task PublishAsync(Guid hospitalId, string eventName, object payload) =>
        _hub.Clients.Group(QueueHub.GroupFor(hospitalId)).SendAsync(eventName, payload);
}
