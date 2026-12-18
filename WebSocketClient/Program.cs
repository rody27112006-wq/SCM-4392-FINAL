using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

Console.WriteLine("=== SCM-4392 WebSocket Client ===");

Console.Write("JWT Token: ");
var token = Console.ReadLine();

Console.Write("Resource ID (e.g. 4392-R1): ");
var resourceId = Console.ReadLine();

if (string.IsNullOrWhiteSpace(token) ||
    string.IsNullOrWhiteSpace(resourceId))
{
    Console.WriteLine("Token and Resource ID are required.");
    return;
}

using var client = new ClientWebSocket();

client.Options.SetRequestHeader(
    "Authorization",
    $"Bearer {token}");

var uri = new Uri("ws://localhost:8081/ws");

try
{
    Console.WriteLine("\nConnecting...");

    await client.ConnectAsync(uri, CancellationToken.None);

    Console.WriteLine("Connected successfully!");

    var subscription = JsonSerializer.Serialize(new
    {
        action = "subscribe",
        resourceId
    });

    var bytes = Encoding.UTF8.GetBytes(subscription);

    await client.SendAsync(
        new ArraySegment<byte>(bytes),
        WebSocketMessageType.Text,
        true,
        CancellationToken.None);

    Console.WriteLine("Subscription request sent.");
    Console.WriteLine("Waiting for messages...\n");

    var buffer = new byte[4096];

    while (client.State == WebSocketState.Open)
    {
        using var stream = new MemoryStream();

        WebSocketReceiveResult result;

        do
        {
            result = await client.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                CancellationToken.None);

            if (result.MessageType == WebSocketMessageType.Close)
                break;

            stream.Write(buffer, 0, result.Count);

        } while (!result.EndOfMessage);

        if (result.MessageType == WebSocketMessageType.Close)
            break;

        var message = Encoding.UTF8.GetString(stream.ToArray());

        Console.WriteLine($"Received: {message}");
    }
}
catch (WebSocketException ex)
{
    Console.WriteLine($"WebSocket error: {ex.Message}");
}
catch (Exception ex)
{
    Console.WriteLine($"Error: {ex.Message}");
}

Console.WriteLine("Client disconnected.");
