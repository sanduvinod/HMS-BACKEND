using System;

namespace HMS.Domain.Entities;

public class HospitalModule
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HospitalId { get; set; }
    public string ModuleKey { get; set; } = string.Empty;
    public bool IsEnabled { get; set; }
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
    public string ChangedBy { get; set; } = string.Empty;

    public Hospital Hospital { get; set; } = null!;
}
