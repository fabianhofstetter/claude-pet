using System.IO;
using System.Net.WebSockets;
using System.Text;
using ClaudePet.Shared;

namespace ClaudePet.Net;

/// <summary>Dünne WebSocket-Hülle. Events kommen auf dem UI-Thread an (await behält den WPF-Kontext).</summary>
public sealed class LobbyClient : IDisposable
{
    private readonly ClientWebSocket _ws = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private readonly CancellationTokenSource _cts = new();
    private bool _disposed;

    public event Action<NetMessage>? Message;
    public event Action? Closed;

    public bool IsOpen => !_disposed && _ws.State == WebSocketState.Open;

    public async Task ConnectAsync(Uri uri)
    {
        _ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        await _ws.ConnectAsync(uri, timeout.Token);
        _ = ReceiveLoopAsync();
    }

    public async Task SendAsync(NetMessage m)
    {
        if (!IsOpen) return;
        var bytes = Encoding.UTF8.GetBytes(Protocol.Serialize(m));
        await _sendLock.WaitAsync();
        try
        {
            if (IsOpen) await _ws.SendAsync(bytes, WebSocketMessageType.Text, true, _cts.Token);
        }
        catch { /* Verbindung weg -> Closed kommt über die Empfangsschleife */ }
        finally { _sendLock.Release(); }
    }

    private async Task ReceiveLoopAsync()
    {
        var buffer = new byte[8192];
        using var ms = new MemoryStream();
        try
        {
            while (IsOpen)
            {
                var r = await _ws.ReceiveAsync(buffer, _cts.Token);
                if (r.MessageType == WebSocketMessageType.Close) break;
                ms.Write(buffer, 0, r.Count);
                if (!r.EndOfMessage) continue;

                var text = Encoding.UTF8.GetString(ms.ToArray());
                ms.SetLength(0);
                NetMessage? msg = null;
                try { msg = Protocol.Deserialize(text); } catch { }
                if (msg != null) Message?.Invoke(msg);
            }
        }
        catch { }
        if (!_disposed) Closed?.Invoke();
    }

    public async Task CloseAsync()
    {
        try
        {
            if (IsOpen)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await _ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", timeout.Token);
            }
        }
        catch { }
        Dispose();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts.Cancel();
        _ws.Dispose();
    }
}
