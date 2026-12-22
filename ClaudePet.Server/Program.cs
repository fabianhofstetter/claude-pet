using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using ClaudePet.Shared;

var builder = WebApplication.CreateBuilder(args);
// Hoster wie Render/Fly geben den Port über PORT vor; lokal 5080.
var port = Environment.GetEnvironmentVariable("PORT") ?? "5080";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var app = builder.Build();
// Mit Timeout: Antwortet eine Verbindung nicht mehr auf Pings (Laptop zu, WLAN weg), fliegt sie raus, statt als stehende Krabbe zu bleiben.
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15), KeepAliveTimeout = TimeSpan.FromSeconds(20) });

// Gesetzt: neue Lobbys öffnet nur, wer den Schlüssel hat. Freunde bekommen ihn beim ersten Beitritt, ohne etwas einzutippen.
var createKey = Environment.GetEnvironmentVariable("CREATE_KEY")?.Trim();
if (createKey is "") createKey = null;
app.Logger.LogInformation("Lobbys erstellen: {Mode}", createKey == null ? "offen für alle (CREATE_KEY ist nicht gesetzt)" : "nur mit Schlüssel");
var lobbies = new LobbyManager(app.Logger, createKey);
var gate = new ConnectionGate();

app.MapGet("/", () => $"Claude Pet Server läuft – {lobbies.LobbyCount} Lobby(s) offen.");
// Für jeden Code dieselbe Seite: sie verrät nicht, ob es die Lobby gibt, und Vorschau-Roboter (Discord, WhatsApp) ändern nichts.
app.MapGet("/j/{code}", (HttpRequest request) => Results.Content(InvitePage.Render(request), "text/html; charset=utf-8"));
app.MapGet("/og.png", () => Results.Bytes(InvitePage.Preview, "image/png"));

app.Map("/ws", async (HttpContext ctx) =>
{
    if (!ctx.WebSockets.IsWebSocketRequest)
    {
        ctx.Response.StatusCode = 400;
        return;
    }
    var ip = ClientAddress.Of(ctx);
    // Debug statt Information: Adressen fremder Leute landen nicht dauerhaft im Log (für Tests: Logging__LogLevel__Default=Debug).
    app.Logger.LogDebug("Verbindung von {Ip} (direkt {Remote}, X-Forwarded-For {Fwd})",
        ip, ctx.Connection.RemoteIpAddress, ctx.Request.Headers["X-Forwarded-For"].ToString());
    using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
    var client = new Client(ws, ip);

    // Angenommen und mit Fehlertext geschlossen statt abgewiesen: so zeigt die App den Grund, nicht "Server antwortet nicht".
    var refusal = gate.TryEnter(ip);
    if (refusal != null)
    {
        await client.SendAsync(new NetMessage { Type = MessageTypes.Error, Text = refusal });
        await client.CloseAsync();
        return;
    }
    try
    {
        while (ws.State == WebSocketState.Open)
        {
            var text = await Client.ReceiveTextAsync(ws, ctx.RequestAborted);
            if (text == null) break;
            if (!client.WithinRate()) break; // wer flutet, fliegt raus; jede Nachricht geht an bis zu 7 andere

            NetMessage? msg;
            try { msg = Protocol.Deserialize(text); }
            catch { continue; }
            if (msg != null) await lobbies.HandleAsync(client, msg);
        }
    }
    catch (WebSocketException) { }
    catch (OperationCanceledException) { }
    finally
    {
        gate.Leave(ip);
        await lobbies.LeaveAsync(client);
    }
});

app.Run();

/// <summary>
/// Grenzen gegen Überlastung: Der Server läuft auf einem Raspberry Pi und ist ohne Anmeldung offen erreichbar.
/// Großzügig genug, dass eine volle Lobby hinter einem gemeinsamen WLAN (eine öffentliche Adresse) hineinpasst.
/// </summary>
static class Limits
{
    public const int MaxConnections = 200;
    public const int MaxConnectionsPerIp = 20;     // > MaxPlayers: Freunde im selben WLAN teilen eine Adresse
    public const int MaxLobbies = 100;
    public const int MaxMessagesPerSecond = 40;    // die App schickt 10 Positionen pro Sekunde
    public const int MaxJoinsPerMinute = 20;       // je Adresse: Codes durchprobieren lohnt sich nicht
    public const int EmptyLobbySeconds = 24 * 60 * 60; // so lange gilt der Einladungslink noch, nachdem die letzte Person weg ist
}

