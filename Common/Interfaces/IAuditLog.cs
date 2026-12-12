using System;

namespace HMS.Application.Common.Interfaces;

public interface IAuditLog
{
    void Record(string action, string entityType, string? entityId, object? details = null, Guid? hospitalId = null, Guid? actorUserId = null);
}
