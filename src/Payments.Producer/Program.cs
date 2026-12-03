using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using Payments.Core;
using Payments.Core.Data;
using Payments.Producer;

// Runs once and exits: send Count payments, record what was sent, done.
// Usage: dotnet run --project src/Payments.Producer -- --Producer:Mode=duplicate-new-message-id --Producer:Count=50

var builder = Host.CreateApplicationBuilder(args);

builder.AddPaymentsTelemetry("producer");

var options = builder.Configuration.GetSection("Producer").Get<ProducerOptions>() ?? new ProducerOptions();
var mode = options.ParsedMode;

builder.Services.AddDbContext<LedgerDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Ledger")
        ?? throw new InvalidOperationException("ConnectionStrings:Ledger is not set")));

using var host = builder.Build();
// Started (not Run) so the OpenTelemetry providers exist; they are created by a hosted service.
// StopAsync at the end flushes the last spans before the process exits.
await host.StartAsync();
var log = host.Services.GetRequiredService<ILogger<Program>>();

var payments = Enumerable.Range(0, options.Count)
    .Select(i => new PaymentReceived(Guid.NewGuid(), $"acc-{i % options.Accounts + 1}", 10m + i))
    .ToList();

// Record the truth first: one row per distinct payment, whatever we do on the wire afterwards.
// /verify compares this with the credits.
await using (var scope = host.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();
    db.SentPayments.AddRange(payments.Select(p => new SentPayment
    {
        PaymentId = p.PaymentId,
        AccountId = p.AccountId,
        Amount = p.Amount,
        SentAt = DateTimeOffset.UtcNow,
    }));
    await db.SaveChangesAsync();
}

await using var client = new ServiceBusClient(
    builder.Configuration.GetConnectionString("ServiceBus")
        ?? throw new InvalidOperationException("ConnectionStrings:ServiceBus is not set"));
await using var sender = client.CreateSender(options.QueueName);

var messagesSent = 0;
foreach (var payment in payments)
{
    var firstId = payment.PaymentId.ToString("D");
    var ids = mode switch
    {
        ProducerMode.Normal => new[] { firstId },
        ProducerMode.DuplicateSameMessageId => [firstId, firstId],
        ProducerMode.DuplicateNewMessageId => [firstId, Guid.NewGuid().ToString("D")],
        _ => throw new ArgumentOutOfRangeException(),
    };

    foreach (var messageId in ids)
    {
        await sender.SendMessageAsync(new ServiceBusMessage(BinaryData.FromObjectAsJson(payment))
        {
            MessageId = messageId,
            ContentType = "application/json",
        });
        messagesSent++;
    }
}

log.LogInformation("Sent {Payments} payments as {Messages} messages (mode={Mode})", payments.Count, messagesSent, mode);

await host.StopAsync();
