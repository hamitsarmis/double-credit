using Microsoft.EntityFrameworkCore;
using Payments.Core.Data;

namespace Payments.Core.Handlers;

/// <summary>
/// THE FIX. No check at all. Marker and credit go to the database in ONE SaveChanges, which
/// EF Core runs as one transaction: either both rows exist afterwards or neither does.
/// The second delivery collides on the marker's primary key, its credit is rolled back with
/// it, and we report "duplicate" so the caller completes the message instead of retrying.
///
/// The database decides who wins, not the application. That is why it survives concurrency.
/// </summary>
public abstract class IdempotentPaymentHandler(LedgerDbContext db, ProcessingDelay delay) : IPaymentHandler
{
    /// <summary>What "the same work" means. This choice is the difference between experiments 3 and 4.</summary>
    protected abstract string KeyFor(string messageId, PaymentReceived payment);

    public async Task<HandleOutcome> HandleAsync(string messageId, PaymentReceived payment, CancellationToken ct)
    {
        await delay(ct);

        db.Processed.Add(new Processed { Key = KeyFor(messageId, payment) });
        db.Credits.Add(NewCredit.From(payment));

        try
        {
            await db.SaveChangesAsync(ct);
            return HandleOutcome.Credited;
        }
        catch (DbUpdateException ex) when (SqlErrors.IsUniqueViolation(ex))
        {
            return HandleOutcome.DuplicateSkipped;
        }
    }
}

/// <summary>
/// Same message delivered twice (lock expiry, redelivery, a sender retry that reuses the
/// MessageId) is caught. The same payment sent as a NEW message is not: new id, new key.
/// </summary>
public sealed class IdempotentByMessageIdHandler(LedgerDbContext db, ProcessingDelay delay)
    : IdempotentPaymentHandler(db, delay)
{
    protected override string KeyFor(string messageId, PaymentReceived payment) => messageId;
}

/// <summary>
/// Keyed on the business identity of the work. However many messages carry this payment,
/// it is credited once.
/// </summary>
public sealed class IdempotentByPaymentIdHandler(LedgerDbContext db, ProcessingDelay delay)
    : IdempotentPaymentHandler(db, delay)
{
    protected override string KeyFor(string messageId, PaymentReceived payment) => payment.PaymentId.ToString("D");
}
