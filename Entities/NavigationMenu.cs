using System;

namespace HMS.Domain.Entities;

public class NavigationMenuItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Key { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string Section { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsPlatformAdmin { get; set; }
    public bool ShowInSidebar { get; set; } = true;
    public string[] RequiredPermissions { get; set; } = Array.Empty<string>();
    public bool IsActive { get; set; } = true;
}
