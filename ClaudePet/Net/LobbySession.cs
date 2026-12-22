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

    // Mehrere Klicks auf Farben oder Tippen im Namensfeld gehen als eine Änderung raus: der Server lässt höchstens eine je 400 ms durch.
    private readonly System.Windows.Threading.DispatcherTimer _profileTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly System.Windows.Threading.DispatcherTimer _rememberTimer = new() { Interval = TimeSpan.FromMinutes(10) };
    private readonly HashSet<string> _muted = new(); // nur für diesen Rechner ausgeblendet, bis man die Lobby verlässt

    public LobbySession(AppSettings settings)
    {
        _settings = settings;
        // Auch wer tagelang drin ist und dann den Rechner ausschaltet, war "gerade eben" in der Lobby.
        _rememberTimer.Tick += (_, _) => { if (!_reconnecting) RememberLobby(); };
        _rememberTimer.Start();
        _profileTimer.Tick += (_, _) =>
        {
            _profileTimer.Stop();
            if (_client is { IsOpen: true } && InLobby)
                _ = _client.SendAsync(new NetMessage { Type = MessageTypes.Profile, Name = _settings.Name, Color = _settings.Color, Hat = _settings.Hat });
        };
    }

    public string? Code { get; private set; }
    public string? MyId { get; private set; }
    public bool InLobby => Code != null;
    public bool Busy { get; private set; }

    /// <summary>Verbindung abgerissen, die Krabbe versucht gerade, die Lobby wieder zu erreichen.</summary>
    public bool Reconnecting => _reconnecting;
    public string? LastError { get; private set; }

    /// <summary>Der Server der Lobby, in der man ist; ohne Lobby der eingetragene. Unter "Eigener Server …" kann man den auch währenddessen ändern.</summary>
    public string Server => InLobby ? _connectedUrl ?? _settings.ServerUrl : _settings.ServerUrl;

    /// <summary>Die anderen Spieler in der Lobby.</summary>
    public IReadOnlyList<PlayerInfo> Players => _players;
    private readonly List<PlayerInfo> _players = new();

    public event Action? Changed;
    public event Action<string>? Error;
    /// <summary>Jemand ist dazugekommen (Name): einmal je Name und Lobby, nicht nach jedem kurzen Verbindungsabbruch.</summary>
    public event Action<string>? FriendArrived;
    private readonly HashSet<string> _seen = new();
    public event Action<string>? PettedBy;
    /// <summary>Jemand hat die eigene Krabbe gezogen und losgelassen: Name, X (0..1) und Höhe (0..1).</summary>
    public event Action<string, double, double>? PlacedBy;
    /// <summary>Jemand hat die eigene Krabbe gezwickt (Name).</summary>
    public event Action<string>? PokedBy;
    /// <summary>Man hat selbst etwas gesagt: die eigene Krabbe zeigt es.</summary>
    public event Action<string>? Said;
    /// <summary>Man hat selbst ein Emote geschickt: die eigene Krabbe spielt es.</summary>
    public event Action<string>? Emoted;
    /// <summary>Jemand tut etwas mit der eigenen Krabbe: Name und Schlüssel aus <see cref="Protocol.Interactions"/>.</summary>
    public event Action<string, string>? InteractedBy;
    /// <summary>Man hat selbst "Alle tanzen" gedrückt: die eigene Krabbe tanzt mit.</summary>
    public event Action? Danced;

    /// <summary>Was zuletzt jemand anderes gesagt hat: zum Nachäffen.</summary>
    public string? LastHeard { get; private set; }

    /// <summary>Eine Chat-Zeile zum Nachlesen; PlayerId null = selbst gesagt.</summary>
    public sealed record ChatLine(string? PlayerId, string Name, string Text);

    private const int ChatKept = 20;
    private readonly List<ChatLine> _chat = new();

    /// <summary>Die letzten Zeilen, nur im Speicher und nur bis zum Verlassen: eine Blase ist nach Sekunden weg, wer wegschaute, liest hier nach.</summary>
    public IReadOnlyList<ChatLine> ChatLog => _chat.Where(l => l.PlayerId == null || !_muted.Contains(l.PlayerId)).ToList();

    /// <summary>Angefangener Satz im Chat-Feld: bleibt, wenn das Lobby-Fenster zugeht.</summary>
    public string ChatDraft { get; set; } = "";

    private void Remember(ChatLine line)
    {
        _chat.Add(line);
        if (_chat.Count > ChatKept) _chat.RemoveAt(0);
        Changed?.Invoke();
    }

    private string? _rejoinKey;
    /// <summary>Weist diese Krabbe beim Wiederbeitreten aus, auch nach einem Neustart durch ein Update.</summary>
    public string? RejoinKey => _rejoinKey;
    private Task _stateSend = Task.CompletedTask;

    /// <summary>Die Lobby hat diese Krabbe erstellt: für die Meldung, wenn sie nach einem Abbruch nicht mehr da ist.</summary>
    private bool _isHost, _creating;

    public Task CreateAsync()
    {
        _creating = true;
        return RunAsync(new NetMessage { Type = MessageTypes.Create, Name = _settings.Name, Color = _settings.Color, Hat = _settings.Hat, Key = _settings.ServerKey });
    }

    private Action? _whenGathered; // "Freunde einladen" wartet auf die Lobby

    /// <summary>
    /// "Freunde einladen": ready läuft, sobald man in einer Lobby ist. Ohne Lobby geht es zuerst zurück in die gemerkte
    /// (gleicher Link wie vorher), sonst in eine neue. Die gemerkte zählt nur auf dem eigenen Server: wer inzwischen
    /// einen anderen eingetragen hat, will die Lobby dort.
    /// </summary>
    public void GatherFriends(Action ready)
    {
        if (InLobby) { ready(); return; }
        if (Busy) return;
        _whenGathered = ready;
        if (_settings.LastLobbyCode.Length > 0 && string.Equals(_settings.LastLobbyServer, _settings.ServerUrl, StringComparison.OrdinalIgnoreCase))
            _ = JoinAsync(_settings.LastLobbyCode);
        else _ = CreateAsync();
    }

    /// <param name="inviteServer">Adresse aus einer ganzen Einladung. Sie gilt nur für diesen Versuch und wird erst gespeichert,
    /// wenn der Beitritt geklappt hat: scheitert er, bleibt die eigene Adresse unangetastet.</param>
    /// <param name="rejoinKey"><see cref="RejoinKey"/> von vor einem Neustart.</param>
    public Task JoinAsync(string code, string? inviteServer = null, string? rejoinKey = null)
    {
        _creating = false;
        return RunAsync(new NetMessage { Type = MessageTypes.Join, Code = Protocol.NormalizeCode(code), Name = _settings.Name, Color = _settings.Color, Hat = _settings.Hat, Rejoin = rejoinKey }, inviteServer);
    }

    private string? _pendingServer, _connectedUrl, _requestedCode;

    /// <summary>Die Meldung, wenn es die Lobby einer Einladung nicht mehr gibt: daran erkennen Krabbe und Fenster, dass sie erledigt ist.</summary>
    public const string GoneText = "Diese Lobby gibt es nicht mehr. Frag nach einem neuen Link.";
    /// <summary>Über eine Einladung gekommen, nicht über "Freunde einladen": wer als Gast allein ist, wartet auf den Gastgeber.</summary>
    public bool CameByInvite { get; private set; }
    /// <summary>Der Code des letzten Beitrittsversuchs.</summary>
    public string? RequestedCode => _requestedCode;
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
        _pendingServer = inviteServer?.Trim();
        _requestedCode = request.Code;
        CameByInvite = inviteServer != null && request.Code != _settings.LastLobbyCode; // zurück in die gemerkte Lobby ist keine Einladung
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

    private void RememberLobby()
    {
        if (Code == null) return;
        _settings.LastLobbyCode = Code;
        _settings.LastLobbyServer = _connectedUrl ?? _settings.ServerUrl;
        _settings.LastLobbyAt = DateTime.UtcNow;
        _settings.Save();
    }

    public void ForgetLobby()
    {
        _settings.LastLobbyCode = "";
        _settings.Save();
    }

    /// <param name="forget">false beim Beenden und beim Wechsel: dann kann man später zurück.</param>
    public async Task LeaveAsync(bool forget = true)
    {
        if (InLobby)
        {
            if (forget) ForgetLobby();
            else RememberLobby();
        }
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

    /// <summary>Name, Farbe oder Zubehör haben sich geändert: die Anzeige hier gleich, die anderen nach einem kurzen Moment.</summary>
    public void SendProfile()
    {
        Changed?.Invoke();
        if (!InLobby) return;
        _profileTimer.Stop();
        _profileTimer.Start();
    }

    private double _lastInteract = -10;

    /// <summary>Aktion für eine fremde Krabbe (null = alle, nur beim Tanzen). false, wenn nichts ging; der Server lässt eine je 0,6 s durch.</summary>
    public bool SendInteract(string? targetId, string key)
    {
        double now = Environment.TickCount64 / 1000.0;
        if (_client is not { IsOpen: true } || !InLobby || now - _lastInteract < 0.65) return false;
        _lastInteract = now;
        _ = _client.SendAsync(new NetMessage { Type = MessageTypes.Interact, TargetId = targetId, Anim = key });
        return true;
    }

    /// <summary>"Alle tanzen": false, wenn es nicht ging (zu schnell, keine Verbindung).</summary>
    public bool SendDance()
    {
        if (!SendInteract(null, "dance")) return false;
        Danced?.Invoke();
        return true;
    }

    /// <summary>Was man mit einer fremden Krabbe tun kann: dasselbe im Rechtsklick-Menü der Krabbe und in der Spielerliste (ohne Maus erreichbar).</summary>
    public List<MenuEntry> PlayerMenu(string id)
    {
        var list = new List<MenuEntry>();
        if (!_remotes.TryGetValue(id, out var w)) return list; // schon gegangen: kein Menü statt Fehler
        if (!_muted.Contains(id))
        {
            list.Add(MenuEntry.Item("_Streicheln", () => w.Do("pet")));
            list.Add(MenuEntry.Item("_Zwicken", () => w.Do("poke")));
            list.Add(MenuEntry.Item("_High-Five", () => w.Do("highfive")));
            list.Add(MenuEntry.Item("_Umarmen", () => w.Do("hug")));
            list.Add(MenuEntry.Item("_Kitzeln", () => w.Do("tickle")));
            list.Add(MenuEntry.Separator());
        }
        bool muted = _muted.Contains(id);
        list.Add(MenuEntry.Item(muted ? "_Wieder einblenden" : "Für mich _ausblenden", () =>
        {
            if (muted) { _muted.Remove(id); if (!_hidden) w.Show(); }
            else { _muted.Add(id); w.Hide(); }
            Changed?.Invoke(); // der Chatverlauf blendet ihre Zeilen mit aus
        }));
        return list;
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
        Remember(new ChatLine(null, "Du", text));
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
            if (reportErrors) ReportError("Ich kenne noch keinen Server. Klick den Link eines Freundes an, oder trag im Menü unter „Eigener Server …“ deinen eigenen ein.");
            return false;
        }
        // Eine offene Verbindung zu einem anderen Server als dem gewollten taugt nicht: sonst landet eine neue Lobby dort,
        // oder die Adresse aus der Einladung wird gespeichert, obwohl man woanders hängt.
        if (_client is { IsOpen: true } && url == _connectedUrl) return true;
        _client?.Dispose();

        // Adresse prüfen, bevor überhaupt verbunden wird: ein falsches Schema ist ein Eingabefehler.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("ws" or "wss"))
        {
            if (reportErrors) ReportError("Die Adresse unter „Eigener Server …“ (in meinem Menü) muss mit ws:// oder wss:// beginnen.");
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
                // Kam die Adresse aus der Einladung, hat man sie nie eingetragen: dann liegt es beim Gastgeber, nicht beim eigenen Feld.
                ReportError(server != null
                    ? "Der Server aus der Einladung antwortet nicht. Prüfe deine Internetverbindung oder frag, ob der Server beim Gastgeber läuft."
                    : "Der Server antwortet nicht. Prüfe deine Internetverbindung und die Adresse unter „Eigener Server …“ (in meinem Menü).");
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
                    if (!string.Equals(_settings.ServerUrl, _pendingServer, StringComparison.OrdinalIgnoreCase)) _settings.ServerKey = null; // gehört zum alten Server
                    _settings.ServerUrl = _pendingServer;
                    _settings.Save();
                    _pendingServer = null;
                }
                // Nach einem Wiederverbinden kann inzwischen ein anderer Server eingetragen sein: dort hat der Schlüssel nichts verloren.
                if (m.Key != null && string.Equals(_connectedUrl, _settings.ServerUrl, StringComparison.OrdinalIgnoreCase)) _settings.ServerKey = m.Key;
                RememberLobby();
                foreach (var p in m.Players ?? new()) { _seen.Add(p.Name); AddRemote(p); }
                Changed?.Invoke();
                var ready = _whenGathered;
                _whenGathered = null;
                ready?.Invoke();
                break;

            case MessageTypes.PlayerJoined:
                if (m.Id != null)
                    AddRemote(new PlayerInfo { Id = m.Id, Name = m.Name ?? "Krabbe", Color = m.Color ?? "orange", Hat = m.Hat });
                Changed?.Invoke();
                if (m.Id != null && _seen.Add(m.Name ?? "Krabbe")) FriendArrived?.Invoke(m.Name ?? "Krabbe");
                break;

            case MessageTypes.Profile:
                if (m.Id != null && _players.FirstOrDefault(p => p.Id == m.Id) is { } who && _remotes.TryGetValue(m.Id, out var changed))
                {
                    who.Name = Protocol.SanitizeName(m.Name);
                    who.Color = Protocol.SanitizeColor(m.Color);
                    who.Hat = Protocol.SanitizeHat(m.Hat);
                    changed.ApplyProfile(who);
                    Changed?.Invoke();
                }
                break;

            case MessageTypes.Interacted:
                InteractedBy?.Invoke(m.Text ?? "jemand", m.Anim ?? "");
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
                    Remember(new ChatLine(m.Id, _players.FirstOrDefault(p => p.Id == m.Id)?.Name ?? "Krabbe", LastHeard));
                }
                break;

            case MessageTypes.Emote:
                if (m.Id != null && _remotes.TryGetValue(m.Id, out var emoter) && m.Anim != null) emoter.PlayEmote(m.Anim);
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
                if (text == Protocol.UnknownCodeText && (_reconnecting ? Code : _requestedCode) == _settings.LastLobbyCode) ForgetLobby();
                // "Freunde einladen" und die gemerkte Lobby ist weg: ohne Meldung eine neue. _requestedCode ist beim Erstellen leer.
                if (text == Protocol.UnknownCodeText && !_reconnecting && _whenGathered != null && _requestedCode != null)
                {
                    _ = CreateAsync();
                    break;
                }
                if (_reconnecting)
                {
                    // Lobby gibt es nach dem Wiederverbinden nicht mehr. "Frag deinen Gastgeber" passt nur zu Gästen.
                    _reconnecting = false;
                    ClearLobby();
                    if (text == Protocol.UnknownCodeText)
                        text = _isHost
                            ? "Deine Lobby gibt es nicht mehr: der Server hat sie nach dem Verbindungsabbruch geschlossen. Lad deine Freunde neu ein."
                            : "Die Lobby gibt es nicht mehr. Frag deinen Gastgeber nach einem neuen Link.";
                }
                else if (text == Protocol.UnknownCodeText)
                    text = GoneText;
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
            if (await EnsureConnectedAsync(reportErrors: false, server: _connectedUrl)) // der Server der Lobby, auch wenn man inzwischen einen anderen eingetragen hat
            {
                await _client!.SendAsync(new NetMessage
                {
                    Type = MessageTypes.Join, Code = code, Name = _settings.Name, Color = _settings.Color, Hat = _settings.Hat,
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

    private void ReportError(string msg)
    {
        LastError = msg;
        _whenGathered = null;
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
        foreach (var (id, w) in _remotes) { if (hidden) w.Hide(); else if (!_muted.Contains(id)) w.Show(); }
    }

    private void AddRemote(PlayerInfo p)
    {
        if (_remotes.ContainsKey(p.Id)) return;
        _players.Add(p);
        var w = new RemotePetWindow(p, _settings.Scale, this);
        _remotes[p.Id] = w;
        w.SetMonitor(Monitor);
        if (!_hidden && !_muted.Contains(p.Id)) w.Show();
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
        _muted.Clear();
    }

    private void ClearLobby()
    {
        ClearRemotes();
        _seen.Clear();
        Code = null;
        MyId = null;
        LastHeard = null;
        _chat.Clear();
        ChatDraft = "";
        _rejoinKey = null;
        Changed?.Invoke();
    }
}
