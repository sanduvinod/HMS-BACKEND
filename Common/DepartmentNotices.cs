using System;
using HMS.Application.Common.Interfaces;
using HMS.Domain.Entities;

namespace HMS.Application.Common;

/// <summary>
/// Adds a notification for the staff of one department (its sidebar menu key). The row is saved with the caller's own
/// SaveChanges, so a department is told only when the work it is told about was really saved.
/// </summary>
public static class DepartmentNotices
{
    public static void Add(IAppDbContext db, Guid hospitalId, string menuKey, string module, string title, string message,
        string entityType, string entityId, string link, string? actor) =>
        db.Notifications.Add(new Notification
        {
            HospitalId = hospitalId, MenuKey = menuKey, Module = module, Title = title, Message = message,
            EntityType = entityType, EntityId = entityId, Link = link, ActorName = actor, CreatedAtUtc = DateTime.UtcNow,
        });
}
