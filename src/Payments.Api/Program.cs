using Microsoft.EntityFrameworkCore;
using Payments.Core;
using Payments.Core.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<LedgerDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Ledger")
        ?? throw new InvalidOperationException("ConnectionStrings:Ledger is not set")));

var app = builder.Build();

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
