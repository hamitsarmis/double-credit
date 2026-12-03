namespace Payments.Core;

/// <summary>The message body on the queue: "this payment arrived, credit the account".</summary>
public sealed record PaymentReceived(Guid PaymentId, string AccountId, decimal Amount);
