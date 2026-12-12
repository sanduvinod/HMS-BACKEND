using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HMS.Application.Common.Interfaces;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace HMS.Application.Services;

public sealed class NotificationCompactionOptions
{
    public const string Section = "Notifications:Compaction";
    public bool Enabled { get; set; }
    public int IntervalMinutes { get; set; } = 5;
    public int MaxExceptionsPerUser { get; set; } = 5000;
    public int MaxUsersPerRun { get; set; } = 50;
    public List<Guid> HospitalIds { get; set; } = new();

    public static NotificationCompactionOptions From(IConfiguration c)
    {
        var o = new NotificationCompactionOptions();
        c.GetSection(Section).Bind(o);
        o.IntervalMinutes = Math.Clamp(o.IntervalMinutes, 1, 1440);
        o.MaxExceptionsPerUser = Math.Clamp(o.MaxExceptionsPerUser, 0, 1_000_000);
        o.MaxUsersPerRun = Math.Clamp(o.MaxUsersPerRun, 1, 5000);
        return o;
    }
}

public sealed record NotificationCompactionResult(string Outcome, int ExceptionsAdded, int ExceptionsTotal, int ExceptionsRemoved = 0);

public sealed record NotificationCompactionRunSummary(
    DateTime StartedUtc, DateTime CompletedUtc, int Examined, int Compacted, int AlreadyCompacted, int OverLimit, int Skipped, int Failed,
    long ExceptionsInserted, long ExceptionsRemoved, IReadOnlyDictionary<string, int> FailureTypes)
{
    public double DurationMs => (CompletedUtc - StartedUtc).TotalMilliseconds;
}

public class NotificationCompactor
{
    private readonly IAppDbContext _db;
    public NotificationCompactor(IAppDbContext db) { _db = db; }

