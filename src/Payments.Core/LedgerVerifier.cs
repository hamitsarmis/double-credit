using Microsoft.EntityFrameworkCore;
using Payments.Core.Data;

namespace Payments.Core;

public sealed record AccountMismatch(string AccountId, decimal Expected, decimal Actual);

/// <summary>The number every experiment reports.</summary>
public sealed record VerifyReport(
    int PaymentsSent,
    int CreditRows,
    IReadOnlyList<AccountMismatch> Mismatches,
    bool Consistent);

public static class LedgerVerifier
{
    /// <summary>
    /// Expected balance = sum of what the producer says it sent (one row per distinct PaymentId).
    /// Actual balance = sum of credit rows. More credits than payments means double credit;
    /// fewer means a payment was lost.
    /// </summary>
    public static async Task<VerifyReport> VerifyAsync(LedgerDbContext db, CancellationToken ct = default)
    {
        var expected = await db.SentPayments
            .GroupBy(s => s.AccountId)
            .Select(g => new { AccountId = g.Key, Total = g.Sum(s => s.Amount) })
            .ToDictionaryAsync(x => x.AccountId, x => x.Total, ct);

        var actual = await db.Credits
            .GroupBy(c => c.AccountId)
            .Select(g => new { AccountId = g.Key, Total = g.Sum(c => c.Amount) })
            .ToDictionaryAsync(x => x.AccountId, x => x.Total, ct);

        var mismatches = expected.Keys.Union(actual.Keys)
            .Select(id => new AccountMismatch(id, expected.GetValueOrDefault(id), actual.GetValueOrDefault(id)))
            .Where(m => m.Expected != m.Actual)
            .OrderBy(m => m.AccountId, StringComparer.Ordinal)
            .ToList();

        var paymentsSent = await db.SentPayments.CountAsync(ct);
        var creditRows = await db.Credits.CountAsync(ct);

        return new VerifyReport(paymentsSent, creditRows, mismatches, mismatches.Count == 0 && creditRows == paymentsSent);
    }
}
