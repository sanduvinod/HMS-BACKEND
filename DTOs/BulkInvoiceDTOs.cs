using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

/// <summary>The records ticked on a list screen when the user presses the Invoice button.</summary>
public class BulkInvoiceRequest
{
    public List<Guid> Ids { get; set; } = new();
}

public class BulkInvoiceSkipDto
{
    public Guid Id { get; set; }
    public string Reason { get; set; } = string.Empty;
}

/// <summary>
/// Issued holds one full invoice per record that was generated now, in the order selected; the client prints them as one job, one invoice per page.
/// Skipped holds the records that were not generated (not found or not eligible) and keep their old status. A record that was issued before is generated again; the first issue time is kept.
/// </summary>
public class BulkInvoiceResult<T>
{
    public int Requested { get; set; }
    public DateTime? IssuedAtUtc { get; set; }
    public List<T> Issued { get; set; } = new();
    public List<BulkInvoiceSkipDto> Skipped { get; set; } = new();
}
