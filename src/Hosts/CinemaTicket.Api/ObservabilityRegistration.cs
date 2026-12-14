using System.Globalization;
using OpenTelemetry.Metrics;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace CinemaTicket.Api;

internal static class ObservabilityRegistration
{
    internal static IServiceCollection AddCinemaTicketObservability(this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
    {
        var endpointValue = configuration["OpenTelemetry:Otlp:Endpoint"];
        Uri? endpoint = Uri.TryCreate(endpointValue, UriKind.Absolute, out var parsedEndpoint)
            && parsedEndpoint.Scheme is "http" or "https" ? parsedEndpoint : null;
        var configuredRatio = configuration["OpenTelemetry:Tracing:SampleRatio"];
        var sampleRatio = double.TryParse(configuredRatio, NumberStyles.Float, CultureInfo.InvariantCulture, out var ratio)
            && ratio is >= 0 and <= 1 ? ratio : 0.05;

        var telemetry = services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("CinemaTicket.Api", serviceVersion: "1.0.0")
                .AddAttributes([new KeyValuePair<string, object>("deployment.environment", environment.EnvironmentName)]))
            .WithTracing(tracing =>
            {
                tracing.SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(sampleRatio)));
                tracing.AddAspNetCoreInstrumentation(options =>
                    options.EnrichWithHttpRequest = static (activity, _) =>
                    {
                        // Route templates are safe; raw paths and query strings can contain identifiers or secrets.
                        activity.SetTag("url.path", null);
                        activity.SetTag("url.query", null);
                        activity.SetTag("url.full", null);
                    });
                tracing.AddHttpClientInstrumentation();
                tracing.AddSource(MassTransit.Logging.DiagnosticHeaders.DefaultListenerName);
                Npgsql.TracerProviderBuilderExtensions.AddNpgsql(tracing);
                if (endpoint is not null)
                    tracing.AddOtlpExporter(options => options.Endpoint = endpoint);
            })
            .WithMetrics(metrics =>
            {
                metrics.AddMeter("Npgsql", "CinemaTicket.Messaging.Outbox", "CinemaTicket.Messaging.Booking",
                    "CinemaTicket.Messaging.Payments", "CinemaTicket.Messaging.Fulfillment",
                    "CinemaTicket.Payments.Reconciliation");
                metrics.AddAspNetCoreInstrumentation();
                metrics.AddHttpClientInstrumentation();
                metrics.AddRuntimeInstrumentation();
                if (endpoint is not null)
                    metrics.AddOtlpExporter(options => options.Endpoint = endpoint);
            });

        if (endpoint is not null)
            telemetry.WithLogging(logging => logging.AddOtlpExporter(options => options.Endpoint = endpoint));

        return services;
    }
}
