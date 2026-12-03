using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Payments.Core.Data;

namespace Payments.Core.Handlers;

internal static class NewCredit
{
    public static Credit From(PaymentReceived payment) => new()
    {
        PaymentId = payment.PaymentId,
        AccountId = payment.AccountId,
        Amount = payment.Amount,
        CreatedAt = DateTimeOffset.UtcNow,
    };
}

public static class SqlErrors
{
    // 2627: violation of a PRIMARY KEY or UNIQUE constraint.
    // 2601: duplicate key in a unique INDEX. Same meaning for us, different DDL behind it.
    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.GetBaseException() is SqlException { Number: 2627 or 2601 };
}

public static class PaymentHandlerRegistration
{
    /// <summary>Registers the one handler chosen by configuration, scoped like the DbContext it uses.</summary>
    public static IServiceCollection AddPaymentHandler(this IServiceCollection services, HandlerKind kind) => kind switch
    {
        HandlerKind.Naive => services.AddScoped<IPaymentHandler, NaivePaymentHandler>(),
        HandlerKind.IdempotentByMessageId => services.AddScoped<IPaymentHandler, IdempotentByMessageIdHandler>(),
        HandlerKind.IdempotentByPaymentId => services.AddScoped<IPaymentHandler, IdempotentByPaymentIdHandler>(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown handler kind"),
    };
}
