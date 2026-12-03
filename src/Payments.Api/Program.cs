using Microsoft.EntityFrameworkCore;
using Payments.Core;
using Payments.Core.Data;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

builder.AddPaymentsTelemetry("api", tracing: t => t.AddAspNetCoreInstrumentation());

builder.Services.AddDbContext<LedgerDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Ledger")
        ?? throw new InvalidOperationException("ConnectionStrings:Ledger is not set")));

var app = builder.Build();

// The Api owns the schema: it applies pending EF migrations before it starts listening, and
// it is not "ready" until that is done. Ledger and Producer never create tables.
if (app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.MigrateAsync();
}

// Balance is derived, never stored: the sum of the account's credit rows.
app.MapGet("/accounts/{id}/balance", async (string id, LedgerDbContext db, CancellationToken ct) =>
{
    var credits = db.Credits.Where(c => c.AccountId == id);
    return Results.Ok(new
    {
        accountId = id,
        balance = await credits.SumAsync(c => c.Amount, ct),
        credits = await credits.CountAsync(ct),
    });
});

app.MapGet("/verify", (LedgerDbContext db, CancellationToken ct) => LedgerVerifier.VerifyAsync(db, ct));

// Liveness: "the process is not stuck". It must not depend on the database, or a database
// outage would make Kubernetes restart perfectly healthy pods.
app.MapGet("/healthz/live", () => Results.Ok());

// Readiness: "send me traffic". This one does need the database.
app.MapGet("/healthz/ready", async (LedgerDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok() : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

app.Run();
