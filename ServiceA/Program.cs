
using Microsoft.OpenApi;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Net.WebSockets;
using System.Text.Json;

using CoreWCF;
using CoreWCF.Configuration;
using CoreWCF.Description;
using ServiceA.Soap;
using ServiceA.Services;

var builder = WebApplication.CreateBuilder(args);

// ===============================
// 1. Controllers and Swagger
// ===============================

builder.Services.AddControllers();
builder.Services.AddOpenApi();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SCM 4392 Ticket Booking API",
        Version = "v1",
        Description = "REST API for ticket booking and resource management."
    });

    options.AddSecurityDefinition("Bearer",
        new OpenApiSecurityScheme
        {
            Name = "Authorization",
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Enter your JWT access token."
        });

    options.AddSecurityRequirement(document =>
        new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
});

// ===============================
// 2. JWT Authentication
// ===============================

builder.Services.AddAuthentication(
    JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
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

// ===============================
// 3. gRPC Client
// ===============================

builder.Services.AddGrpcClient<
    ServiceB.TicketCapacity.TicketCapacityClient>(options =>
{
    options.Address = new Uri(
        builder.Configuration["Grpc:ServiceBUrl"]
        ?? "http://localhost:5240");
});

// ===============================
// 4. SOAP Registration
// ===============================

builder.Services.AddServiceModelServices();
builder.Services.AddServiceModelMetadata();

builder.Services.AddSingleton<AvailabilitySoapService>();

// ===============================
// 5. WebSocket Notifications
// ===============================

builder.Services.AddSingleton<WebSocketNotificationService>();

var app = builder.Build();

// ===============================
// 6. Swagger Middleware
// ===============================

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwagger();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/swagger/v1/swagger.json",
            "SCM 4392 API");
    });
}

// ===============================
// 7. WebSockets
// ===============================

app.UseWebSockets();

// ===============================
// 8. Authentication
// ===============================

app.UseAuthentication();
app.UseAuthorization();

// ===============================
// 9. WebSocket Endpoint
// ===============================

app.Map("/ws", async context =>
{
    // Validate JWT
    if (context.User.Identity?.IsAuthenticated != true)
    {
        context.Response.StatusCode = 401;
        return;
    }

    // Check WebSocket request
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = 400;
        return;
    }

    var notificationService =
        context.RequestServices.GetRequiredService<
            WebSocketNotificationService>();

    var grpcClient =
        context.RequestServices.GetRequiredService<
            ServiceB.TicketCapacity.TicketCapacityClient>();

    using var socket =
        await context.WebSockets.AcceptWebSocketAsync();

    async Task SendJsonAsync(object message)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message);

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
        // Receive subscription JSON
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

        // Parse JSON
        using var document =
            JsonDocument.Parse(stream.ToArray());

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

        // Validate resource through gRPC
        var availability =
            await grpcClient.GetAvailabilityAsync(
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

        // Subscribe client
        clientId =
            notificationService.Subscribe(resourceId, socket);

        // Send acknowledgement
        await SendJsonAsync(new
        {
            type = "subscribed",
            success = true,
            resourceId,
            message = "Subscription successful."
        });

        // Keep connection alive
        while (socket.State == WebSocketState.Open)
        {
            var receive = await socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                CancellationToken.None);

            if (receive.MessageType == WebSocketMessageType.Close)
                break;
        }
    }
    catch (JsonException)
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
            notificationService.Unsubscribe(
                resourceId,
                clientId);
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

// ===============================
// 10. REST Controllers
// ===============================

app.MapControllers();

// ===============================
// 11. SOAP Endpoint
// ===============================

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

// ===============================
// 12. Run Application
// ===============================

app.Run();

