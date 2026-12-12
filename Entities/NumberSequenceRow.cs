using System;

namespace HMS.Domain.Entities;

public class NumberSequenceRow
{
    public Guid ScopeId { get; set; }
    public string Key { get; set; }
    public long LastValue { get; set; }
}
