using System;
using System.Collections.Generic;

namespace HMS.Application.DTOs;

public class PayoutQuery
{
    public string? Recipient { get; set; }      // doctor / referral doctor name
    public string? Patient { get; set; }        // patient name
    public string? Uhid { get; set; }
    public string? PatientType { get; set; }    // OP | IP
    public string? Category { get; set; }
    public string? Bill { get; set; }
    public string? Status { get; set; }         // Pending | Settled
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class PayoutCategoryTotalDto
{
    public string Category { get; set; } = "";
    public decimal BilledAmount { get; set; }
    public decimal RecipientPercent { get; set; }
    public decimal RecipientAmount { get; set; }
    public decimal HospitalPercent { get; set; }
    public decimal HospitalAmount { get; set; }
}

public class PayoutSummaryDto
{
    public decimal Today { get; set; }
    public decimal Week { get; set; }
    public decimal Month { get; set; }
    public decimal Year { get; set; }
    public decimal Settled { get; set; }
    public decimal Outstanding { get; set; }
    public decimal HospitalRetained { get; set; }
    public int RecipientCount { get; set; }
    public int PatientCount { get; set; }
    public int PendingSettlements { get; set; }
    public List<PayoutCategoryTotalDto> Categories { get; set; } = new();
}

public class PayoutRecipientDto
{
    public Guid RecipientId { get; set; }
    public string RecipientName { get; set; } = "";
    public int PatientCount { get; set; }
    public int BillCount { get; set; }
    /// <summary>Net total of the bills this recipient earns on (what the hospital generated).</summary>
    public decimal GeneratedAmount { get; set; }
    /// <summary>Money actually collected on those bills so far; it can be less than the generated amount.</summary>
    public decimal ReceivedAmount { get; set; }
    /// <summary>The part of the collected money that falls in a category with a share; shares are calculated on this.</summary>
    public decimal BilledAmount { get; set; }
    public decimal RecipientAmount { get; set; }
    public decimal HospitalAmount { get; set; }
    public decimal SettledAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
    public string Status { get; set; } = "Pending";
    public DateTime? LastSettledAtUtc { get; set; }
}

public class PayoutBillDto
{
    public string BillNumber { get; set; } = "";
    public DateTime BillDateUtc { get; set; }
    public string SourceType { get; set; } = "";
    public string PatientName { get; set; } = "";
    public string PatientUhid { get; set; } = "";
    public string PatientType { get; set; } = "OP";
    public decimal GeneratedAmount { get; set; }
    public decimal ReceivedAmount { get; set; }
    public decimal BilledAmount { get; set; }
    public decimal SettledAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
    public decimal RecipientAmount { get; set; }
    public decimal HospitalAmount { get; set; }
    public string Status { get; set; } = "Pending";
    public DateTime? SettledAtUtc { get; set; }
    public string? SettlementNumber { get; set; }
    public List<PayoutCategoryTotalDto> Categories { get; set; } = new();
}

public class PayoutRecipientDetailDto
{
    public Guid RecipientId { get; set; }
    public string RecipientName { get; set; } = "";
    public decimal GeneratedAmount { get; set; }
    public decimal ReceivedAmount { get; set; }
    public decimal BilledAmount { get; set; }
    public decimal RecipientAmount { get; set; }
    public decimal HospitalAmount { get; set; }
    public decimal SettledAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
    public int TotalBills { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public List<PayoutCategoryTotalDto> Categories { get; set; } = new();
    public List<PayoutBillDto> Bills { get; set; } = new();
}

public class PayoutSettleRequest
{
    public string? PaymentMode { get; set; }
    public string? Remarks { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public class PayoutSettlementDto
{
    public Guid Id { get; set; }
    public string SettlementNumber { get; set; } = "";
    public string RecipientType { get; set; } = "";
    public Guid RecipientId { get; set; }
    public string RecipientName { get; set; } = "";
    public string PaymentMode { get; set; } = "";
    public string Remarks { get; set; } = "";
    public decimal Amount { get; set; }
    public decimal BilledAmount { get; set; }
    public decimal HospitalAmount { get; set; }
    public int EntryCount { get; set; }
    public DateTime SettledAtUtc { get; set; }
    public string SettledByName { get; set; } = "";
}

public class PayoutPageDto<T>
{
    public List<T> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
}

/// <summary>Running totals for one referral registration.</summary>
public class PayoutReferralTotalsDto
{
    public Guid? RegistrationId { get; set; }
    public string RecipientName { get; set; } = "";
    public decimal GeneratedAmount { get; set; }
    public decimal ReceivedAmount { get; set; }
    public decimal BilledAmount { get; set; }
    public decimal RecipientAmount { get; set; }
    public decimal HospitalAmount { get; set; }
    public decimal SettledAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
}
