using Microsoft.EntityFrameworkCore;
using Payments.Core;
using Payments.Core.Data;
using Payments.Core.Handlers;

namespace Payments.Tests;

[Collection(SqlServerCollection.Name)]
public sealed class HandlerTests(SqlServerFixture sql)
{
    private static readonly ProcessingDelay NoDelay = _ => Task.CompletedTask;

    private static IPaymentHandler Create(HandlerKind kind, LedgerDbContext db, ProcessingDelay delay) => kind switch
    {
        HandlerKind.Naive => new NaivePaymentHandler(db, delay),
        HandlerKind.IdempotentByMessageId => new IdempotentByMessageIdHandler(db, delay),
        HandlerKind.IdempotentByPaymentId => new IdempotentByPaymentIdHandler(db, delay),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static PaymentReceived NewPayment() => new(Guid.NewGuid(), "acc-1", 100.00m);

    /// <summary>One delivery, start to finish, on a fresh context: what one replica does with one message.</summary>
    private static async Task<HandleOutcome> DeliverAsync(
        TestDatabase database, HandlerKind kind, string messageId, PaymentReceived payment, ProcessingDelay? delay = null)
    {
        await using var db = database.NewContext();
        return await Create(kind, db, delay ?? NoDelay).HandleAsync(messageId, payment, CancellationToken.None);
    }

    private static async Task<(int Rows, decimal Balance)> CreditsAsync(TestDatabase database)
    {
        await using var db = database.NewContext();
        return (await db.Credits.CountAsync(), await db.Credits.SumAsync(c => c.Amount));
    }

    // ---------------------------------------------------------------- one delivery

    [Theory]
    [InlineData(HandlerKind.Naive)]
    [InlineData(HandlerKind.IdempotentByMessageId)]
    [InlineData(HandlerKind.IdempotentByPaymentId)]
    public async Task One_delivery_credits_once(HandlerKind kind)
    {
        var database = await sql.CreateDatabaseAsync();

        var outcome = await DeliverAsync(database, kind, "msg-1", NewPayment());

        Assert.Equal(HandleOutcome.Credited, outcome);
        Assert.Equal((1, 100.00m), await CreditsAsync(database));
    }

    // ------------------------------------------- same message twice, one after the other

    /// <summary>
    /// Note that Naive is in this list and PASSES. Run one after the other, its check sees the
    /// marker left by the first delivery. A single-threaded test cannot tell it from the fix.
    /// </summary>
    [Theory]
    [InlineData(HandlerKind.Naive)]
    [InlineData(HandlerKind.IdempotentByMessageId)]
    [InlineData(HandlerKind.IdempotentByPaymentId)]
    public async Task Same_message_redelivered_sequentially_credits_once(HandlerKind kind)
    {
        var database = await sql.CreateDatabaseAsync();
        var payment = NewPayment();

        var first = await DeliverAsync(database, kind, "msg-1", payment);
        var second = await DeliverAsync(database, kind, "msg-1", payment);

        Assert.Equal(HandleOutcome.Credited, first);
        Assert.Equal(HandleOutcome.DuplicateSkipped, second);
        Assert.Equal((1, 100.00m), await CreditsAsync(database));
    }

    // ------------------------------------------------ same message twice, at the same time

    /// <summary>
    /// Runs two deliveries of the same message and holds both at the handler's delay point
    /// until both have arrived. For Naive that point is after the "already processed?" check,
    /// so both have already been told "no". This is the lock-expiry race, made deterministic.
    /// </summary>
    private static async Task<(int Credited, int Skipped, int Failed)> DeliverTwiceConcurrentlyAsync(
        TestDatabase database, HandlerKind kind)
    {
        var payment = NewPayment();
        var arrived = 0;
        var bothArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task Gate(CancellationToken ct)
        {
            if (Interlocked.Increment(ref arrived) == 2) bothArrived.SetResult();
            await bothArrived.Task.WaitAsync(TimeSpan.FromSeconds(30), ct);
        }

        async Task<HandleOutcome?> Deliver()
        {
            try { return await DeliverAsync(database, kind, "msg-1", payment, Gate); }
            catch (DbUpdateException) { return null; } // the caller would abandon the message
        }

        var outcomes = await Task.WhenAll(Task.Run(Deliver), Task.Run(Deliver));

        return (
            outcomes.Count(o => o == HandleOutcome.Credited),
            outcomes.Count(o => o == HandleOutcome.DuplicateSkipped),
            outcomes.Count(o => o is null));
    }

    [Fact]
    public async Task Naive_double_credits_when_two_deliveries_overlap()
    {
        var database = await sql.CreateDatabaseAsync();

        var (credited, skipped, failed) = await DeliverTwiceConcurrentlyAsync(database, HandlerKind.Naive);

        // This assertion documents the bug: one payment of 100, balance 200.
        Assert.Equal((2, 200.00m), await CreditsAsync(database));

        // The loser of the race does fail, on the marker insert. Its credit was committed first.
        Assert.Equal((1, 0, 1), (credited, skipped, failed));
    }

    [Theory]
    [InlineData(HandlerKind.IdempotentByMessageId)]
    [InlineData(HandlerKind.IdempotentByPaymentId)]
    public async Task Idempotent_handlers_credit_once_when_two_deliveries_overlap(HandlerKind kind)
    {
        var database = await sql.CreateDatabaseAsync();

        var (credited, skipped, failed) = await DeliverTwiceConcurrentlyAsync(database, kind);

        Assert.Equal((1, 100.00m), await CreditsAsync(database));
        Assert.Equal((1, 1, 0), (credited, skipped, failed));
    }

    // ------------------------------------- same payment, sent again as a brand-new message

    [Theory]
    [InlineData(HandlerKind.Naive, 2)]
    [InlineData(HandlerKind.IdempotentByMessageId, 2)] // experiment 3: the wrong key
    [InlineData(HandlerKind.IdempotentByPaymentId, 1)] // experiment 4: the right key
    public async Task Same_payment_with_a_new_message_id(HandlerKind kind, int expectedCreditRows)
    {
        var database = await sql.CreateDatabaseAsync();
        var payment = NewPayment();

        await DeliverAsync(database, kind, "msg-1", payment);
        await DeliverAsync(database, kind, "msg-2", payment);

        Assert.Equal(expectedCreditRows, (await CreditsAsync(database)).Rows);
    }

    // ---------------------------------------------------------------------------- /verify

    [Fact]
    public async Task Verify_reports_double_credit_and_lost_payment()
    {
        var database = await sql.CreateDatabaseAsync();
        var doubled = new PaymentReceived(Guid.NewGuid(), "acc-doubled", 100.00m);
        var lost = new PaymentReceived(Guid.NewGuid(), "acc-lost", 40.00m);
        var fine = new PaymentReceived(Guid.NewGuid(), "acc-fine", 7.50m);

        await using (var db = database.NewContext())
        {
            foreach (var p in new[] { doubled, lost, fine })
                db.SentPayments.Add(new SentPayment { PaymentId = p.PaymentId, AccountId = p.AccountId, Amount = p.Amount, SentAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }

        await DeliverAsync(database, HandlerKind.IdempotentByMessageId, "m1", doubled);
        await DeliverAsync(database, HandlerKind.IdempotentByMessageId, "m2", doubled);
        await DeliverAsync(database, HandlerKind.IdempotentByMessageId, "m3", fine);

        await using var verifyDb = database.NewContext();
        var report = await LedgerVerifier.VerifyAsync(verifyDb);

        Assert.False(report.Consistent);
        Assert.Equal(3, report.PaymentsSent);
        Assert.Equal(3, report.CreditRows);
        Assert.Equal(
            [new AccountMismatch("acc-doubled", 100.00m, 200.00m), new AccountMismatch("acc-lost", 40.00m, 0m)],
            report.Mismatches);
    }

    [Fact]
    public async Task Verify_is_consistent_when_every_payment_is_credited_once()
    {
        var database = await sql.CreateDatabaseAsync();
        var payment = NewPayment();

        await using (var db = database.NewContext())
        {
            db.SentPayments.Add(new SentPayment { PaymentId = payment.PaymentId, AccountId = payment.AccountId, Amount = payment.Amount, SentAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }

        await DeliverAsync(database, HandlerKind.IdempotentByPaymentId, "m1", payment);
        await DeliverAsync(database, HandlerKind.IdempotentByPaymentId, "m2", payment);

        await using var verifyDb = database.NewContext();
        var report = await LedgerVerifier.VerifyAsync(verifyDb);

        Assert.True(report.Consistent);
        Assert.Empty(report.Mismatches);
    }
}
