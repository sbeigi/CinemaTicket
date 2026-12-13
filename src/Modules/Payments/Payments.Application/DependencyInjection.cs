using CinemaTicket.Application;
using Microsoft.Extensions.DependencyInjection;

namespace Payments.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddPaymentsApplication(this IServiceCollection services)
    {
        services.AddCommandHandler<InitiatePayment, PaymentDto, InitiatePaymentHandler>();
        services.AddQueryHandler<GetPayment, PaymentDto, GetPaymentHandler>();
        services.AddCommandHandler<ResolveCapturedPayment, Payments.Contracts.PaymentBookingDisposition, ResolveCapturedPaymentHandler>();
        return services;
    }
}
