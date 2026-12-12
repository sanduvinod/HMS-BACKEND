using System.Collections.Generic;
using System.Linq;

namespace HMS.Application.Common;

public static class PaymentRules
{
    public static readonly IReadOnlyList<string> Modes = new[] { "Cash", "UPI", "Card", "Bank transfer" };

    public static string Check(string? mode, string? reference)
    {
        if (mode == null || !Modes.Contains(mode)) throw AppException.Http(400, new { message = "Choose a payment mode." });
        var r = (reference ?? "").Trim();
        if (mode != "Cash" && r.Length == 0) throw AppException.Http(400, new { message = "Enter the transaction reference." });
        return r.Length > 100 ? r[..100] : r;
    }
}
