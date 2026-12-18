using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace ServiceA.Services;

public class WebSocketNotificationService
{
    private class ClientConnection
    {
        public WebSocket Socket { get; set; } = null!;
        public SemaphoreSlim SendLock { get; } = new(1, 1);
    }

    private readonly ConcurrentDictionary<
        string,
        ConcurrentDictionary<Guid, ClientConnection>
    > _subscribers = new();

    public Guid Subscribe(string resourceId, WebSocket socket)
    {
        var clientId = Guid.NewGuid();

        var clients = _subscribers.GetOrAdd(
            resourceId,
            _ => new ConcurrentDictionary<Guid, ClientConnection>());

        clients[clientId] = new ClientConnection
        {
            Socket = socket
        };

        return clientId;
    }

    public void Unsubscribe(string resourceId, Guid clientId)
    {
        if (_subscribers.TryGetValue(resourceId, out var clients))
        {
            clients.TryRemove(clientId, out _);

            if (clients.IsEmpty)
                _subscribers.TryRemove(resourceId, out _);
        }
    }

    public async Task NotifyAsync(string resourceId, object notification)
    {
        if (!_subscribers.TryGetValue(resourceId, out var clients))
            return;

        var json = JsonSerializer.Serialize(notification);
        var bytes = Encoding.UTF8.GetBytes(json);

        foreach (var client in clients)
        {
            var connection = client.Value;
            var socket = connection.Socket;

            if (socket.State != WebSocketState.Open)
            {
                Unsubscribe(resourceId, client.Key);
                continue;
            }

            await connection.SendLock.WaitAsync();

            try
            {
                if (socket.State == WebSocketState.Open)
                {
                    await socket.SendAsync(
                        new ArraySegment<byte>(bytes),
                        WebSocketMessageType.Text,
                        true,
                        CancellationToken.None);
                }
            }
            catch (WebSocketException)
            {
                Unsubscribe(resourceId, client.Key);
            }
            finally
            {
                connection.SendLock.Release();
            }
        }
    }
}
