using Azure.Monitor.OpenTelemetry.Exporter;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Payments.Core;

public static class Telemetry
{
    /// <summary>
    /// The same logs, traces and metrics go to whichever destination is configured:
    ///   OTEL_EXPORTER_OTLP_ENDPOINT            -> OTLP (locally: the Aspire dashboard)
    ///   APPLICATIONINSIGHTS_CONNECTION_STRING  -> Azure Monitor / Application Insights
    /// Neither set (tests, plain `dotnet run`) means no telemetry is exported.
    /// </summary>
    public static void AddPaymentsTelemetry(
        this IHostApplicationBuilder builder,
        string serviceName,
        Action<TracerProviderBuilder>? tracing = null,
        params string[] meters)
    {
        var otlp = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);
        var azureMonitor = !string.IsNullOrWhiteSpace(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]);
        if (!otlp && !azureMonitor)
            return;

        builder.Logging.AddOpenTelemetry(o =>
        {
            o.IncludeFormattedMessage = true;
            o.IncludeScopes = true;
            if (azureMonitor) o.AddAzureMonitorLogExporter();
        });

        var otel = builder.Services.AddOpenTelemetry()
            // service.instance.id = the container/pod host name, so three replicas show as three.
            .ConfigureResource(r => r.AddService(serviceName, serviceInstanceId: Environment.MachineName))
            .WithTracing(t =>
            {
                // Spans from the Service Bus client: Send on the producer, Process on the consumer.
                // The SDK carries the trace context inside the message, which is what joins them.
                t.AddSource("Azure.Messaging.ServiceBus.*");
                tracing?.Invoke(t);
                if (azureMonitor) t.AddAzureMonitorTraceExporter();
            })
            .WithMetrics(m =>
            {
                m.AddMeter(meters);
                if (azureMonitor) m.AddAzureMonitorMetricExporter();
            });

        if (otlp) otel.UseOtlpExporter();
    }
}
