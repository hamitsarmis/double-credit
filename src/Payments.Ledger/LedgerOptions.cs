using Payments.Core.Handlers;

namespace Payments.Ledger;

public sealed class LedgerOptions
{
    public HandlerKind Handler { get; set; } = HandlerKind.Naive;

    /// <summary>Longer than the queue's LockDuration on purpose, so the lock expires mid-work.</summary>
    public int ProcessingDelaySeconds { get; set; } = 15;

    public string QueueName { get; set; } = "payments";
}
