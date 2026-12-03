using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Threading.Channels;

namespace PositioningEmulator.Api.Streaming;

/// <summary>
/// Keeps track of connected WebSocket clients and fans out messages to all of them.
/// Each client has its own bounded queue, so one slow client never blocks the others:
/// if its queue is full, its oldest messages are dropped (latest position wins).
/// </summary>
public sealed class WebSocketHub(ILogger<WebSocketHub> logger)
{
    private const int QueueCapacity = 256;
    private readonly ConcurrentDictionary<Guid, Channel<ReadOnlyMemory<byte>>> _clients = new();

    public int ClientCount => _clients.Count;

    public void Broadcast(ReadOnlyMemory<byte> message)
    {
        foreach (var queue in _clients.Values)
            queue.Writer.TryWrite(message);
    }

    public async Task HandleClientAsync(WebSocket socket, CancellationToken appStopping)
    {
        var id = Guid.NewGuid();
        var queue = Channel.CreateBounded<ReadOnlyMemory<byte>>(new BoundedChannelOptions(QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });

        _clients[id] = queue;
        logger.LogInformation("Client {ClientId} connected ({Count} total)", id, ClientCount);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(appStopping);
        try
        {
            var sending = SendLoopAsync(socket, queue.Reader, cts.Token);
            var receiving = ReceiveLoopAsync(socket, cts.Token);
            await Task.WhenAny(sending, receiving);
            cts.Cancel();
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
        {
            // client went away or the app is stopping; nothing to do
        }
        finally
        {
            _clients.TryRemove(id, out _);
            queue.Writer.TryComplete();
            await CloseQuietlyAsync(socket);
            logger.LogInformation("Client {ClientId} disconnected ({Count} total)", id, ClientCount);
        }
    }

    private static async Task SendLoopAsync(WebSocket socket, ChannelReader<ReadOnlyMemory<byte>> reader, CancellationToken ct)
    {
        await foreach (var message in reader.ReadAllAsync(ct))
        {
            if (socket.State != WebSocketState.Open) return;
            await socket.SendAsync(message, WebSocketMessageType.Text, endOfMessage: true, ct);
        }
    }

    private static async Task ReceiveLoopAsync(WebSocket socket, CancellationToken ct)
    {
        // The stream is one-way; we only read to notice when the client closes.
        var buffer = new byte[1024];
        while (socket.State == WebSocketState.Open)
        {
            var result = await socket.ReceiveAsync(buffer, ct);
            if (result.MessageType == WebSocketMessageType.Close) return;
        }
    }

    private static async Task CloseQuietlyAsync(WebSocket socket)
    {
        if (socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived)) return;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", timeout.Token);
        }
        catch
        {
            // best effort
        }
    }
}
