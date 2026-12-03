namespace Payments.Core.Data;

/// <summary>
/// One row per credit. Append-only: the balance of an account is SUM(Amount), never a
/// column that is read, changed and written back.
/// </summary>
public sealed class Credit
{
    public long Id { get; set; }
    public Guid PaymentId { get; set; }
    public required string AccountId { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// The idempotency marker. <see cref="Key"/> is the primary key, so SQL Server refuses a
/// second row with the same value (error 2627). That refusal is the whole fix.
/// </summary>
public sealed class Processed
{
    public required string Key { get; set; }
}

/// <summary>
/// Written by the producer, not by the payment flow. It is the experiment's source of truth:
/// /verify compares what was sent (this table) with what was credited (Credits).
/// </summary>
public sealed class SentPayment
{
    public Guid PaymentId { get; set; }
    public required string AccountId { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset SentAt { get; set; }
}
