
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
    // 1. Validate JWT
    if (context.User.Identity?.IsAuthenticated != true)
    {
        context.Response.StatusCode = 401;
        return;
    }

    // 2. Check WebSocket request
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    var notificationService =
        context.RequestServices.GetRequiredService<WebSocketNotificationService>();

    var grpcClient =
        context.RequestServices.GetRequiredService<ServiceB.TicketCapacity.TicketCapacityClient>();

    using var socket = await context.WebSockets.AcceptWebSocketAsync();

    async Task SendJsonAsync(object message)
    {
        var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(message);

        await socket.SendAsync(
            new ArraySegment<byte>(bytes),
            WebSocketMessageType.Text,
            true,
            CancellationToken.None);
    }

    string? resourceId = null;
    Guid clientId = Guid.Empty;

    try
    {
        // 3. Receive JSON subscription
        using var stream = new MemoryStream();
        var buffer = new byte[4096];
        WebSocketReceiveResult result;

        do
        {
            result = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                CancellationToken.None);

            if (result.MessageType == WebSocketMessageType.Close)
                return;

            if (result.MessageType != WebSocketMessageType.Text)
            {
                await SendJsonAsync(new
                {
                    type = "error",
                    message = "Only JSON text messages are accepted."
                });
                return;
            }

            stream.Write(buffer, 0, result.Count);

        } while (!result.EndOfMessage);

        // 4. Parse JSON
        using var document = System.Text.Json.JsonDocument.Parse(
            stream.ToArray());

        var root = document.RootElement;

        if (!root.TryGetProperty("action", out var action) ||
            !string.Equals(
                action.GetString(),
                "subscribe",
                StringComparison.OrdinalIgnoreCase) ||
            !root.TryGetProperty("resourceId", out var resource) ||
            string.IsNullOrWhiteSpace(resource.GetString()))
        {
            await SendJsonAsync(new
            {
                type = "error",
                message = "Invalid subscription request."
            });
            return;
        }

      resourceId = resource.GetString()!;

        // 5. Validate resource through gRPC
        var availability = await grpcClient.GetAvailabilityAsync(
            new ServiceB.AvailabilityRequest
            {
                ResourceId = resourceId
            });

        if (!availability.Found)
        {
            await SendJsonAsync(new
            {
                type = "error",
                message = "Resource not found.",
                resourceId
            });
            return;
        }

        // 6. Subscribe client
        clientId = notificationService.Subscribe(resourceId, socket);

        // 7. Send acknowledgement
        await SendJsonAsync(new
        {
            type = "subscribed",
            success = true,
            resourceId,
            message = "Subscription successful."
        });

        // 8. Keep connection alive
        while (socket.State == WebSocketState.Open)
        {
            var receive = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                CancellationToken.None);

            if (receive.MessageType == WebSocketMessageType.Close)
                break;
        }
    }
    catch (System.Text.Json.JsonException)
    {
        if (socket.State == WebSocketState.Open)
        {
            await SendJsonAsync(new
            {
                type = "error",
                message = "Invalid JSON."
            });
        }
    }
    catch (Grpc.Core.RpcException)
    {
        if (socket.State == WebSocketState.Open)
        {
            await SendJsonAsync(new
            {
                type = "error",
                message = "Availability service is unavailable."
            });
        }
    }
    finally
    {
        if (resourceId != null && clientId != Guid.Empty)
        {
            notificationService.Unsubscribe(resourceId, clientId);
        }

        if (socket.State == WebSocketState.Open ||
            socket.State == WebSocketState.CloseReceived)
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


