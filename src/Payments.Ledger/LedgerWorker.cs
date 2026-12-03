using Azure.Messaging.ServiceBus;
using Microsoft.Extensions.Options;
using Payments.Core;
using Payments.Core.Handlers;

namespace Payments.Ledger;

public sealed class LedgerWorker(
    ServiceBusClient client,
    IServiceScopeFactory scopes,
    IOptions<LedgerOptions> options,
    ILogger<LedgerWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var processor = client.CreateProcessor(options.Value.QueueName, new ServiceBusProcessorOptions
        {
            // Peek-lock (the default receive mode): we get the message plus a lock, and it only
            // leaves the queue when we complete it.
            AutoCompleteMessages = false,

            // Normally the processor keeps renewing the lock while the handler runs. Zero turns
            // that off, so a handler slower than LockDuration loses its lock and the broker
            // hands the same message to another replica. That is how we provoke the bug.
            MaxAutoLockRenewalDuration = TimeSpan.Zero,

            MaxConcurrentCalls = 1,
        });

        processor.ProcessMessageAsync += args => OnMessageAsync(args, stoppingToken);
        processor.ProcessErrorAsync += args =>
        {
            log.LogWarning(args.Exception, "Service Bus error during {Source}", args.ErrorSource);
            return Task.CompletedTask;
        };

        log.LogInformation("Ledger started: handler={Handler}, delay={Delay}s, queue={Queue}",
            options.Value.Handler, options.Value.ProcessingDelaySeconds, options.Value.QueueName);

        await processor.StartProcessingAsync(stoppingToken);
        try { await Task.Delay(Timeout.Infinite, stoppingToken); }
        catch (OperationCanceledException) { /* shutting down */ }
        await processor.StopProcessingAsync(CancellationToken.None);
    }

    private async Task OnMessageAsync(ProcessMessageEventArgs args, CancellationToken stoppingToken)
    {
        var message = args.Message;
        var payment = message.Body.ToObjectFromJson<PaymentReceived>()
            ?? throw new InvalidOperationException($"Message {message.MessageId} has an empty body");

        // One scope per delivery: its own DbContext, its own connection, its own unit of work.
        await using var scope = scopes.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<IPaymentHandler>();

        // Deliberately stoppingToken and not args.CancellationToken. The SDK cancels the latter
        // when it notices the lock is lost, which would politely stop a slow handler before it
        // writes. Real handlers in the wild often ignore that token; so do we, to show the bug.
        // TODO(phase 1): confirm this behaviour against the emulator.
        var outcome = await handler.HandleAsync(message.MessageId, payment, stoppingToken);

        log.LogInformation("{Outcome}: message={MessageId} payment={PaymentId} delivery={DeliveryCount}",
            outcome, message.MessageId, payment.PaymentId, message.DeliveryCount);

        // If the lock expired meanwhile this throws ServiceBusException(MessageLockLost) and is
        // reported through ProcessErrorAsync. The database work above is already committed.
        await args.CompleteMessageAsync(message, stoppingToken);
    }
}
