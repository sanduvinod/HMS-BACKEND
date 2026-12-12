using System;
using System.Text.Json;
using HMS.Application.Common.Interfaces;
using HMS.Domain.Entities;

namespace HMS.Application.Security;

public sealed class AuditLog : IAuditLog
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public AuditLog(IAppDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public void Record(string action, string entityType, string? entityId, object? details = null, Guid? hospitalId = null, Guid? actorUserId = null)
    {
        _db.AuditEvents.Add(new AuditEvent
        {
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            DetailsJson = details == null ? null : JsonSerializer.Serialize(details),
            HospitalId = hospitalId ?? _currentUser.HospitalId,
            ActorUserId = actorUserId ?? _currentUser.UserId,
            IpAddress = _currentUser.IpAddress,
            OccurredAtUtc = DateTime.UtcNow
        });
    }
}
