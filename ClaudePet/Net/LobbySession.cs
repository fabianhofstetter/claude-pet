using ClaudePet.Shared;
using ClaudePet.Windows;

namespace ClaudePet.Net;

/// <summary>Verwaltet die Lobby-Mitgliedschaft und die Fenster der Gast-Krabben.</summary>
public sealed class LobbySession
{
    private readonly AppSettings _settings;
    private readonly Dictionary<string, RemotePetWindow> _remotes = new();
    private LobbyClient? _client;
    private bool _reconnecting;

    public LobbySession(AppSettings settings) => _settings = settings;

    public string? Code { get; private set; }
    public string? MyId { get; private set; }
    public bool InLobby => Code != null;
    public bool Busy { get; private set; }

    /// <summary>Verbindung abgerissen, die Krabbe versucht gerade, die Lobby wieder zu erreichen.</summary>
    public bool Reconnecting => _reconnecting;
    public string? LastError { get; private set; }

    /// <summary>true, wenn der letzte Fehler an der Server-Adresse liegt (leer, falsch oder nicht erreichbar).</summary>
    public bool ServerProblem { get; private set; }

    /// <summary>Die anderen Spieler in der Lobby.</summary>
    public IReadOnlyList<PlayerInfo> Players => _players;
    private readonly List<PlayerInfo> _players = new();

    public event Action? Changed;
    public event Action<string>? Error;
    public event Action<string>? PettedBy;
    /// <summary>Jemand hat die eigene Krabbe gezogen und losgelassen: Name, X (0..1) und Höhe (0..1).</summary>
    public event Action<string, double, double>? PlacedBy;
    /// <summary>Jemand hat die eigene Krabbe gezwickt (Name).</summary>
    public event Action<string>? PokedBy;
    /// <summary>Man hat selbst etwas gesagt: die eigene Krabbe zeigt es.</summary>
    public event Action<string>? Said;
    /// <summary>Man hat selbst ein Emote geschickt: die eigene Krabbe spielt es.</summary>
    public event Action<string>? Emoted;

    /// <summary>Offene Lobbys vom Server; null, solange keine Antwort da ist. <see cref="ListFailed"/>: Server nicht erreichbar.</summary>
    public IReadOnlyList<LobbyInfo>? OpenLobbies { get; private set; }
    public bool ListFailed { get; private set; }

    /// <summary>Was zuletzt jemand anderes gesagt hat: zum Nachäffen.</summary>
    public string? LastHeard { get; private set; }

    private string? _rejoinKey;
    private Task _stateSend = Task.CompletedTask;

    /// <summary>Die Lobby hat diese Krabbe erstellt: für die Meldung, wenn sie nach einem Abbruch nicht mehr da ist.</summary>
    private bool _isHost, _creating;

    /// <param name="isPublic">In der Liste offener Lobbys zeigen: jeder auf dem Server kann dann beitreten.</param>
    public Task CreateAsync(bool isPublic = false)
    {
        _creating = true;
        return RunAsync(new NetMessage { Type = MessageTypes.Create, Name = _settings.Name, Color = _settings.Color, Public = isPublic });
    }

    /// <param name="inviteServer">Adresse aus einer ganzen Einladung. Sie gilt nur für diesen Versuch und wird erst gespeichert,
    /// wenn der Beitritt geklappt hat: scheitert er, bleibt die eigene Adresse unangetastet.</param>
    public Task JoinAsync(string code, string? inviteServer = null)
    {
        _creating = false;
        return RunAsync(new NetMessage { Type = MessageTypes.Join, Code = Protocol.NormalizeCode(code), Name = _settings.Name, Color = _settings.Color }, inviteServer);
    }

    private string? _pendingServer, _connectedUrl;
    private int _attempt;

    /// <summary>
    /// Busy gilt, bis der Server geantwortet hat (Joined oder Error) oder die Verbindung weg ist: sonst liefe ein zweiter Klick
    /// in die Antwort auf den ersten und eine zweite Lobby entstünde. Antwortet er nie, gibt nach 10 s ein Fehler die Knöpfe frei.
    /// </summary>
    private async Task RunAsync(NetMessage request, string? inviteServer = null)
    {
        if (Busy) return;
        Busy = true;
        LastError = null;
        ServerProblem = false;
        _pendingServer = inviteServer?.Trim();
        int attempt = ++_attempt;
        Changed?.Invoke();
        if (!await EnsureConnectedAsync(reportErrors: true, server: _pendingServer))
        {
            Busy = false;
            Changed?.Invoke();
            return;
        }
        await _client!.SendAsync(request);
        await Task.Delay(10_000);
        if (Busy && attempt == _attempt)
        {
            Busy = false;
            ReportError("Der Server hat nicht geantwortet. Versuch es gleich nochmal.");
        }
    }

