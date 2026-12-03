using Payments.Core.Handlers;

namespace Payments.Ledger;

public sealed class LedgerOptions
{
    public HandlerKind Handler { get; set; } = HandlerKind.Naive;

    /// <summary>Longer than the queue's LockDuration on purpose, so the lock expires mid-work.</summary>
    public int ProcessingDelaySeconds { get; set; } = 15;

    /// <summary>
    /// Messages one replica works on at the same time. The bug needs a free slot somewhere
    /// at the moment a lock expires, so the experiment keeps total slots above the message count.
    /// </summary>
    public int MaxConcurrentCalls { get; set; } = 5;

    public string QueueName { get; set; } = "payments";
}
