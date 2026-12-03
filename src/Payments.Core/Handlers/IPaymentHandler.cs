namespace Payments.Core.Handlers;

public enum HandlerKind
{
    Naive,
    IdempotentByMessageId,
    IdempotentByPaymentId,
}

public enum HandleOutcome
{
    /// <summary>A credit row was written.</summary>
    Credited,

    /// <summary>The handler recognised the work as already done and wrote nothing.</summary>
    DuplicateSkipped,
}

/// <summary>
/// Handles one delivery of one message. It knows nothing about Service Bus: the caller
/// completes the message when this returns, and abandons it (by letting the exception
/// escape) when this throws. That keeps the handlers testable against a plain database.
/// </summary>
public interface IPaymentHandler
{
    Task<HandleOutcome> HandleAsync(string messageId, PaymentReceived payment, CancellationToken ct);
}

/// <summary>
/// The pause "between reading and writing". In the Ledger service it is a Task.Delay of
/// ProcessingDelaySeconds, which stands in for slow work and lets the message lock expire.
/// In tests it is a gate that holds two handlers at the same point.
/// </summary>
public delegate Task ProcessingDelay(CancellationToken ct);