    public async Task LeaveAsync()
    {
        _reconnecting = false;
        var client = _client;
        _client = null;
        if (client != null)
        {
            await client.SendAsync(new NetMessage { Type = MessageTypes.Leave });
            await client.CloseAsync();
        }
        ClearLobby();
    }

    public void SendState(double x, double y, int facing, int pose, string anim)
    {
        if (_client is not { IsOpen: true }) return;
        // Hängt die Leitung, nicht Positionen aufstauen: sie kämen später im Schwall an, die nächste ist ohnehin aktueller.
        if (!_stateSend.IsCompleted) return;
        _stateSend = _client.SendAsync(new NetMessage
        {
            Type = MessageTypes.State, X = x, Y = y, Facing = facing, Pose = pose, Anim = anim,
        });
    }

    public void SendPet(string targetId)
    {
        if (_client is not { IsOpen: true }) return;
        _ = _client.SendAsync(new NetMessage { Type = MessageTypes.Pet, TargetId = targetId });
    }

    public void SendPlace(string targetId, double x, double y)
    {
        if (_client is not { IsOpen: true }) return;
        _ = _client.SendAsync(new NetMessage { Type = MessageTypes.Place, TargetId = targetId, X = x, Y = y });
    }

    public void SendPoke(string targetId)
    {
        if (_client is not { IsOpen: true }) return;
        _ = _client.SendAsync(new NetMessage { Type = MessageTypes.Poke, TargetId = targetId });
    }

    private double _lastChat = -10;

    /// <summary>Schickt eine Chat-Zeile. false, wenn nichts ging (leer, nicht verbunden, schneller als einmal je Sekunde: so viel lässt der Server durch).</summary>
    public bool SendChat(string text)
    {
        text = Protocol.SanitizeChat(text);
        double now = Environment.TickCount64 / 1000.0;
        if (text.Length == 0 || _client is not { IsOpen: true } || !InLobby || now - _lastChat < 1.05) return false;
        _lastChat = now;
        _ = _client.SendAsync(new NetMessage { Type = MessageTypes.Chat, Text = text });
        Said?.Invoke(text);
        return true;
    }

    private double _lastEmote = -10;

    /// <summary>Emote an alle; höchstens zwei je Sekunde (so viel lässt der Server durch).</summary>
    public bool SendEmote(string key)
    {
        double now = Environment.TickCount64 / 1000.0;
        if (_client is not { IsOpen: true } || !InLobby || now - _lastEmote < 0.55) return false;
        _lastEmote = now;
        _ = _client.SendAsync(new NetMessage { Type = MessageTypes.Emote, Anim = key });
        Emoted?.Invoke(key);
        return true;
    }

    /// <summary>Äfft die letzte Zeile eines anderen nach: "hAlLo wEr wIlL …". false, wenn es nichts nachzuäffen gibt oder es zu schnell ging.</summary>
    public bool SendMock() => LastHeard != null && SendChat(Mock(LastHeard));

