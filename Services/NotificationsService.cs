using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using HMS.Application.Common.Interfaces;
using HMS.Application.Security;
using HMS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HMS.Application.Services;

public class NotificationItemDto
{
    public Guid Id { get; set; }
    public string Module { get; set; } = "";
    public string MenuKey { get; set; } = "";
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? Link { get; set; }
    public string? ActorName { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public bool Read { get; set; }
}

public class NotificationListDto
{
    public List<NotificationItemDto> Items { get; set; } = new();
    public int UnreadCount { get; set; }
    public List<string> Modules { get; set; } = new();
}

public class MarkNotificationsReadRequest
{
    public List<Guid>? Ids { get; set; }
    public bool All { get; set; }
}

public sealed record NotificationScope(IQueryable<Notification> Query, List<string> Modules, bool AllKeys, List<string> Keys, Guid? HospitalId)
{
    public static NotificationScope For(IQueryable<Notification> all, bool isPlatformAdmin, Guid? hospitalIdOrNull, Func<string, bool> has)
    {
        if (isPlatformAdmin)
            return new NotificationScope(all.Where(n => n.HospitalId == null), new List<string> { "Hospitals", "Subscriptions" }, true, new List<string>(), null);
        var hospitalId = hospitalIdOrNull ?? Guid.Empty;
        var q = all.Where(n => n.HospitalId == hospitalId);
        var allowed = NavigationCatalog.All
            .Where(m => !m.IsPlatformAdmin && (m.RequiredPermissions.Length == 0 || m.RequiredPermissions.Any(has)))
            .ToList();
        if (has(Permissions.NotificationsAll))
            return new NotificationScope(q, NavigationCatalog.All.Where(m => !m.IsPlatformAdmin && m.ShowInSidebar).Select(m => m.Label).Distinct().ToList(), true, new List<string>(), hospitalId);
        var keys = allowed.Select(m => m.Key).ToList();
        return new NotificationScope(q.Where(n => keys.Contains(n.MenuKey)), allowed.Where(m => m.ShowInSidebar).Select(m => m.Label).Distinct().ToList(), false, keys, hospitalId);
    }
}

public class NotificationsService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _user;

    private readonly IDoctorAccess _doctors;

    public NotificationsService(IAppDbContext db, ICurrentUserService user, IDoctorAccess? doctors = null)
    {
        _db = db;
        _user = user;
        _doctors = doctors ?? NoDoctorAccess.Instance;
    }

    private NotificationScope Visible() => NotificationScope.For(_db.Notifications.AsNoTracking(), _user.IsPlatformAdmin, _user.HospitalId, _user.Has);

    // Notification text carries patient names, so a doctor-restricted user only gets patient-related notifications for their own patients.
    private async Task<NotificationScope> VisibleAsync()
    {
        var scope = Visible();
        var mine = await _doctors.AssignedPatientIdsAsync();
        if (mine == null) return scope;
        var db = _db;
        var q = scope.Query.Where(n => n.EntityType == null
            || n.EntityType == "Employee" || n.EntityType == "FloorDuty" || n.EntityType == "Hospital" || n.EntityType == "HousekeepingTask" || n.EntityType == "WorkTask"
            || (n.EntityType == "Patient" && mine.Any(p => p.ToString() == n.EntityId))
            || (n.EntityType == "Appointment" && db.Appointments.Any(x => x.Id.ToString() == n.EntityId && mine.Contains(x.PatientId)))
            || (n.EntityType == "DiagnosticOrder" && db.DiagnosticOrders.Any(x => x.Id.ToString() == n.EntityId && mine.Contains(x.PatientId)))
            || (n.EntityType == "OpInvoice" && db.OpInvoices.Any(x => x.Id.ToString() == n.EntityId && mine.Contains(x.PatientId)))
            || (n.EntityType == "PharmacySale" && db.PharmacySales.Any(x => x.Id.ToString() == n.EntityId && x.PatientId != null && mine.Contains(x.PatientId.Value)))
            || (n.EntityType == "Admission" && db.Admissions.Any(x => x.Id.ToString() == n.EntityId && mine.Contains(x.PatientId)))
            || (n.EntityType == "PatientAssignment" && db.PatientAssignments.Any(x => x.Id.ToString() == n.EntityId && mine.Contains(x.PatientId))));
        return scope with { Query = q };
    }

