using System;

namespace HMS.Domain.Entities;

public class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? HospitalId { get; set; }
    public string MenuKey { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? Link { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? ActorName { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public long CreatedXid { get; set; }
}

public class NotificationRead
{
    public Guid NotificationId { get; set; }
    public Guid UserId { get; set; }
    public DateTime ReadAtUtc { get; set; } = DateTime.UtcNow;
}

public class NotificationReadMark
{
    public Guid UserId { get; set; }
    public string MenuKey { get; set; } = string.Empty;
    public Guid? HospitalId { get; set; }
    public long ReadUpToXid { get; set; }
    public DateTime ReadUpToUtc { get; set; }
    public long? PressedXid { get; set; }
    public DateTime? PressedUtc { get; set; }
}

public class NotificationUnreadException
{
    public Guid UserId { get; set; }
    public Guid NotificationId { get; set; }
    public Guid? HospitalId { get; set; }
}

public class NotificationCompactionState
{
    public Guid UserId { get; set; }
    public Guid? HospitalId { get; set; }
    public DateTime LastRunUtc { get; set; }
    public int ExceptionCount { get; set; }
    public string LastOutcome { get; set; } = string.Empty;
}