static class ClientAddress
{
    /// <summary>
    /// Die Adresse des Gegenübers. Hinter dem Tailscale Funnel (oder einem anderen Proxy auf diesem Rechner bzw. im Docker-Netz)
    /// kommt jede Verbindung von dort; nur dann gilt die weitergereichte Adresse. Von außen könnte jeder den Header fälschen.
    /// </summary>
    public static string Of(HttpContext ctx)
    {
        var remote = ctx.Connection.RemoteIpAddress;
        if (remote is { IsIPv4MappedToIPv6: true }) remote = remote.MapToIPv4();
        var fwd = ctx.Request.Headers["X-Forwarded-For"].ToString();
        if (remote != null && IsLocal(remote) && fwd.Length > 0)
            return fwd.Split(',')[^1].Trim(); // letzter Eintrag: den hat der Proxy angehängt, frühere kann der Absender fälschen
        return remote?.ToString() ?? "?";
    }

    private static bool IsLocal(System.Net.IPAddress a)
    {
        if (System.Net.IPAddress.IsLoopback(a)) return true;
        var b = a.GetAddressBytes();
        return b.Length == 4 && (b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168)
            || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)); // 100.64/10: Tailscale
    }
}

/// <summary>Zählt offene Verbindungen insgesamt und je Adresse.</summary>
sealed class ConnectionGate
{
    private readonly Dictionary<string, int> _perIp = new();
    private int _total;

    /// <returns>null = darf rein, sonst der Grund für die App.</returns>
    public string? TryEnter(string ip)
    {
        lock (_perIp)
        {
            if (_total >= Limits.MaxConnections) return "Der Server ist gerade voll. Versuch es in ein paar Minuten nochmal.";
            _perIp.TryGetValue(ip, out var n);
            if (n >= Limits.MaxConnectionsPerIp) return "Von deinem Internetanschluss sind schon zu viele Krabben verbunden.";
            _perIp[ip] = n + 1;
            _total++;
            return null;
        }
    }

    public void Leave(string ip)
    {
        lock (_perIp)
        {
            if (!_perIp.TryGetValue(ip, out var n)) return;
            if (n <= 1) _perIp.Remove(ip); else _perIp[ip] = n - 1;
            _total--;
        }
    }
}

/// <summary>Zählt Beitrittsversuche je Adresse in festen Minutenfenstern.</summary>
sealed class JoinThrottle
{
    private readonly Dictionary<string, (long Minute, int Count)> _byIp = new();

    public bool Allow(string ip)
    {
        long minute = Environment.TickCount64 / 60_000;
        lock (_byIp)
        {
            // Alte Fenster ab und zu wegräumen, sonst wächst die Liste mit jeder Adresse, die je da war.
            if (_byIp.Count > 1000)
                foreach (var key in _byIp.Where(kv => kv.Value.Minute != minute).Select(kv => kv.Key).ToList()) _byIp.Remove(key);
            var (m, c) = _byIp.TryGetValue(ip, out var e) && e.Minute == minute ? e : (minute, 0);
            if (c >= Limits.MaxJoinsPerMinute) return false;
            _byIp[ip] = (m, c + 1);
            return true;
        }
    }
}

sealed class Client
{
    private readonly WebSocket _ws;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private long _rateSecond;
    private int _rateCount;

    public Client(WebSocket ws, string ip)
    {
        _ws = ws;
        Ip = ip;
    }

    public string Ip { get; }

    /// <summary>Höchstens <see cref="Limits.MaxMessagesPerSecond"/> Nachrichten je Sekunde.</summary>
    public bool WithinRate()
    {
        long second = Environment.TickCount64 / 1000;
        if (second != _rateSecond) { _rateSecond = second; _rateCount = 0; }
        return ++_rateCount <= Limits.MaxMessagesPerSecond;
    }

    public void Abort() => _ws.Abort();

