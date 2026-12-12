using System.Text.RegularExpressions;
using Booking.Contracts;
using Booking.Infrastructure;
using Booking.Infrastructure.Messaging;
using CinemaTicket.Infrastructure.Messaging;
using MassTransit;
using Scheduling.Contracts;
using Scheduling.Infrastructure;

namespace CinemaTicket.Api;

internal static class MessagingRegistration
{
    public static void AddCinemaTicketMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        var messaging = configuration.GetSection("Messaging");
        if (!messaging.GetValue("Enabled", false))
            return;

        if (!Uri.TryCreate(messaging["Uri"], UriKind.Absolute, out var address) ||
            address.Scheme is not ("amqp" or "amqps") || string.IsNullOrEmpty(address.Host))
            throw new InvalidOperationException("Set Messaging:Uri to the RabbitMQ AMQP connection URI.");

        var credentials = address.UserInfo.Split(':', 2);
        if (credentials.Length != 2 || credentials.Any(string.IsNullOrEmpty))
            throw new InvalidOperationException("Messaging:Uri requires a RabbitMQ username and password.");
        var userName = Uri.UnescapeDataString(credentials[0]);
        var password = Uri.UnescapeDataString(credentials[1]);
        var virtualHost = address.AbsolutePath is "" or "/" ? "/" : Uri.UnescapeDataString(address.AbsolutePath[1..]);
        var tls = address.Scheme == "amqps";
        var port = address.IsDefaultPort ? (tls ? 5671 : 5672) : address.Port;

        var endpoint = messaging["EndpointName"] ?? "cinematicket-booking-screening-created-v1";
        if (!Regex.IsMatch(endpoint, @"\A[a-z0-9][a-z0-9-]{0,80}\z", RegexOptions.CultureInvariant))
            throw new InvalidOperationException("Messaging:EndpointName must be a short lowercase RabbitMQ name.");

        var reservationQueue = $"{endpoint}-reservation-events";
        var exchange = messaging["ScreeningExchangeName"] ?? $"{endpoint}-events";
        if (!Regex.IsMatch(exchange, @"\A[a-z0-9][a-z0-9-]{0,100}\z", RegexOptions.CultureInvariant) ||
            exchange == endpoint || exchange == reservationQueue)
            throw new InvalidOperationException("Messaging:ScreeningExchangeName must be a distinct lowercase RabbitMQ name.");

        var publishTimeout = ReadSeconds(messaging, "PublishTimeoutSeconds", 5, 1, 30);
        var lease = ReadSeconds(messaging, "LeaseSeconds", 30, 5, 180);
        if (lease < publishTimeout + TimeSpan.FromSeconds(4))
            throw new InvalidOperationException("Messaging:LeaseSeconds must exceed the publish timeout by at least four seconds.");
        var batch = ReadInt(messaging, "BatchSize", 24, 1, 200);
        var concurrency = ReadInt(messaging, "PublishConcurrency", 4, 1, 32);
        var consumerConcurrency = ReadInt(messaging, "ConsumerConcurrency", 4, 1, 32);
        services.AddSingleton(new OutboxPublisherOptions(batch, concurrency,
            ReadSeconds(messaging, "PollSeconds", 1, 1, 60), publishTimeout, lease));

        services.AddScoped(_ => new PostgresOutbox(
            (configuration.GetConnectionString("Scheduling") ?? configuration.GetConnectionString("Catalog"))!,
            SchedulingDbContext.Schema));
        services.AddScoped(_ => new PostgresOutbox(
            (configuration.GetConnectionString("Booking") ?? configuration.GetConnectionString("Catalog"))!,
            BookingDbContext.Schema));
        services.AddSingleton(new OutboxRoute(ScreeningCreatedV1.LogicalEventType, ScreeningCreatedV1.Version, new Uri($"exchange:{exchange}")));
        var bookingEvents = new Uri($"queue:{reservationQueue}");
        services.AddSingleton(new OutboxRoute(ReservationCreatedV1.LogicalEventType, ReservationCreatedV1.Version, bookingEvents));
        services.AddSingleton(new OutboxRoute(ReservationExpiredV1.LogicalEventType, ReservationExpiredV1.Version, bookingEvents));
        services.AddScoped<IOutboxTransport, RabbitMqOutboxTransport>();

        services.AddMassTransit(bus =>
        {
            bus.AddConsumer<ScreeningCreatedConsumer>();
            bus.UsingRabbitMq((context, rabbit) =>
            {
                rabbit.Host(address.Host, checked((ushort)port), virtualHost, host =>
                {
                    host.Username(userName);
                    host.Password(password);
                    host.PublisherConfirmation = true;
                    if (tls)
                        host.UseSsl(_ => { });
                });
                rabbit.ReceiveEndpoint(endpoint, receive =>
                {
                    receive.Durable = true;
                    receive.AutoDelete = false;
                    receive.ConfigureConsumeTopology = false;
                    receive.Bind(exchange);
                    receive.PrefetchCount = (ushort)(2 * consumerConcurrency);
                    receive.ConcurrentMessageLimit = consumerConcurrency;
                    receive.UseMessageRetry(retry =>
                    {
                        retry.Ignore<PermanentScreeningMessageException>();
                        retry.Intervals(TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(1));
                    });
                    receive.ConfigureConsumer<ScreeningCreatedConsumer>(context);
                });
            });
        });
        services.AddHostedService<OutboxPublisher>();
    }

    private static int ReadInt(IConfiguration section, string name, int fallback, int minimum, int maximum)
    {
        var value = section.GetValue(name, fallback);
        if (value < minimum || value > maximum)
            throw new InvalidOperationException($"Messaging:{name} is outside the supported range.");

        return value;
    }

    private static TimeSpan ReadSeconds(IConfiguration section, string name, int fallback, int minimum, int maximum) =>
        TimeSpan.FromSeconds(ReadInt(section, name, fallback, minimum, maximum));
}
