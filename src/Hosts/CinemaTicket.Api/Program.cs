using Catalog.Presentation;
using CinemaTicket.Application;
using Microsoft.AspNetCore.Diagnostics;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddCinemaTicketApplication();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddHealthChecks();
var app = builder.Build();
app.UseExceptionHandler();
app.MapOpenApi();
app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");
app.MapCatalogEndpoints();
if (app.Configuration.GetValue<bool>("EnableErrorTestEndpoints")) app.MapErrorHandlingTestEndpoints();
app.Run();

public partial class Program;
