
using ServiceB.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGrpc();

var app = builder.Build();

app.MapGrpcService<TicketAvailabilityService>();

app.MapGet("/", () =>
    "Ticket Capacity gRPC Service is running.");

app.Run();