    public async Task CloseAsync()
    {
        try { await _ws.CloseAsync(WebSocketCloseStatus.PolicyViolation, null, CancellationToken.None); }
        catch (WebSocketException) { }
    }

    public string Id { get; } = Guid.NewGuid().ToString("N")[..8];
    public string RejoinKey { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    public string Name { get; set; } = "Krabbe";
    public string Color { get; set; } = "orange";
    public string? Hat { get; set; }
    public Lobby? Lobby { get; set; }
    public long LastChat { get; set; } = long.MinValue / 2;
    public long LastEmote { get; set; } = long.MinValue / 2;
    public long LastList { get; set; } = long.MinValue / 2;
    public long LastProfile { get; set; } = long.MinValue / 2;
    public long LastInteract { get; set; } = long.MinValue / 2;

    public PlayerInfo Info => new() { Id = Id, Name = Name, Color = Color, Hat = Hat };

    public async Task SendAsync(NetMessage m)
    {
        var bytes = Encoding.UTF8.GetBytes(Protocol.Serialize(m));
        await _sendLock.WaitAsync();
        try
        {
            if (_ws.State == WebSocketState.Open)
                await _ws.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
        }
        catch (WebSocketException) { }
        finally { _sendLock.Release(); }
    }

    /// <summary>
    /// Wie <see cref="SendAsync"/>, lässt die Nachricht aber fallen, solange noch eine unterwegs ist: bei Positionen zählt nur die neueste.
    /// Schon serialisiert, damit das Verteilen an viele Spieler nur einmal serialisiert.
    /// </summary>
    public async Task SendLatestAsync(byte[] bytes)
    {
        if (!await _sendLock.WaitAsync(0)) return;
        try
        {
            if (_ws.State == WebSocketState.Open)
                await _ws.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
        }
        catch (Exception e) when (e is WebSocketException or ObjectDisposedException) { }
        finally { _sendLock.Release(); }
    }

    /// <summary>Liest eine komplette Textnachricht (max. 16 KB). null = Verbindung zu.</summary>
    public static async Task<string?> ReceiveTextAsync(WebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[4096];
        using var ms = new MemoryStream();
        while (true)
        {
            var result = await ws.ReceiveAsync(buffer, ct);
            if (result.MessageType == WebSocketMessageType.Close) return null;
            ms.Write(buffer, 0, result.Count);
            if (ms.Length > 16 * 1024) return null;
            if (result.EndOfMessage) break;
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }
}

sealed class Lobby
{
    public Lobby(string code) => Code = code;
    public string Code { get; }
    public List<Client> Members { get; } = new();
    /// <summary>Seit wann niemand mehr drin ist, sonst null. Leer heißt nicht weg: siehe <see cref="Limits.EmptyLobbySeconds"/>.</summary>
    public long? EmptySince { get; set; }
    /// <summary>Steht in der Liste offener Lobbys.</summary>
    public bool Public { get; init; }
}

sealed class LobbyManager
{
    private readonly Dictionary<string, Lobby> _lobbies = new();
    private readonly object _gate = new();
    private readonly ILogger _log;
    private readonly JoinThrottle _joins = new();

    private readonly string? _createKey;

    public LobbyManager(ILogger log, string? createKey)
    {
        _log = log;
        _createKey = createKey;
    }

    public int LobbyCount { get { lock (_gate) { Sweep(); return _lobbies.Count; } } }

    /// <summary>Wirft leere Lobbys weg, deren Frist um ist. Nur unter <c>_gate</c> aufrufen.</summary>
    private void Sweep()
    {
        long limit = Environment.TickCount64 - Limits.EmptyLobbySeconds * 1000L;
        foreach (var l in _lobbies.Values.Where(l => l.EmptySince is long t && t < limit).ToList()) _lobbies.Remove(l.Code);
    }

    /// <summary>Macht Platz für eine neue Lobby: die am längsten leere weicht, damit abgerissene Verbindungen den Server nicht zustellen. Nur unter <c>_gate</c>.</summary>
    private bool HasRoom()
    {
        Sweep();
        if (_lobbies.Count < Limits.MaxLobbies) return true;
        var oldest = _lobbies.Values.Where(l => l.EmptySince != null).MinBy(l => l.EmptySince);
        if (oldest == null) return false;
        _lobbies.Remove(oldest.Code);
        return true;
    }

    public async Task HandleAsync(Client c, NetMessage m)
    {
        switch (m.Type)
        {
            case MessageTypes.Create: await CreateAsync(c, m); break;
            case MessageTypes.Join: await JoinAsync(c, m); break;
            case MessageTypes.Leave: await LeaveAsync(c); break;
            case MessageTypes.State: await RelayStateAsync(c, m); break;
            case MessageTypes.Pet: await PetAsync(c, m); break;
            case MessageTypes.Place: await PlaceAsync(c, m); break;
            case MessageTypes.Chat: await ChatAsync(c, m); break;
            case MessageTypes.Poke: await PokeAsync(c, m); break;
            case MessageTypes.Emote: await EmoteAsync(c, m); break;
            case MessageTypes.List: await ListAsync(c); break;
            case MessageTypes.Profile: await ProfileAsync(c, m); break;
            case MessageTypes.Interact: await InteractAsync(c, m); break;
        }
    }

    /// <returns>null = darf erstellen, sonst der Grund für die App.</returns>
    private string? RefuseCreate(Client c, NetMessage m)
    {
        if (_createKey == null) return null;
        if (!_joins.Allow(c.Ip)) return "Zu viele Versuche. Warte eine Minute und versuch es dann nochmal.";
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(m.Key ?? ""), Encoding.UTF8.GetBytes(_createKey))
            ? null
            : "Neue Lobbys kann hier nur öffnen, wer schon einmal eingeladen war. Lass dir einen Link schicken und tritt einmal bei. Hilft das nicht, such im Menü nach Updates.";
    }

    private async Task CreateAsync(Client c, NetMessage m)
    {
        if (RefuseCreate(c, m) is { } refusal) // vor dem Verlassen: wer abgelehnt wird, bleibt in seiner Lobby
        {
            await c.SendAsync(new NetMessage { Type = MessageTypes.Error, Text = refusal });
            return;
        }
        await LeaveAsync(c);
        c.Name = Protocol.SanitizeName(m.Name);
        c.Color = Protocol.SanitizeColor(m.Color);
        c.Hat = Protocol.SanitizeHat(m.Hat);

        Lobby? lobby = null;
        lock (_gate)
        {
            if (HasRoom())
            {
                string code;
                do code = RandomCode(); while (_lobbies.ContainsKey(code));
                lobby = new Lobby(code) { Public = m.Public };
                lobby.Members.Add(c);
                _lobbies[code] = lobby;
                c.Lobby = lobby;
            }
        }
        if (lobby == null)
        {
            await c.SendAsync(new NetMessage { Type = MessageTypes.Error, Text = "Auf dem Server sind gerade zu viele Lobbys offen. Versuch es später nochmal." });
            return;
        }
        _log.LogInformation("Lobby {Code} erstellt von {Name}", lobby.Code, c.Name);
        await c.SendAsync(new NetMessage
        {
            Type = MessageTypes.Joined, Code = lobby.Code, Id = c.Id, Rejoin = c.RejoinKey, Players = new(),
        });
    }

    private async Task JoinAsync(Client c, NetMessage m)
    {
        var code = Protocol.NormalizeCode(m.Code);
        if (!_joins.Allow(c.Ip))
        {
            await c.SendAsync(new NetMessage { Type = MessageTypes.Error, Text = "Zu viele Beitrittsversuche. Warte eine Minute und versuch es dann nochmal." });
            return;
        }
        await LeaveAsync(c);
        c.Name = Protocol.SanitizeName(m.Name);
        c.Color = Protocol.SanitizeColor(m.Color);
        c.Hat = Protocol.SanitizeHat(m.Hat);

        string? error = null;
        Lobby? lobby;
        Client? stale = null;
        List<Client> others = new();
        lock (_gate)
        {
            Sweep();
            if (!_lobbies.TryGetValue(code, out lobby))
                error = Protocol.UnknownCodeText;
            else
            {
                // Dieselbe Krabbe kommt nach einem Abbruch wieder, den der Server nicht bemerkt hat: die alte Verbindung weicht.
                stale = m.Rejoin is { Length: > 0 } ? lobby.Members.FirstOrDefault(o => o.RejoinKey == m.Rejoin) : null;
                if (stale != null)
                {
                    lobby.Members.Remove(stale);
                    stale.Lobby = null;
                }
                if (lobby.Members.Count >= Protocol.MaxPlayers)
                    error = $"Die Lobby ist voll (max. {Protocol.MaxPlayers}).";
                else
                {
                    others.AddRange(lobby.Members);
                    lobby.Members.Add(c);
                    lobby.EmptySince = null;
                    c.Lobby = lobby;
                }
            }
        }

        if (error != null || lobby == null)
        {
            await c.SendAsync(new NetMessage { Type = MessageTypes.Error, Text = error });
            return;
        }

        if (stale != null)
        {
            var left = new NetMessage { Type = MessageTypes.PlayerLeft, Id = stale.Id };
            foreach (var o in others) await o.SendAsync(left);
            stale.Abort(); // ohne Abschiedsgruß: die Gegenseite antwortet ohnehin nicht mehr
        }
        _log.LogInformation("{Name} ist Lobby {Code} beigetreten", c.Name, lobby.Code);
        await c.SendAsync(new NetMessage
        {
            Type = MessageTypes.Joined, Code = lobby.Code, Id = c.Id, Rejoin = c.RejoinKey,
            Players = others.Select(o => o.Info).ToList(),
            Key = lobby.Public ? null : _createKey, // offene Lobbys kann jeder abfragen: dort bekäme ihn auch, wer nie eingeladen war
        });
        var announce = new NetMessage { Type = MessageTypes.PlayerJoined, Id = c.Id, Name = c.Name, Color = c.Color, Hat = c.Hat };
        foreach (var o in others) await o.SendAsync(announce);
    }

    /// <param name="dropped">Die Verbindung ist abgerissen, niemand hat die Lobby verlassen: eine dann leere Lobby bleibt kurz bestehen.</param>
    public async Task LeaveAsync(Client c)
    {
        List<Client> others;
        lock (_gate)
        {
            var lobby = c.Lobby;
            if (lobby == null) return;
            lobby.Members.Remove(c);
            c.Lobby = null;
            if (lobby.Members.Count == 0) lobby.EmptySince = Environment.TickCount64;
            others = lobby.Members.ToList();
        }
        var msg = new NetMessage { Type = MessageTypes.PlayerLeft, Id = c.Id };
        foreach (var o in others) await o.SendAsync(msg);
    }

    private Task RelayStateAsync(Client c, NetMessage m)
    {
        var others = Others(c);
        var msg = new NetMessage
        {
            Type = MessageTypes.State, Id = c.Id,
            X = Math.Clamp(m.X, 0, 1), Y = Math.Clamp(m.Y, 0, 1),
            Facing = Math.Sign(m.Facing), Pose = m.Pose,
            Anim = m.Anim is { Length: <= 16 } ? m.Anim : null,
        };
        // Nicht nacheinander warten: ein langsamer Empfänger hielte sonst die Positionen aller anderen auf.
        var bytes = Encoding.UTF8.GetBytes(Protocol.Serialize(msg)); // einmal für alle: bei 16 Spielern sonst 15 gleiche Serialisierungen je Meldung
        foreach (var o in others) _ = o.SendLatestAsync(bytes); // fängt selbst ab und staut nicht: ist ein Empfänger noch beschäftigt, fällt die Position weg
        return Task.CompletedTask;
    }

    private async Task PlaceAsync(Client c, NetMessage m)
    {
        var target = Others(c).FirstOrDefault(o => o.Id == m.TargetId);
        if (target != null)
            await target.SendAsync(new NetMessage { Type = MessageTypes.Placed, Id = c.Id, Text = c.Name, X = Math.Clamp(m.X, 0, 1), Y = Math.Clamp(m.Y, 0, 1) });
    }

    private async Task PetAsync(Client c, NetMessage m)
    {
        var target = Others(c).FirstOrDefault(o => o.Id == m.TargetId);
        if (target != null)
            await target.SendAsync(new NetMessage { Type = MessageTypes.Petted, Id = c.Id, Text = c.Name });
    }

    private async Task ChatAsync(Client c, NetMessage m)
    {
        var text = Protocol.SanitizeChat(m.Text);
        // Eine Blase je Sekunde reicht zum Reden; schneller wäre nur Zuspammen fremder Bildschirme.
        long now = Environment.TickCount64;
        if (text.Length == 0 || now - c.LastChat < 1000) return;
        c.LastChat = now;
        var msg = new NetMessage { Type = MessageTypes.Chat, Id = c.Id, Text = text };
        foreach (var o in Others(c)) await o.SendAsync(msg);
    }

    private async Task PokeAsync(Client c, NetMessage m)
    {
        var target = Others(c).FirstOrDefault(o => o.Id == m.TargetId);
        if (target != null)
            await target.SendAsync(new NetMessage { Type = MessageTypes.Poked, Id = c.Id, Text = c.Name });
    }

    private async Task EmoteAsync(Client c, NetMessage m)
    {
        long now = Environment.TickCount64;
        if (!Protocol.Emotes.Contains(m.Anim) || now - c.LastEmote < 500) return; // zwei je Sekunde: necken ja, Bildschirme fluten nein
        c.LastEmote = now;
        var msg = new NetMessage { Type = MessageTypes.Emote, Id = c.Id, Anim = m.Anim };
        foreach (var o in Others(c)) await o.SendAsync(msg);
    }

    /// <summary>Name, Farbe oder Zubehör geändert: gilt ab jetzt auch für alle, die später beitreten (<see cref="Client.Info"/>).</summary>
    private async Task ProfileAsync(Client c, NetMessage m)
    {
        long now = Environment.TickCount64;
        if (c.Lobby == null || now - c.LastProfile < 400) return; // der Client bündelt Änderungen ohnehin (500 ms)
        c.LastProfile = now;
        c.Name = Protocol.SanitizeName(m.Name);
        c.Color = Protocol.SanitizeColor(m.Color);
        c.Hat = Protocol.SanitizeHat(m.Hat);
        var msg = new NetMessage { Type = MessageTypes.Profile, Id = c.Id, Name = c.Name, Color = c.Color, Hat = c.Hat };
        foreach (var o in Others(c)) await o.SendAsync(msg);
    }

    private async Task InteractAsync(Client c, NetMessage m)
    {
        long now = Environment.TickCount64;
        if (!Protocol.Interactions.Contains(m.Anim) || now - c.LastInteract < 600) return;
        c.LastInteract = now;
        var msg = new NetMessage { Type = MessageTypes.Interacted, Id = c.Id, Text = c.Name, Anim = m.Anim };
        if (m.Anim == "dance" && string.IsNullOrEmpty(m.TargetId))
        {
            foreach (var o in Others(c)) await o.SendAsync(msg); // Tanzen ohne Ziel: alle in der Lobby
            return;
        }
        var target = Others(c).FirstOrDefault(o => o.Id == m.TargetId);
        if (target != null) await target.SendAsync(msg);
    }

    /// <summary>Offene Lobbys mit freien Plätzen, die vollsten zuerst. Gastgeber ist, wer am längsten drin ist.</summary>
    private async Task ListAsync(Client c)
    {
        long now = Environment.TickCount64;
        if (now - c.LastList < 1000) return;
        c.LastList = now;
        List<LobbyInfo> list;
        lock (_gate)
        {
            Sweep();
            list = _lobbies.Values
                .Where(l => l.Public && l.Members.Count is > 0 and < Protocol.MaxPlayers)
                .OrderByDescending(l => l.Members.Count).Take(20)
                .Select(l => new LobbyInfo { Code = l.Code, Host = l.Members[0].Name, Count = l.Members.Count, Color = l.Members[0].Color, Hat = l.Members[0].Hat }).ToList();
        }
        await c.SendAsync(new NetMessage { Type = MessageTypes.Lobbies, Lobbies = list });
    }

    private List<Client> Others(Client c)
    {
        lock (_gate)
            return c.Lobby?.Members.Where(o => o != c).ToList() ?? new();
    }

    private static string RandomCode()
    {
        var chars = new char[Protocol.CodeLength];
        for (int i = 0; i < chars.Length; i++)
            chars[i] = Protocol.CodeAlphabet[RandomNumberGenerator.GetInt32(Protocol.CodeAlphabet.Length)];
        return new string(chars);
    }
}
