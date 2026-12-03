using Payments.Core.Handlers;

namespace Payments.Ledger;

public sealed class LedgerOptions
{
    public HandlerKind Handler { get; set; } = HandlerKind.Naive;

    /// <summary>Longer than the queue's LockDuration on purpose, so the lock expires mid-work.</summary>
    public int ProcessingDelaySeconds { get; set; } = 15;

    /// <summary>
    /// true: only the first delivery of a message is slow; redeliveries run at full speed.
    /// This models one stuck attempt (a GC pause, a slow dependency) rather than a consumer
    /// that is always slower than its lock, which could never complete anything and would
    /// push every message to the dead-letter queue.
    /// </summary>
    public bool DelayFirstDeliveryOnly { get; set; } = true;

    /// <summary>
    /// Messages one replica works on at the same time. The bug needs a free slot somewhere
    /// at the moment a lock expires, so the experiments keep total slots above the message count.
    /// </summary>
    public int MaxConcurrentCalls { get; set; } = 10;

    public string QueueName { get; set; } = "payments";
}

/// <summary>Scoped: filled in by the worker for the delivery being handled in this scope.</summary>
public sealed class DeliveryInfo
{
    public int DeliveryCount { get; set; } = 1;
}

/// <summary>Singleton: what the readiness probe reports.</summary>
public sealed class LedgerHealth
{
    public volatile bool Processing;
}
