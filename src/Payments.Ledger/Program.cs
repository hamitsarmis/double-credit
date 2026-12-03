using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using Payments.Core;
using Payments.Core.Data;
using Payments.Core.Handlers;
using Payments.Ledger;

var builder = Host.CreateApplicationBuilder(args);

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
builder.Services.AddSingleton<ProcessingDelay>(
    _ => ct => Task.Delay(TimeSpan.FromSeconds(ledger.ProcessingDelaySeconds), ct));

builder.Services.AddHostedService<LedgerWorker>();

builder.Build().Run();
