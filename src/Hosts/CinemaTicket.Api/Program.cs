using Booking.Application;
using Booking.Infrastructure;
using Booking.Presentation;
using Catalog.Presentation;
using Scheduling.Application;
using Scheduling.Infrastructure;
using Scheduling.Presentation;
using Catalog.Infrastructure;
using CinemaTicket.Application;
using CinemaTicket.Api;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Payments.Application;
using Payments.Infrastructure;
using Payments.Presentation;
using Ticketing.Infrastructure;
using Fulfillment.Application;
using Fulfillment.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseDefaultServiceProvider(options => { options.ValidateScopes = true; options.ValidateOnBuild = true; });
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddCinemaTicketObservability(builder.Configuration, builder.Environment);
builder.Services.AddCinemaTicketApplication(typeof(CreateScreeningValidator).Assembly, typeof(CreateReservationValidator).Assembly,
    typeof(InitiatePaymentValidator).Assembly);
builder.Services.AddCatalogPersistence(builder.Configuration);
builder.Services.AddScheduling(builder.Configuration);
builder.Services.AddBookingApplication();
builder.Services.AddBookingPersistence(builder.Configuration);
builder.Services.AddPaymentsApplication();
builder.Services.AddPaymentsPersistence(builder.Configuration);
builder.Services.AddPaymentGatewaySimulation(builder.Configuration);
builder.Services.AddTicketing(builder.Configuration);
builder.Services.AddFulfillmentApplication();
builder.Services.AddFulfillmentPersistence(builder.Configuration);
builder.Services.AddCinemaTicketMessaging(builder.Configuration);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
var app = builder.Build();
app.UseExceptionHandler();
app.UseMiddleware<AbortedRequestMiddleware>();
app.MapOpenApi();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready")
});
app.MapCatalogEndpoints();
app.MapSchedulingEndpoints();
app.MapBookingEndpoints();
app.MapPaymentEndpoints();
app.Run();

public partial class Program;
