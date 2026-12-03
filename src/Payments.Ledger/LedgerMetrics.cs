using System.Diagnostics.Metrics;
using Payments.Core.Handlers;

namespace Payments.Ledger;

public static class LedgerMetrics
{
    public const string MeterName = "Payments.Ledger";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Credited = Meter.CreateCounter<long>("payments_credited");
    private static readonly Counter<long> Rejected = Meter.CreateCounter<long>("duplicates_rejected");

    public static void Record(HandleOutcome outcome, HandlerKind handler)
    {
        var tag = new KeyValuePair<string, object?>("handler", handler.ToString());
        if (outcome == HandleOutcome.Credited) Credited.Add(1, tag);
        else Rejected.Add(1, tag);
    }
}