    public virtual async Task<NotificationCompactionResult> CompactUser(Guid userId, int maxExceptions, CancellationToken ct = default)
    {
        if (maxExceptions <= 0) return new("Disabled", 0, 0);
        var user = await _db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.IsActive, u.IsDeleted, u.IsPlatformAdmin, u.HospitalId, HospitalActive = u.Hospital != null && u.Hospital.IsActive && !u.Hospital.IsDeleted })
            .FirstOrDefaultAsync(ct);
        if (user == null || user.IsDeleted || !user.IsActive || user.IsPlatformAdmin || user.HospitalId == null || !user.HospitalActive)
        {
            if (user != null)
                await _db.Database.ExecuteSqlRawAsync(
                    """
                    INSERT INTO "NotificationCompactionStates" ("UserId", "HospitalId", "LastRunUtc", "ExceptionCount", "LastOutcome") VALUES (@u, @h, now(), 0, 'Skipped')
                    ON CONFLICT ("UserId") DO UPDATE SET "LastRunUtc" = EXCLUDED."LastRunUtc", "LastOutcome" = EXCLUDED."LastOutcome"
                    """,
                    new object[] { new NpgsqlParameter("u", userId), new NpgsqlParameter("h", NpgsqlTypes.NpgsqlDbType.Uuid) { Value = (object?)user.HospitalId ?? DBNull.Value } }, ct);
            return new("Skipped", 0, 0);
        }
        var hospitalId = user.HospitalId.Value;

        var codes = await _db.UserRoles.IgnoreQueryFilters().AsNoTracking()
            .Where(ur => ur.UserId == userId && ur.HospitalId == hospitalId && ur.Role.HospitalId == hospitalId && ur.Role.IsActive && !ur.Role.IsDeleted)
            .SelectMany(ur => ur.Role.Permissions.Where(rp => rp.HospitalId == hospitalId && rp.Permission.IsActive).Select(rp => rp.Permission.Code))
            .ToListAsync(ct);
        var permissions = new HashSet<string>(codes.Where(PermissionCatalog.Contains), StringComparer.Ordinal);
        var scope = NotificationScope.For(_db.Notifications.AsNoTracking(), false, hospitalId, permissions.Contains);

        return await CompactInScope(scope, userId, maxExceptions, ct);
    }

    public async Task<NotificationCompactionResult> CompactInScope(NotificationScope scope, Guid userId, int maxExceptions, CancellationToken ct = default)
    {
        if (maxExceptions <= 0) return new("Disabled", 0, 0);
        var hospitalId = scope.HospitalId ?? throw new InvalidOperationException("Platform notifications are not compacted.");
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            await _db.Database.ExecuteSqlRawAsync(NotificationsService.UserLockSql, new object[] { new NpgsqlParameter("lu", userId) }, ct);
            var result = await Run(scope, userId, maxExceptions, ct);
            await _db.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO "NotificationCompactionStates" ("UserId", "HospitalId", "LastRunUtc", "ExceptionCount", "LastOutcome")
                VALUES (@u, @h, now(), @c, @o)
                ON CONFLICT ("UserId") DO UPDATE SET "HospitalId" = EXCLUDED."HospitalId", "LastRunUtc" = EXCLUDED."LastRunUtc",
                  "ExceptionCount" = EXCLUDED."ExceptionCount", "LastOutcome" = EXCLUDED."LastOutcome"
                """,
                new object[] { new NpgsqlParameter("u", userId), new NpgsqlParameter("h", hospitalId), new NpgsqlParameter("c", result.ExceptionsTotal), new NpgsqlParameter("o", result.Outcome) }, ct);
            await tx.CommitAsync(ct);
            return result;
        });
    }

    private async Task<NotificationCompactionResult> Run(NotificationScope scope, Guid userId, int maxExceptions, CancellationToken ct)
    {
        var marks = await _db.NotificationReadMarks.AsNoTracking().Where(m => m.UserId == userId && m.HospitalId == scope.HospitalId).ToListAsync(ct);
        var parameters = new List<NpgsqlParameter>();
        var uncoveredSql = NotificationsService.UncoveredSql(NotificationsService.Effective(marks, scope), parameters);
        var scopeKeys = scope.AllKeys ? new[] { NotificationsService.AllKeysMark } : scope.Keys.OrderBy(k => k, StringComparer.Ordinal).Distinct().ToArray();
        if (scopeKeys.Length == 0) return new("NoScope", 0, 0);
        var keyFilter = scope.AllKeys ? "" : "AND n.\"MenuKey\" = ANY(@keys)";
        var existingTime = marks.Where(m => scopeKeys.Contains(m.MenuKey)).Select(m => (DateTime?)m.ReadUpToUtc).DefaultIfEmpty(null).Max();
        var sql = $$"""
            WITH snap AS (SELECT txid_snapshot_xmin(txid_current_snapshot()) AS x, statement_timestamp() AS t),
            cur AS (SELECT count(*)::int AS c FROM "NotificationUnreadExceptions" WHERE "UserId" = @u),
            head AS (SELECT GREATEST(@max - (SELECT c FROM cur), 0) AS h),
            cand AS (
              SELECT n."Id", n."CreatedAtUtc" FROM "Notifications" n, snap
              WHERE n."HospitalId" = @h {{keyFilter}} {{uncoveredSql}}
                AND n."CreatedXid" < snap.x AND n."CreatedAtUtc" <= snap.t
                AND NOT EXISTS (SELECT 1 FROM "NotificationReads" r WHERE r."NotificationId" = n."Id" AND r."UserId" = @u)
              ORDER BY n."CreatedAtUtc", n."Id"
              LIMIT (SELECT h + 1 FROM head)),
            cut AS (SELECT GREATEST(snap.t, @et) AS tf FROM snap),
            fits AS (SELECT (SELECT count(*) FROM cand) <= (SELECT h FROM head) AS ok),
            moves AS (
              SELECT EXISTS (SELECT 1 FROM "Notifications" n, snap, cut
                WHERE n."HospitalId" = @h {{keyFilter}} {{uncoveredSql}}
                  AND n."CreatedXid" < snap.x AND n."CreatedAtUtc" <= cut.tf) AS yes),
            ins AS (
              INSERT INTO "NotificationUnreadExceptions" ("UserId", "NotificationId", "HospitalId")
              SELECT @u, cand."Id", @h FROM cand, cut, fits WHERE fits.ok AND cand."CreatedAtUtc" <= cut.tf ORDER BY cand."Id"
              ON CONFLICT DO NOTHING RETURNING 1),
            mark AS (
              INSERT INTO "NotificationReadMarks" ("UserId", "MenuKey", "HospitalId", "ReadUpToXid", "ReadUpToUtc")
              SELECT @u, k, @h, snap.x, cut.tf FROM snap, cut, fits, moves, unnest(@scope) AS k WHERE fits.ok AND moves.yes ORDER BY k
              ON CONFLICT ("UserId", "MenuKey") DO UPDATE SET
                "ReadUpToXid" = CASE WHEN "NotificationReadMarks"."HospitalId" IS NOT DISTINCT FROM EXCLUDED."HospitalId" THEN GREATEST("NotificationReadMarks"."ReadUpToXid", EXCLUDED."ReadUpToXid") ELSE EXCLUDED."ReadUpToXid" END,
                "ReadUpToUtc" = CASE WHEN "NotificationReadMarks"."HospitalId" IS NOT DISTINCT FROM EXCLUDED."HospitalId" THEN GREATEST("NotificationReadMarks"."ReadUpToUtc", EXCLUDED."ReadUpToUtc") ELSE EXCLUDED."ReadUpToUtc" END,
                "PressedXid" = CASE WHEN "NotificationReadMarks"."HospitalId" IS NOT DISTINCT FROM EXCLUDED."HospitalId" THEN "NotificationReadMarks"."PressedXid" ELSE NULL END,
                "PressedUtc" = CASE WHEN "NotificationReadMarks"."HospitalId" IS NOT DISTINCT FROM EXCLUDED."HospitalId" THEN "NotificationReadMarks"."PressedUtc" ELSE NULL END,
                "HospitalId" = EXCLUDED."HospitalId"
              RETURNING 1),
            orphan AS (
              DELETE FROM "NotificationUnreadExceptions" e
              WHERE e."UserId" = @u AND EXISTS (SELECT 1 FROM "NotificationReads" r WHERE r."NotificationId" = e."NotificationId" AND r."UserId" = @u)
              RETURNING 1)
            SELECT CASE WHEN NOT (SELECT ok FROM fits) THEN 'OverLimit' WHEN (SELECT yes FROM moves) THEN 'Advanced' ELSE 'NothingToDo' END AS "Outcome",
                   (SELECT count(*) FROM cand, cut, fits WHERE fits.ok AND cand."CreatedAtUtc" <= cut.tf)::int AS "Added",
                   ((SELECT c FROM cur) + (SELECT count(*) FROM cand, cut, fits WHERE fits.ok AND cand."CreatedAtUtc" <= cut.tf) - (SELECT count(*) FROM orphan))::int AS "Total",
                   (SELECT count(*) FROM orphan)::int AS "Removed"
            """;
        parameters.Add(new("u", userId));
        parameters.Add(new("h", scope.HospitalId!.Value));
        parameters.Add(new("max", maxExceptions));
        parameters.Add(new("et", NpgsqlTypes.NpgsqlDbType.TimestampTz) { Value = existingTime.HasValue ? DateTime.SpecifyKind(existingTime.Value, DateTimeKind.Utc) : DBNull.Value });
        parameters.Add(new("scope", scopeKeys));
        if (!scope.AllKeys) parameters.Add(new("keys", scope.Keys.ToArray()));
        var row = (await _db.Database.SqlQueryRaw<CompactionRow>(sql, parameters.ToArray()).ToListAsync(ct)).Single();
        return new(row.Outcome, row.Added, row.Total, row.Removed);
    }

    private sealed class CompactionRow
    {
        public string Outcome { get; set; } = "";
        public int Added { get; set; }
        public int Total { get; set; }
        public int Removed { get; set; }
    }
}

/// <summary>Background worker: every IntervalMinutes compacts the MaxUsersPerRun hospital users compacted longest ago. Off unless Notifications:Compaction:Enabled.</summary>
public sealed class NotificationCompactionWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IConfiguration _config;
    private readonly ILogger<NotificationCompactionWorker> _logger;

    public NotificationCompactionWorker(IServiceScopeFactory scopes, IConfiguration config, ILogger<NotificationCompactionWorker> logger)
    {
        _scopes = scopes; _config = config; _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken); } catch (OperationCanceledException) { return; }
        while (!stoppingToken.IsCancellationRequested)
        {
            var options = NotificationCompactionOptions.From(_config);
            if (options.Enabled)
            {
                var started = DateTime.UtcNow;
                try { await RunOnce(options, stoppingToken); }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Notification compaction run aborted before finishing: {ErrorType} after {DurationMs} ms", ex.GetType().Name, (DateTime.UtcNow - started).TotalMilliseconds);
                }
            }
            try { await Task.Delay(TimeSpan.FromMinutes(options.IntervalMinutes), stoppingToken); } catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>At most this many individual user failures are logged in detail per run; the rest are only counted (by exception type) in the summary.</summary>
    public const int MaxDetailedFailuresPerRun = 3;

    public async Task<NotificationCompactionRunSummary> RunOnce(NotificationCompactionOptions options, CancellationToken ct)
    {
        var started = DateTime.UtcNow;
        List<Guid> ids;
        using (var scope = _scopes.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var only = options.HospitalIds;
            ids = await db.Users.IgnoreQueryFilters().AsNoTracking()
                .Where(u => only.Count == 0 || only.Contains(u.HospitalId!.Value))
                .Where(u => u.IsActive && !u.IsDeleted && !u.IsPlatformAdmin && u.HospitalId != null && u.Hospital != null && u.Hospital.IsActive && !u.Hospital.IsDeleted)
                .Select(u => new { u.Id, Last = db.NotificationCompactionStates.Where(s => s.UserId == u.Id).Select(s => (DateTime?)s.LastRunUtc).FirstOrDefault() })
                // Never-compacted users first, then the one compacted longest ago. (An earlier "Last.HasValue" ordering translated to a NULL/TRUE subquery that put
                // users WITH a state first, so the same first batch was reprocessed forever and the rest never reached.)
                .OrderBy(x => x.Last == null ? 0 : 1).ThenBy(x => x.Last)
                .Take(options.MaxUsersPerRun).Select(x => x.Id).ToListAsync(ct);
        }
        int compacted = 0, already = 0, over = 0, skipped = 0, failed = 0; long inserted = 0, removed = 0;
        var failureTypes = new Dictionary<string, int>();
        foreach (var id in ids)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var scope = _scopes.CreateScope();
                var r = await scope.ServiceProvider.GetRequiredService<NotificationCompactor>().CompactUser(id, options.MaxExceptionsPerUser, ct);
                inserted += r.ExceptionsAdded; removed += r.ExceptionsRemoved;
                switch (r.Outcome)
                {
                    case "Advanced": compacted++; break;
                    case "NothingToDo": already++; break;
                    case "OverLimit": over++; break;
                    default: skipped++; break;   // Skipped, NoScope, Disabled
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++;
                failureTypes[ex.GetType().Name] = failureTypes.GetValueOrDefault(ex.GetType().Name) + 1;
                // user id only (no notification content); detail for the first few failures, the rest are counted in the summary
                if (failed <= MaxDetailedFailuresPerRun) _logger.LogWarning(ex, "Notification compaction failed for user {UserId}; continuing with the others", id);
            }
        }
        var summary = new NotificationCompactionRunSummary(started, DateTime.UtcNow, ids.Count, compacted, already, over, skipped, failed, inserted, removed, failureTypes);
        _logger.Log(failed > 0 ? LogLevel.Warning : LogLevel.Information,
            "Notification compaction run completed: started {StartedUtc:o} completed {CompletedUtc:o} durationMs {DurationMs:F0} examined {Examined} compacted {Compacted} alreadyCompacted {AlreadyCompacted} overLimit {OverLimit} skipped {Skipped} failed {Failed} exceptionRowsInserted {ExceptionRowsInserted} exceptionRowsRemoved {ExceptionRowsRemoved} batchSize {BatchSize} exceptionLimit {ExceptionLimit} failureTypes {FailureTypes}",
            summary.StartedUtc, summary.CompletedUtc, summary.DurationMs, summary.Examined, summary.Compacted, summary.AlreadyCompacted, summary.OverLimit, summary.Skipped, summary.Failed,
            summary.ExceptionsInserted, summary.ExceptionsRemoved, options.MaxUsersPerRun, options.MaxExceptionsPerUser,
            summary.FailureTypes.Count == 0 ? "none" : string.Join(",", summary.FailureTypes.Select(k => $"{k.Key}:{k.Value}")));
        return summary;
    }
}
