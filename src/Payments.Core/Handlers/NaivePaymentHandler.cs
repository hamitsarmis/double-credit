using Microsoft.EntityFrameworkCore;
using Payments.Core.Data;

namespace Payments.Core.Handlers;

/// <summary>
/// THE BUG. Check-then-act, with the check and the act in separate steps:
///
///   1. "Have I seen this message?"  (SELECT)
///   2. slow work
///   3. write the credit             (commit #1)
///   4. write the marker             (commit #2)
///
/// Two deliveries of the same message can both finish step 1 before either reaches step 4.
/// Both see "not processed", both credit. Nothing in the database stops them, because the
/// credit is committed before the marker that would have collided.
/// </summary>
public sealed class NaivePaymentHandler(LedgerDbContext db, ProcessingDelay delay) : IPaymentHandler
{
    public async Task<HandleOutcome> HandleAsync(string messageId, PaymentReceived payment, CancellationToken ct)
    {
        if (await db.Processed.AnyAsync(p => p.Key == messageId, ct))
            return HandleOutcome.DuplicateSkipped;

        await delay(ct);

        db.Credits.Add(NewCredit.From(payment));
        await db.SaveChangesAsync(ct);

        // If a concurrent delivery got here first, this insert fails on the primary key and
        // the exception escapes. By then it is too late: the credit above is already committed.
        db.Processed.Add(new Processed { Key = messageId });
        await db.SaveChangesAsync(ct);

        return HandleOutcome.Credited;
    }
}