    internal const string UserLockSql = "SELECT pg_advisory_xact_lock(hashtextextended('notif:' || @lu::text, 0))";
    internal const string AllKeysMark = "*";

    private async Task<List<NotificationReadMark>> LoadMarks(NotificationScope scope)
    {
        var userId = _user.UserId ?? Guid.Empty;
        var hospitalId = scope.HospitalId;
        return Effective(await _db.NotificationReadMarks.AsNoTracking().Where(m => m.UserId == userId && m.HospitalId == hospitalId).ToListAsync(), scope);
    }

    internal static List<NotificationReadMark> Effective(List<NotificationReadMark> marks, NotificationScope scope)
    {
        if (scope.AllKeys || scope.Keys.Count == 0) return marks;
        var result = marks.Where(m => m.MenuKey == AllKeysMark).ToList();
        foreach (var group in marks.Where(m => m.MenuKey != AllKeysMark).GroupBy(m => (m.ReadUpToXid, m.ReadUpToUtc)))
        {
            var keys = group.Select(m => m.MenuKey).ToHashSet();
            if (scope.Keys.All(keys.Contains))
                result.Add(new NotificationReadMark { UserId = group.First().UserId, MenuKey = AllKeysMark, HospitalId = group.First().HospitalId, ReadUpToXid = group.Key.ReadUpToXid, ReadUpToUtc = group.Key.ReadUpToUtc });
            else result.AddRange(group);
        }
        return result;
    }

    private sealed class Rebind : ExpressionVisitor
    {
        private readonly ParameterExpression _from, _to;
        public Rebind(ParameterExpression from, ParameterExpression to) { _from = from; _to = to; }
        protected override Expression VisitParameter(ParameterExpression node) => node == _from ? _to : base.VisitParameter(node);
    }

    internal static Expression<Func<Notification, bool>>? UncoveredPredicate(List<NotificationReadMark> marks)
    {
        var n = Expression.Parameter(typeof(Notification), "n");
        Expression? body = null;
        void And(Expression<Func<Notification, bool>> e)
        {
            var inner = new Rebind(e.Parameters[0], n).Visit(e.Body)!;
            body = body == null ? inner : Expression.AndAlso(body, inner);
        }
        foreach (var all in marks.Where(m => m.MenuKey == AllKeysMark))
        {
            var x = all.ReadUpToXid; var t = all.ReadUpToUtc;
            And(m => m.CreatedXid >= x || m.CreatedAtUtc > t);
        }
        foreach (var group in marks.Where(m => m.MenuKey != AllKeysMark).GroupBy(m => (m.ReadUpToXid, m.ReadUpToUtc)))
        {
            var keys = group.Select(m => m.MenuKey).ToList(); var x = group.Key.ReadUpToXid; var t = group.Key.ReadUpToUtc;
            And(m => !keys.Contains(m.MenuKey) || m.CreatedXid >= x || m.CreatedAtUtc > t);
        }
        return body == null ? null : Expression.Lambda<Func<Notification, bool>>(body, n);
    }