    public static string Mock(string text)
    {
        bool up = false;
        return new string(text.Select(c => char.IsLetter(c) ? ((up = !up) ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c)) : c).ToArray());
    }

    /// <summary>Fragt den Server nach offenen Lobbys; die Antwort kommt über <see cref="Changed"/>.</summary>
    public async Task RefreshLobbiesAsync()
    {
        if (InLobby || Busy || string.IsNullOrWhiteSpace(_settings.ServerUrl)) return;
        ListFailed = false;
        if (!await EnsureConnectedAsync(reportErrors: false))
        {
            ListFailed = true;
            OpenLobbies = null;
            Changed?.Invoke();
            return;
        }
        await _client!.SendAsync(new NetMessage { Type = MessageTypes.List });
    }

    public void ApplyScale(int scale)
    {
        foreach (var w in _remotes.Values) w.ApplyScale(scale);
    }

    // ---------- intern ----------

    /// <param name="server">Adresse aus der Einladung statt der gespeicherten.</param>
    private async Task<bool> EnsureConnectedAsync(bool reportErrors, string? server = null)
    {
        var url = (server ?? _settings.ServerUrl ?? "").Trim();
        if (url.Length == 0)
        {
            if (reportErrors) ReportError("Für eine Lobby brauchst du zuerst eine Einladung von einem Freund. Füg sie unter „Code oder Einladung“ ein, danach kennt die App den Server. Mit eigenem Server: Adresse unter „Erweitert“.");
            return false;
        }
        // Eine offene Verbindung zu einem anderen Server als dem gewollten taugt nicht: sonst landet eine neue Lobby dort,
        // oder die Adresse aus der Einladung wird gespeichert, obwohl man woanders hängt.
        if (_client is { IsOpen: true } && url == _connectedUrl) return true;
        _client?.Dispose();

        // Adresse prüfen, bevor überhaupt verbunden wird: ein falsches Schema ist ein Eingabefehler.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("ws" or "wss"))
        {
            if (reportErrors) ReportError("Die Server-Adresse unter „Erweitert“ muss mit ws:// oder wss:// beginnen. Leer heißt: der normale Lobby-Server.", serverProblem: true);
            return false;
        }

        var client = new LobbyClient();
        try
        {
            await client.ConnectAsync(uri);
        }
        catch
        {
            // Bewusst ohne ex.Message: .NET-Texte sind englisch und sagen nicht, was zu tun ist.
            client.Dispose();
            if (reportErrors)
            {
                // Kam die Adresse aus der Einladung, steht sie nicht im Server-Feld: der Fehler gehört dann zur Einladung, nicht zum Feld.
                if (server != null)
                    ReportError("Der Server aus der Einladung antwortet nicht. Prüfe deine Internetverbindung oder frag, ob der Server beim Gastgeber läuft.");
                else
                    ReportError("Der Server antwortet nicht. Prüfe die Adresse unter „Erweitert“ und deine Internetverbindung.", serverProblem: true);
            }
            return false;
        }
        client.Message += OnMessage;
        client.Closed += () => OnClosed(client);
        _client = client;
        _connectedUrl = url;
        return true;
    }

    private void OnMessage(NetMessage m)
    {
        switch (m.Type)
        {
            case MessageTypes.Joined:
                if (!_reconnecting) _isHost = Busy && _creating;
                Busy = false;
                _reconnecting = false;
                ClearRemotes();
                Code = m.Code;
                MyId = m.Id;
                _rejoinKey = m.Rejoin;
                LastError = null;
                if (_pendingServer != null)
                {
                    // Der Beitritt hat geklappt: erst jetzt gilt die Adresse aus der Einladung als eigene.
                    _settings.ServerUrl = _pendingServer;
                    _settings.Save();
                    _pendingServer = null;
                }
                foreach (var p in m.Players ?? new()) AddRemote(p);
                Changed?.Invoke();
                break;

            case MessageTypes.PlayerJoined:
                if (m.Id != null)
                    AddRemote(new PlayerInfo { Id = m.Id, Name = m.Name ?? "Krabbe", Color = m.Color ?? "orange" });
                Changed?.Invoke();
                break;

            case MessageTypes.PlayerLeft:
                if (m.Id != null) RemoveRemote(m.Id);
                Changed?.Invoke();
                break;

            case MessageTypes.State:
                if (m.Id != null && _remotes.TryGetValue(m.Id, out var w)) w.ApplyState(m);
                break;

            case MessageTypes.Petted:
                PettedBy?.Invoke(m.Text ?? "jemand");
                break;

            case MessageTypes.Chat:
                if (m.Id != null && _remotes.TryGetValue(m.Id, out var speaker) && m.Text is { Length: > 0 } said)
                {
                    LastHeard = Protocol.SanitizeChat(said);
                    speaker.ShowBubble(LastHeard, 5);
                }
                break;

            case MessageTypes.Emote:
                if (m.Id != null && _remotes.TryGetValue(m.Id, out var emoter) && m.Anim != null) emoter.PlayEmote(m.Anim);
                break;

            case MessageTypes.Lobbies:
                OpenLobbies = m.Lobbies ?? new();
                ListFailed = false;
                Changed?.Invoke();
                break;

            case MessageTypes.Poked:
                PokedBy?.Invoke(m.Text ?? "jemand");
                break;

            case MessageTypes.Placed:
                PlacedBy?.Invoke(m.Text ?? "jemand", Math.Clamp(m.X, 0, 1), Math.Clamp(m.Y, 0, 1));
                break;

            case MessageTypes.Error:
                var text = m.Text ?? "Das hat nicht geklappt. Versuche es noch einmal.";
                Busy = false;
                if (_reconnecting)
                {
                    // Lobby gibt es nach dem Wiederverbinden nicht mehr. "Frag deinen Gastgeber" passt nur zu Gästen.
                    _reconnecting = false;
                    ClearLobby();
                    if (text == Protocol.UnknownCodeText)
                        text = _isHost
                            ? "Deine Lobby gibt es nicht mehr: der Server hat sie nach dem Verbindungsabbruch geschlossen. Erstelle eine neue."
                            : "Die Lobby gibt es nicht mehr. Frag deinen Gastgeber nach einer neuen Einladung.";
                }
                ReportError(text);
                break;
        }
    }

    private async void OnClosed(LobbyClient client)
    {
        if (client != _client) return; // absichtlich geschlossen
        _client = null;
        client.Dispose(); // sonst bliebe der Socket offen (z. B. nach einem Fehler beim Verarbeiten), und der Server hielte die alte Krabbe in der Lobby
        if (Busy && !InLobby)
        {
            Busy = false;
            ReportError("Die Verbindung zum Server ist abgerissen. Versuch es nochmal.");
            return;
        }
        if (!InLobby) return;

        // Verbindung verloren: Gäste ausblenden und Wiederverbinden versuchen
        var code = Code!;
        ClearRemotes();
        _reconnecting = true;
        Changed?.Invoke();
        for (int i = 0; i < 10 && _reconnecting && Code == code; i++)
        {
            await Task.Delay(3000);
            if (!_reconnecting || Code != code) return;
            if (await EnsureConnectedAsync(reportErrors: false))
            {
                await _client!.SendAsync(new NetMessage
                {
                    Type = MessageTypes.Join, Code = code, Name = _settings.Name, Color = _settings.Color,
                    Rejoin = _rejoinKey, // die alte Verbindung weicht, statt als zweite Krabbe stehen zu bleiben
                });
                return;
            }
        }
        if (_reconnecting)
        {
            _reconnecting = false;
            ClearLobby();
            ReportError("Die Verbindung zum Server ist weg. Prüfe deine Internetverbindung und tritt der Lobby noch einmal bei.");
        }
    }

    private void ReportError(string msg, bool serverProblem = false)
    {
        LastError = msg;
        ServerProblem = serverProblem;
        _pendingServer = null; // der Versuch ist gescheitert: die Adresse aus der Einladung darf nicht bei einem späteren Wiederverbinden gespeichert werden
        Error?.Invoke(msg);
        Changed?.Invoke();
    }

    /// <summary>Monitor der eigenen Krabbe: Gast-Krabben laufen dort, damit sie sich begegnen.</summary>
    public ClaudePet.Interop.MonitorInfo Monitor { get; private set; } = ClaudePet.Interop.Native.Primary();

    public void SetMonitor(ClaudePet.Interop.MonitorInfo m)
    {
        Monitor = m;
        foreach (var w in _remotes.Values) w.SetMonitor(m);
    }

    private bool _hidden;

    /// <summary>Die eigene Krabbe ist versteckt: die Gäste auch, auch die, die währenddessen dazukommen.</summary>
    public void SetHidden(bool hidden)
    {
        _hidden = hidden;
        foreach (var w in _remotes.Values) { if (hidden) w.Hide(); else w.Show(); }
    }

    private void AddRemote(PlayerInfo p)
    {
        if (_remotes.ContainsKey(p.Id)) return;
        _players.Add(p);
        var w = new RemotePetWindow(p, _settings.Scale, this);
        _remotes[p.Id] = w;
        w.SetMonitor(Monitor);
        if (!_hidden) w.Show();
    }

    private void RemoveRemote(string id)
    {
        _players.RemoveAll(p => p.Id == id);
        if (_remotes.Remove(id, out var w)) w.Close();
    }

    private void ClearRemotes()
    {
        foreach (var w in _remotes.Values) w.Close();
        _remotes.Clear();
        _players.Clear();
    }

    private void ClearLobby()
    {
        ClearRemotes();
        Code = null;
        MyId = null;
        LastHeard = null;
        _rejoinKey = null;
        Changed?.Invoke();
    }
}
