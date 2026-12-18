
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;


using CoreWCF;
using CoreWCF.Configuration;
using CoreWCF.Description;
using ServiceA.Soap;
using ServiceA.Services;
using System.Net.WebSockets;

var builder = WebApplication.CreateBuilder(args);

// Add Controllers
builder.Services.AddControllers();
builder.Services.AddOpenApi();
// Configure JWT Authentication
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],

            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],

            ValidateLifetime = true,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(
                    builder.Configuration["Jwt:SecretKey"]!)),

            ClockSkew = TimeSpan.Zero
        };
    });

// Register gRPC Client
builder.Services.AddGrpcClient<ServiceB.TicketCapacity.TicketCapacityClient>(options =>
{
    options.Address = new Uri(builder.Configuration["Grpc:ServiceBUrl"] ?? "http://localhost:5240");
});

// Register SOAP
builder.Services.AddServiceModelServices();
builder.Services.AddServiceModelMetadata();
builder.Services.AddSingleton<AvailabilitySoapService>();

// Register WebSocket Notifications
builder.Services.AddSingleton<WebSocketNotificationService>();

var app = builder.Build();

// Enable WebSockets
app.UseWebSockets();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

// WebSocket Notification Endpoint
app.Map("/ws", async context =>
{
    // Check WebSocket request
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    // Get resourceId from URL
    var resourceId = context.Request.Query["resourceId"].ToString();

    if (string.IsNullOrWhiteSpace(resourceId))
    {
        context.Response.StatusCode = 400;
        await context.Response.WriteAsync("resourceId is required");
        return;
    }

    // Get notification service
    var notificationService =
        context.RequestServices.GetRequiredService<WebSocketNotificationService>();

    // Accept WebSocket connection
    using var socket = await context.WebSockets.AcceptWebSocketAsync();

    // Subscribe client
    var clientId = notificationService.Subscribe(resourceId, socket);

    try
    {
        var buffer = new byte[1024];

        // Keep connection alive
        while (socket.State == WebSocketState.Open)
        {
            var result = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                CancellationToken.None);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                break;
            }
        }
    }
    finally
    {
        // Unsubscribe client
        notificationService.Unsubscribe(resourceId, clientId);

        if (socket.State == WebSocketState.Open)
        {
            await socket.CloseAsync(
                WebSocketCloseStatus.NormalClosure,
                "Connection closed",
                CancellationToken.None);
        }
    }
});

// Map Controllers
app.MapControllers();

// Configure SOAP Endpoint
app.UseServiceModel(serviceBuilder =>
{
    serviceBuilder.AddService<AvailabilitySoapService>();

    serviceBuilder.AddServiceEndpoint<
        AvailabilitySoapService,
        IAvailabilitySoapService>(
            new BasicHttpBinding(),
            "/AvailabilityService.svc");
});

// Enable WSDL
var serviceMetadataBehavior =
    app.Services.GetRequiredService<ServiceMetadataBehavior>();

serviceMetadataBehavior.HttpGetEnabled = true;

app.Run();


