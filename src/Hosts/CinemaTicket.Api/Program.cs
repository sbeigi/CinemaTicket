using Catalog.Presentation;
using Catalog.Infrastructure;
using CinemaTicket.Application;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseDefaultServiceProvider(options => { options.ValidateScopes = true; options.ValidateOnBuild = true; });
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddCinemaTicketApplication();
builder.Services.AddCatalogPersistence(builder.Configuration);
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
app.Run();

public partial class Program;
