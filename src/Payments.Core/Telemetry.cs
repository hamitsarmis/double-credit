using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Payments.Core;

public static class Telemetry
{
    /// <summary>
    /// Sends logs, traces and metrics over OTLP, but only when OTEL_EXPORTER_OTLP_ENDPOINT is
    /// set. Locally that points at the Aspire dashboard; unset (tests, plain `dotnet run`)
    /// means no exporter at all.
    /// </summary>
    public static void AddPaymentsTelemetry(
        this IHostApplicationBuilder builder,
        string serviceName,
        Action<TracerProviderBuilder>? tracing = null,
        params string[] meters)
    {
        if (string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            return;

        builder.Logging.AddOpenTelemetry(o =>
        {
            o.IncludeFormattedMessage = true;
            o.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            // service.instance.id = the container/pod host name, so three replicas show as three.
            .ConfigureResource(r => r.AddService(serviceName, serviceInstanceId: Environment.MachineName))
            .WithTracing(t =>
            {
                // Spans from the Service Bus client: Send on the producer, Process on the consumer.
                // The SDK carries the trace context inside the message, which is what joins them.
                t.AddSource("Azure.Messaging.ServiceBus.*");
                tracing?.Invoke(t);
            })
            .WithMetrics(m => m.AddMeter(meters))
            .UseOtlpExporter();
    }
}
