
using ServiceB.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.MapGrpcService<TicketAvailabilityService>();

app.MapGet("/", () =>
    "Ticket Capacity gRPC Service is running.");

app.MapHealthChecks("/health");

app.Run();