    internal static string UncoveredSql(List<NotificationReadMark> marks, List<NpgsqlParameter> parameters)
    {
        var uncovered = new System.Text.StringBuilder();
        var starNo = 0;
        foreach (var star in marks.Where(m => m.MenuKey == AllKeysMark))
        {
            starNo++;
            uncovered.Append($" AND (n.\"CreatedXid\" >= @sx{starNo} OR n.\"CreatedAtUtc\" > @st{starNo})");
            parameters.Add(new($"sx{starNo}", star.ReadUpToXid)); parameters.Add(new($"st{starNo}", DateTime.SpecifyKind(star.ReadUpToUtc, DateTimeKind.Utc)));
        }
        var groupNo = 0;
        foreach (var group in marks.Where(m => m.MenuKey != AllKeysMark).GroupBy(m => (m.ReadUpToXid, m.ReadUpToUtc)))
        {
            groupNo++;
            uncovered.Append($" AND (n.\"MenuKey\" <> ALL(@gk{groupNo}) OR n.\"CreatedXid\" >= @gx{groupNo} OR n.\"CreatedAtUtc\" > @gt{groupNo})");
            parameters.Add(new($"gk{groupNo}", group.Select(m => m.MenuKey).ToArray()));
            parameters.Add(new($"gx{groupNo}", group.Key.ReadUpToXid));
            parameters.Add(new($"gt{groupNo}", DateTime.SpecifyKind(group.Key.ReadUpToUtc, DateTimeKind.Utc)));
        }
        return uncovered.ToString();
    }

    private static IQueryable<Notification> Uncovered(IQueryable<Notification> q, List<NotificationReadMark> marks)
    {
        var p = UncoveredPredicate(marks);
        return p == null ? q : q.Where(p);
    }

    private static bool Covered(string menuKey, long createdXid, DateTime createdAtUtc, List<NotificationReadMark> marks) =>
        marks.Any(m => (m.MenuKey == AllKeysMark || m.MenuKey == menuKey) && createdXid < m.ReadUpToXid && createdAtUtc <= m.ReadUpToUtc);

