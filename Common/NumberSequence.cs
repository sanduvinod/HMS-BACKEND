using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HMS.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace HMS.Application.Common;

public interface INumberSequence
{
    Task<long> NextAsync(Guid? hospitalId, string key, CancellationToken ct = default);
}

public sealed class NumberSequence : INumberSequence
{
    private readonly IAppDbContext _db;
    public NumberSequence(IAppDbContext db) => _db = db;

    public async Task<long> NextAsync(Guid? hospitalId, string key, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 60)
            throw new ArgumentException("Sequence key must be 1-60 characters.", nameof(key));
        var scope = hospitalId ?? Guid.Empty;
        var values = await _db.Database.SqlQuery<long>($"""
            INSERT INTO "NumberSequences" ("ScopeId", "Key", "LastValue") VALUES ({scope}, {key}, 1)
            ON CONFLICT ("ScopeId", "Key") DO UPDATE SET "LastValue" = "NumberSequences"."LastValue" + 1
            RETURNING "LastValue" AS "Value"
            """).ToListAsync(ct);
        return values.Single();
    }
}

public static class NumberSequenceExtensions
{
    /// <summary>
    /// Next generated code that is not already used (a user may have typed one by hand earlier).
    /// The database unique index remains the final guard.
    /// </summary>
    public static async Task<string> NextFreeCodeAsync(this INumberSequence sequence, Guid? hospitalId, string key,
        Func<long, string> format, Func<string, Task<bool>> isTaken, CancellationToken ct = default)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var code = format(await sequence.NextAsync(hospitalId, key, ct));
            if (!await isTaken(code)) return code;
        }
        throw AppException.Conflict("NUMBERING_EXHAUSTED", $"Could not generate a free {key} number. Enter one manually.");
    }
}
