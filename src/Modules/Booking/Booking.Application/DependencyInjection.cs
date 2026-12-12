using Booking.Contracts;
using CinemaTicket.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Booking.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddBookingApplication(this IServiceCollection services)
    {
        services.AddCommandHandler<InitializeInventoryCommand, InventoryDto, InitializeInventoryHandler>();
        services.AddCommandHandler<ProcessScreeningCreatedCommand, ScreeningEventProcessingOutcome, ProcessScreeningCreatedHandler>();
        services.AddQueryHandler<GetInventoryQuery, InventoryDto, GetInventoryHandler>();
        services.AddCommandHandler<CreateReservationCommand, ReservationDto, CreateReservationHandler>();
        services.AddQueryHandler<GetReservationQuery, ReservationDto, GetReservationHandler>();
        services.AddScoped<IReservationConfirmation, ConfirmReservationHandler>();
        return services;
    }
}
