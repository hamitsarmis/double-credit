using Microsoft.EntityFrameworkCore;
using Payments.Core;
using Payments.Core.Data;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

builder.AddPaymentsTelemetry("api", tracing: t => t.AddAspNetCoreInstrumentation(
    // Probes hit /healthz every few seconds; they are not worth a trace each.
    o => o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/healthz")));

builder.Services.AddDbContext<LedgerDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Ledger")
        ?? throw new InvalidOperationException("ConnectionStrings:Ledger is not set")));

var app = builder.Build();

// The Api owns the schema: it applies pending EF migrations before it starts listening, and
// it is not "ready" until that is done. Ledger and Producer never create tables.
if (app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<LedgerDbContext>();

    // SQL Server may still be starting (always true on a fresh cluster). Wait for it here
    // rather than crash and let the orchestrator restart us with a growing back-off.
    for (var attempt = 1; ; attempt++)
    {
        try { await db.Database.MigrateAsync(); break; }
        // EF wraps the SqlException in an InvalidOperationException ("likely due to a transient
        // failure"), so look at the root cause rather than the outer type.
        catch (Exception ex) when (attempt < 40 && ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException)
        {
            app.Logger.LogWarning("Database not reachable yet (attempt {Attempt}): {Message}", attempt, ex.GetBaseException().Message);
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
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

// Experiments only, off unless Admin:EnableReset=true. On Azure the database outlives the
// pods, so "clean start" cannot be "delete the volume"; this empties the three tables instead.
if (app.Configuration.GetValue("Admin:EnableReset", false))
{
    app.MapPost("/admin/reset", async (LedgerDbContext db, CancellationToken ct) =>
    {
        await db.Credits.ExecuteDeleteAsync(ct);
        await db.Processed.ExecuteDeleteAsync(ct);
        await db.SentPayments.ExecuteDeleteAsync(ct);
        return Results.NoContent();
    });
}

// Liveness: "the process is not stuck". It must not depend on the database, or a database
// outage would make Kubernetes restart perfectly healthy pods.
app.MapGet("/healthz/live", () => Results.Ok());

// Readiness: "send me traffic". This one does need the database.
app.MapGet("/healthz/ready", async (LedgerDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok() : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

app.Run();