    private IQueryable<Notification> UncoveredUnread(IQueryable<Notification> q, List<NotificationReadMark> marks)
    {
        var userId = _user.UserId ?? Guid.Empty;
        return Uncovered(q, marks).Where(n => !_db.NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == userId));
    }

    private IQueryable<Notification>? ExceptionUnread(IQueryable<Notification> q, List<NotificationReadMark> marks)
    {
        var userId = _user.UserId ?? Guid.Empty;
        var un = UncoveredPredicate(marks);
        if (un == null) return null;
        var covered = Expression.Lambda<Func<Notification, bool>>(Expression.Not(un.Body), un.Parameters);
        return _db.NotificationUnreadExceptions.AsNoTracking().Where(e => e.UserId == userId)
            .Join(q, e => e.NotificationId, n => n.Id, (e, n) => n)
            .Where(covered)
            .Where(n => !_db.NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == userId));
    }

    private async Task<int> CountUnread(IQueryable<Notification> q, List<NotificationReadMark> marks)
    {
        var count = await UncoveredUnread(q, marks).CountAsync();
        var exceptions = ExceptionUnread(q, marks);
        return exceptions == null ? count : count + await exceptions.CountAsync();
    }

    public async Task<NotificationListDto> List(bool unreadOnly, string? module, int take)
    {
        var userId = _user.UserId ?? Guid.Empty;
        var scope = await VisibleAsync();
        var marks = await LoadMarks(scope);
        var unreadCount = await CountUnread(scope.Query, marks);
        var q = scope.Query;
        if (!string.IsNullOrWhiteSpace(module)) q = q.Where(n => n.Module == module);
        if (unreadOnly)
        {
            var exceptions = ExceptionUnread(q, marks);
            q = exceptions == null ? UncoveredUnread(q, marks) : UncoveredUnread(q, marks).Concat(exceptions);
        }
        var rows = await q.OrderByDescending(n => n.CreatedAtUtc).Take(Math.Clamp(take, 1, 200))
            .Select(n => new
            {
                Item = new NotificationItemDto
                {
                    Id = n.Id, Module = n.Module, MenuKey = n.MenuKey, Title = n.Title, Message = n.Message, Link = n.Link,
                    ActorName = n.ActorName, CreatedAtUtc = n.CreatedAtUtc,
                    Read = _db.NotificationReads.Any(r => r.NotificationId == n.Id && r.UserId == userId),
                },
                n.CreatedXid,
            }).ToListAsync();
        var coveredIds = rows.Where(r => !r.Item.Read && Covered(r.Item.MenuKey, r.CreatedXid, r.Item.CreatedAtUtc, marks)).Select(r => r.Item.Id).ToList();
        if (coveredIds.Count > 0)
        {
            var excepted = (await _db.NotificationUnreadExceptions.AsNoTracking()
                .Where(e => e.UserId == userId && coveredIds.Contains(e.NotificationId)).Select(e => e.NotificationId).ToListAsync()).ToHashSet();
            foreach (var r in rows)
                if (!r.Item.Read && coveredIds.Contains(r.Item.Id) && !excepted.Contains(r.Item.Id)) r.Item.Read = true;
        }
        return new NotificationListDto { Items = rows.Select(r => r.Item).ToList(), UnreadCount = unreadCount, Modules = scope.Modules };
    }

    public async Task<int> UnreadCount()
    {
        var scope = await VisibleAsync();
        return await CountUnread(scope.Query, await LoadMarks(scope));
    }

    public async Task<int> MarkRead(MarkNotificationsReadRequest request)
    {
        var userId = _user.UserId ?? throw new InvalidOperationException("Not signed in.");
        var scope = await VisibleAsync();
        if (request.All) return await MarkAllRead(scope, userId);

        var ids = (request.Ids ?? new List<Guid>()).Distinct().ToList();
        if (ids.Count == 0) return 0;
        var marks = await LoadMarks(scope);
        var candidates = scope.Query.Where(n => ids.Contains(n.Id));
        var toMark = await UncoveredUnread(candidates, marks).Select(n => n.Id).ToListAsync();
        var exceptions = ExceptionUnread(candidates, marks);
        if (exceptions != null) toMark = toMark.Concat(await exceptions.Select(n => n.Id).ToListAsync()).Distinct().ToList();
        var now = DateTime.UtcNow;
        _db.NotificationReads.AddRange(toMark.Select(id => new NotificationRead { NotificationId = id, UserId = userId, ReadAtUtc = now }));
        await _db.SaveChangesAsync();
        if (toMark.Count > 0)
            await _db.NotificationUnreadExceptions.Where(e => e.UserId == userId && toMark.Contains(e.NotificationId)).ExecuteDeleteAsync();
        return toMark.Count;
    }

    private async Task<int> MarkAllRead(NotificationScope scope, Guid userId)
    {
        var strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await _db.Database.BeginTransactionAsync();
            await _db.Database.ExecuteSqlRawAsync(UserLockSql, new NpgsqlParameter("lu", userId));
            var marked = await MarkAllReadCore(scope, userId);
            await tx.CommitAsync();
            return marked;
        });
    }

    private async Task<int> MarkAllReadCore(NotificationScope scope, Guid userId)
    {
        var platform = scope.HospitalId == null;
        var hospital = platform ? "n.\"HospitalId\" IS NULL" : "n.\"HospitalId\" = @h";
        var marks = await LoadMarks(scope);
        var parameters = new List<NpgsqlParameter>();
        var uncoveredSql = UncoveredSql(marks, parameters);
        var keyFilter = scope.AllKeys ? "" : "AND n.\"MenuKey\" = ANY(@keys)";
        var scopeKeys = scope.AllKeys ? new[] { AllKeysMark } : scope.Keys.OrderBy(k => k, StringComparer.Ordinal).Distinct().ToArray();
        var sql = $$"""
            WITH snap AS (SELECT txid_snapshot_xmin(txid_current_snapshot()) AS x, statement_timestamp() AS t),
            unread AS (
              SELECT n."Id", (n."CreatedXid" < snap.x AND n."CreatedAtUtc" <= snap.t) AS covered
              FROM "Notifications" n CROSS JOIN snap
              WHERE {{hospital}} {{keyFilter}} {{uncoveredSql}}
                AND NOT EXISTS (SELECT 1 FROM "NotificationReads" r WHERE r."NotificationId" = n."Id" AND r."UserId" = @u)),
            exc AS (
              SELECT n."Id" FROM "NotificationUnreadExceptions" e JOIN "Notifications" n ON n."Id" = e."NotificationId"
              WHERE e."UserId" = @u AND {{hospital}} {{keyFilter}}
                AND NOT EXISTS (SELECT 1 FROM "NotificationReads" r WHERE r."NotificationId" = n."Id" AND r."UserId" = @u)),
            tail AS (
              INSERT INTO "NotificationReads" ("NotificationId", "UserId", "ReadAtUtc")
              SELECT "Id", @u, now() FROM unread WHERE NOT covered ORDER BY "Id"
              ON CONFLICT DO NOTHING RETURNING 1),
            del AS (
              DELETE FROM "NotificationUnreadExceptions" e USING "Notifications" n
              WHERE e."UserId" = @u AND n."Id" = e."NotificationId" AND {{hospital}} {{keyFilter}} RETURNING 1),
            mark AS (
              INSERT INTO "NotificationReadMarks" ("UserId", "MenuKey", "HospitalId", "ReadUpToXid", "ReadUpToUtc", "PressedXid", "PressedUtc")
              SELECT @u, k, @hm, snap.x, snap.t, snap.x, snap.t FROM snap, unnest(@scope) AS k ORDER BY k
              ON CONFLICT ("UserId", "MenuKey") DO UPDATE SET
                "ReadUpToXid" = CASE WHEN "NotificationReadMarks"."HospitalId" IS NOT DISTINCT FROM EXCLUDED."HospitalId" THEN GREATEST("NotificationReadMarks"."ReadUpToXid", EXCLUDED."ReadUpToXid") ELSE EXCLUDED."ReadUpToXid" END,
                "ReadUpToUtc" = CASE WHEN "NotificationReadMarks"."HospitalId" IS NOT DISTINCT FROM EXCLUDED."HospitalId" THEN GREATEST("NotificationReadMarks"."ReadUpToUtc", EXCLUDED."ReadUpToUtc") ELSE EXCLUDED."ReadUpToUtc" END,
                "PressedXid" = CASE WHEN "NotificationReadMarks"."HospitalId" IS NOT DISTINCT FROM EXCLUDED."HospitalId" THEN GREATEST("NotificationReadMarks"."PressedXid", EXCLUDED."PressedXid") ELSE EXCLUDED."PressedXid" END,
                "PressedUtc" = CASE WHEN "NotificationReadMarks"."HospitalId" IS NOT DISTINCT FROM EXCLUDED."HospitalId" THEN GREATEST("NotificationReadMarks"."PressedUtc", EXCLUDED."PressedUtc") ELSE EXCLUDED."PressedUtc" END,
                "HospitalId" = EXCLUDED."HospitalId"
              RETURNING 1)
            SELECT (SELECT count(*) FROM (SELECT "Id" FROM unread UNION SELECT "Id" FROM exc) a)::bigint AS "Value"
            """;
        parameters.Add(new("u", userId));
        parameters.Add(new("hm", NpgsqlTypes.NpgsqlDbType.Uuid) { Value = (object?)scope.HospitalId ?? DBNull.Value });
        parameters.Add(new("scope", scopeKeys));
        if (!platform) parameters.Add(new("h", scope.HospitalId!.Value));
        if (!scope.AllKeys) parameters.Add(new("keys", scope.Keys.ToArray()));
        var marked = await _db.Database.SqlQueryRaw<long>(sql, parameters.ToArray()).ToListAsync();
        return (int)marked.Single();
    }
}
