using System;
using HMS.Domain.Common;

namespace HMS.Domain.Entities;

public class DailyClosing : BaseEntity, IMustHaveTenant
{
    public Guid HospitalId { get; set; }
    public DateOnly ClosingDate { get; set; }
    public int Revision { get; set; }
    public decimal Incoming { get; set; }
    public decimal Outgoing { get; set; }
    public int EntryCount { get; set; }
    public string ModesJson { get; set; }
    public int BillCount { get; set; }
    public decimal Billed { get; set; }
    public Guid? ClosedByUserId { get; set; }
}
