using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

// Configure HTTP/2 for gRPC
builder.WebHost.ConfigureKestrel(options =>
{
    options.ListenAnyIP(5240, listenOptions =>
    {
        listenOptions.Protocols = HttpProtocols.Http2;
    });
});

builder.Services.AddGrpc();
builder.Services.AddHealthChecks();

var app = builder.Build();

app.MapGrpcService<TicketAvailabilityService>();

app.MapGet("/", () =>
    "Ticket Capacity gRPC Service is running.");

app.MapHealthChecks("/health");

app.Run();
