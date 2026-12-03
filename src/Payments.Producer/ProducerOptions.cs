namespace Payments.Producer;

public enum ProducerMode
{
    /// <summary>One message per payment.</summary>
    Normal,

    /// <summary>Each payment sent twice with the SAME MessageId (a sender retry).</summary>
    DuplicateSameMessageId,

    /// <summary>Each payment sent twice with a NEW MessageId (an upstream system re-submitting).</summary>
    DuplicateNewMessageId,
}

public sealed class ProducerOptions
{
    /// <summary>Accepts the spec's spelling too: normal, duplicate-same-message-id, duplicate-new-message-id.</summary>
    public string Mode { get; set; } = "normal";

    public int Count { get; set; } = 20;
    public int Accounts { get; set; } = 5;
    public string QueueName { get; set; } = "payments";

    public ProducerMode ParsedMode =>
        Enum.TryParse<ProducerMode>(Mode.Replace("-", ""), ignoreCase: true, out var mode)
            ? mode
            : throw new InvalidOperationException(
                $"Unknown Producer:Mode '{Mode}'. Use normal, duplicate-same-message-id or duplicate-new-message-id.");
}
