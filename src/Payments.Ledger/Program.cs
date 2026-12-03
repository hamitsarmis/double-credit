using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using Payments.Core;
using Payments.Core.Data;
using Payments.Core.Handlers;
using Payments.Ledger;

var builder = WebApplication.CreateBuilder(args);

builder.AddPaymentsTelemetry("ledger", meters: LedgerMetrics.MeterName);

var ledger = builder.Configuration.GetSection("Ledger").Get<LedgerOptions>() ?? new LedgerOptions();
builder.Services.Configure<LedgerOptions>(builder.Configuration.GetSection("Ledger"));

builder.Services.AddDbContext<LedgerDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Ledger")
        ?? throw new InvalidOperationException("ConnectionStrings:Ledger is not set")));

// Connection string for now (local emulator). Phase 3 adds the passwordless path.
builder.Services.AddSingleton(_ => new ServiceBusClient(
    builder.Configuration.GetConnectionString("ServiceBus")
        ?? throw new InvalidOperationException("ConnectionStrings:ServiceBus is not set")));

builder.Services.AddPaymentHandler(ledger.Handler);

// The artificial slowness "between reading and writing" (see LedgerOptions).
builder.Services.AddScoped<DeliveryInfo>();
builder.Services.AddScoped<ProcessingDelay>(sp =>
{
    var delivery = sp.GetRequiredService<DeliveryInfo>();
    return ct => ledger.DelayFirstDeliveryOnly && delivery.DeliveryCount > 1
        ? Task.CompletedTask
        : Task.Delay(TimeSpan.FromSeconds(ledger.ProcessingDelaySeconds), ct);
});

builder.Services.AddSingleton<LedgerHealth>();
builder.Services.AddHostedService<LedgerWorker>();

var app = builder.Build();

// Liveness: the process answers. Readiness: the processor is pulling from the queue.
// Nothing routes HTTP traffic to a ledger pod; readiness matters here because a rolling
// update waits for the new pod to be ready before it removes an old one.
app.MapGet("/healthz/live", () => Results.Ok());
app.MapGet("/healthz/ready", (LedgerHealth health) =>
    health.Processing ? Results.Ok() : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

app.Run();
