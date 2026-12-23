using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaudePet.Input;
using ClaudePet.Interop;
using ClaudePet.Net;
using ClaudePet.Sprites;

namespace ClaudePet.Windows;

/// <summary>Die eigene Krabbe: läuft herum, lässt sich streicheln, reagiert aufs Tippen, kann hochgehoben werden.</summary>
public sealed partial class LocalPetWindow : PetWindow
{
    private enum State { Idle, Walk, Petted, Sleep, Held, Falling, Landing, Dance, Float, Climb, Hang, Tag }

    // Rundgang beim ersten Start: die Krabbe sagt, was man mit ihr machen kann, und wartet jeweils, bis man es probiert hat.
    private enum Tour { Off, Stroke, Color, Lift, Typing, Menu, Done }

    private const double WalkSpeed = 45;      // DIP pro Sekunde
    private const double Gravity = 3000;      // DIP pro s²
    private const double SleepAfter = 60;     // Sekunden ohne Interaktion
    private const double PetStrokeDistance = 80;
    private const double DodgeSpeed = 220;    // DIP pro Sekunde: flinkes Trippeln statt Spazieren

    private readonly AppSettings _settings;
    private readonly LobbySession _session;
    private readonly KeyboardHook _keys = new();
    private LobbyWindow? _lobbyWindow;
    private HelpWindow? _helpWindow;
    private System.Windows.Threading.DispatcherTimer? _hideTimer;
    private readonly TrayIcon _tray;

    private Tour _tour = Tour.Off;
    private double _tourAt;     // ab hier darf der nächste Hinweis kommen
    private int _tourShown;     // wie oft der aktuelle Hinweis schon da war
    private bool _tourStepDone = true; // der vorige Hinweis wurde ausprobiert, nicht nur übersprungen
    private bool _hideNoticeShown;

    /// <summary>Ruhig-Modus: eingestellt oder von Windows verlangt (Animationen aus).</summary>
    private bool Calm => _settings.Calm || !SystemParameters.ClientAreaAnimation;
    private bool _lateAsk; // die Tipp-Frage wird nachgeholt, ohne den restlichen Rundgang
    private bool _skipRest; // per Rechtsklick abgekürzt: nach der Tipp-Frage ist Schluss
    private double _hiddenAt;
    private bool _typingUndecided;// erster Start: Zustimmung zum Tastatur-Hook steht noch aus
    private double _counterAt = -100;
    private long _countShown;      // bis zu welchem Stand der Tipp-Zähler schon angezeigt wurde
    private bool _reconnectShown;

    private State _state = State.Idle;
    private double _stateUntil;
    private double _x, _lift, _vx, _vy, _targetX;
    private double _lastPoked = -10;
    private double _throwVx, _throwVy, _lastDragMove; // Wurf: Tempo der Maus beim Loslassen
    private int _facing = 1;
    private double _lastTick = Now;
    private double _lastInteraction = Now;
    private double _nextBlink = Now + 2, _blinkUntil;
    private double _lastKey = -10;
    private bool _armToggle;
    private long _keyCount;
    private double _nextFx;
    private double _nextNetSend;
    private double _nextAreaCheck;

    // Maus
    private bool _pressed, _dragging;
    private Point _pressPoint, _grabOffset, _lastMouse;
    private double _strokeDist, _lastStroke;
    private bool _dodging;

    public LocalPetWindow(AppSettings settings, LobbySession session) : base(settings.Color, settings.Scale)
    {
        _settings = settings;
        _session = session;
        Title = "Claude Pet";
        SetHat(settings.Hat);

        // Wohnt dort, wo sie zuletzt war; ist der Monitor weg, auf dem Hauptmonitor.
        SetMonitor(Native.MonitorByName(settings.Monitor) ?? Native.Primary());
        _session.SetMonitor(Monitor);
        MonitorChanged += () => _session.SetMonitor(Monitor); // Gast-Krabben wohnen bei ihr
        var wa = Area;
        _x = Math.Clamp(settings.MonitorX, 0, 1) * Math.Max(0, wa.Width - CrabWidth);
        _stateUntil = Now + 2;

        Crab.MouseLeftButtonDown += OnMouseDown;
        Crab.MouseLeftButtonUp += OnMouseUp;
        Crab.MouseMove += OnMouseMove;
        Crab.LostMouseCapture += (_, _) => { if (_dragging) DropCrab(); };
        Crab.ContextMenu = new ContextMenu();
        PixelTheme.Apply(Crab.ContextMenu); // eckig mit Tintenrand wie Blase und Fenster, nicht die Windows-Vorlage
        Crab.ContextMenuOpening += (_, _) =>
        {
            // Der Menü-Hinweis bittet um genau diesen Rechtsklick: erledigt, weiter mit Hochheben ("Schön!"). Nach ihm steht schon Lift an, aber noch nicht gezeigt.
            if (_tour == Tour.Menu || (_tour == Tour.Lift && _tourShown == 0)) { _tour = Tour.Lift; _tourStepDone = true; _tourAt = Now + 2; }
            // Wer das Menü sonst findet, erkundet allein weiter. Nur die noch nie gestellte Tipp-Frage bleibt, sonst käme sie erst beim nächsten Start.
            else if (_tour is Tour.Stroke or Tour.Color && _typingUndecided) { _tour = Tour.Typing; _skipRest = true; _tourShown = 0; _tourAt = Now + 6; }
            else if (_tour != Tour.Off) EndTour();
            Interact(); // wer mit ihr redet, schläft nicht gleich ein; weckt sie auch
            HideBubbleUnlessAsking(); // der Menü-Hinweis stünde sonst halb unter dem Menü
            MarkHelpSeen();
            BuildMenu(Crab.ContextMenu);
        };
        if (!settings.HelpSeen) AddHelpBadge();

        _keys.KeyPressed += OnKey;
        // Beim ersten Start hängt der Tastatur-Hook erst, wenn die Person im Rundgang zugestimmt hat.
        _typingUndecided = !settings.Welcomed;
        // Solange die Frage offen ist, hängt kein Hook: Menü, Hilfe und Lobby zeigen "aus", ein Ja im Menü ist ein echter Klick.
        if (_typingUndecided) settings.ShowTyping = false;
        // Erst wenn die Nachrichtenschleife läuft: nach einem Update wartet der Start noch auf die alte Instanz,
        // und Windows hängt einen Hook wieder aus, der solange nicht antwortet.
        if (settings.ShowTyping) Dispatcher.BeginInvoke(_keys.Start);
        _session.PettedBy += name =>
        {
            Pet();
            ShowBubble($"{name} streichelt dich!", 3);
        };
        _session.PlacedBy += (name, x, y) =>
        {
            // Wer sie gerade selbst hält oder ihr Menü offen hat, behält sie; eine offene Frage wandert nicht unter der Maus weg.
            if (_pressed || BubbleHoldsPet || Crab.ContextMenu.IsOpen || _state == State.Tag) return;
            var wa = Area;
            _x = wa.Left + x * Math.Max(0, wa.Width - CrabWidth);
            _lift = y * wa.Height;
            _dodging = false;
            Interact();
            DropCrab(); // fällt von dort, wo sie abgesetzt wurde
            ShowBubble($"{name} hat mich umgesetzt!", 3);
        };
        _session.PokedBy += name =>
        {
            // Dieselben Ausnahmen wie beim Umsetzen, dazu eine Pause: Zwicken soll necken, nicht den Bildschirm zuspammen.
            if (_pressed || BubbleHoldsPet || Crab.ContextMenu.IsOpen || Now - _lastPoked < 1.5) return;
            _lastPoked = Now;
            if (_state != State.Tag) Hop();
            string[] says = { "Au!", "Hey!", "Lass das!", "Aua, {0}!", "Na warte, {0}!", "Das kitzelt!" };
            ShowBubble(string.Format(says[Rnd.Next(says.Length)], name), 2.5);
        };
        _session.InteractedBy += (name, key) =>
        {
            // Dieselben Ausnahmen und dieselbe Pause wie beim Zwicken: Aktionen sollen necken, nicht den Bildschirm zuspammen.
            if (_pressed || BubbleHoldsPet || Crab.ContextMenu.IsOpen || Now - _lastPoked < 1.5) return;
            _lastPoked = Now;
            if (_state == State.Tag) return;
            switch (key)
            {
                case "dance": StartDance(); ShowBubble($"{name} will tanzen!", 3); break;
                case "highfive": Hop(); ShowBubble($"High-Five von {name}!", 2.5); break;
                case "hug": Pet(); ShowBubble($"{name} umarmt dich!", 3); break;
                case "tickle": Hop(); ShowBubble($"Hihi, {name}, das kitzelt!", 2.5); break;
            }
        };
        _session.Danced += () => { StartDance(); ShowBubble("Los, tanzen wir!", 2.5); };
        _session.Said += text => ShowBubble(text, 5);
        _session.Emoted += PlayEmote;
        _session.FriendArrived += name => ShowBubble($"{name} ist da!", 4);
        _session.Error += msg =>
        {
            bool answered = _sayArrived; // der Versuch kam von einem Ja auf eine Einladung
            _sayArrived = false;
            if (msg == LobbySession.GoneText && _offer?.Code == _session.RequestedCode) OfferDone();
            if (_leftLobby != null)
            {
                // Der Wechsel hat nicht geklappt: zurück, sobald die Sitzung frei ist (siehe OnSessionChanged).
                (_goBack, _leftLobby) = (_leftLobby, null);
                ShowBubble(msg + " Ich gehe zurück in deine Lobby.", 6, BubbleLevel.Important);
                return;
            }
            // Ist das Lobby-Fenster offen, steht der Fehler dort neben dem Feld, das man ändern muss.
            if (_lobbyWindow is { IsLoaded: true }) return;
            if (answered && _offer != null) AskAgain(msg);
            else ShowBubble(msg, 6, BubbleLevel.Important);
        };
        _session.Changed += OnSessionChanged;

        // Dasselbe Menü wie beim Rechtsklick; Doppelklick holt die versteckte Krabbe zurück, sonst öffnet er die Hilfe.
        _tray = new TrayIcon(BuildMenuModel, () => { if (!IsVisible) ToggleHidden(); else OpenHelp(); });
        if (!settings.Welcomed) StartTour(delay: 4);
        else if (settings.TypingOpen)
        {
            // Der Rundgang wurde übersprungen, bevor die Tipp-Frage kam: einmal in Ruhe nachfragen, danach nie wieder von allein.
            _lateAsk = true;
            _typingUndecided = true;
            _tour = Tour.Typing;
            _tourAt = Now + 20;
            settings.TypingOpen = false;
            settings.Save();
        }

        OnTick(OnFrame);
        Closed += (_, _) =>
        {
            _keys.Dispose();
            _tray.Dispose();
        };
        PlaceCrab(_x, 0);
    }

    // ---------- Wegweiser ----------

    private static double BadgeSize => PixelType.Scaled(24);
    private Button? _helpBadge;
    // Solange das "?" über ihr steht, wartet sie länger: sonst rutscht es weg, während man darauf zielt.
    protected override double DodgeAfter => _helpBadge != null ? 4 : base.DodgeAfter;

    /// <summary>
    /// Die Gesten und das Menü hat kein Zeichen an der Krabbe: wer die Blasen des Rundgangs verpasst, fände sie nur durch Zufall.
    /// Bis das Menü oder "So geht's" einmal offen war, trägt die Krabbe deshalb ein "?" auf dem Rücken, rechts.
    /// Es sitzt innerhalb ihrer Breite (am Bildschirmrand nie abgeschnitten), endet links der erhobenen rechten Schere
    /// und weicht jeder Blase, die denselben Platz brauchte.
    /// </summary>
    private void AddHelpBadge()
    {
        EnsureTheme();
        var badge = new Button
        {
            Content = "?", Width = BadgeSize, Height = BadgeSize, Padding = new Thickness(0), Background = Palette.CreamBrush, // Creme wie Blase und Fenster, nicht reinweiß
            FontSize = PixelType.Body, FontWeight = FontWeights.Bold, ToolTip = "So geht's",
        };
        System.Windows.Automation.AutomationProperties.SetName(badge, "So geht's öffnen");
        badge.Click += (_, _) => OpenHelp();
        _helpBadge = badge;
        Root.Children.Add(badge);
        PositionHelpBadge();
    }

    private void PositionHelpBadge()
    {
        if (_helpBadge == null) return;
        double crabLeft = CrabCenterInWindow - CrabWidth / 2;
        const int RaisedClawCol = 17; // erste Spalte der erhobenen rechten Schere (mit Kontur)
        Canvas.SetLeft(_helpBadge, Math.Max(crabLeft, crabLeft + RaisedClawCol * PxDip - BadgeSize));
        Canvas.SetTop(_helpBadge, Height - CrabHeight + TopRow * PxDip - BadgeSize);
    }

    /// <summary>Läuft bei jeder Größenänderung und wenn die Krabbe am Rand im Fenster zur Seite rückt (im Basis-Konstruktor ist _helpBadge noch leer).</summary>
    protected override void LayoutOverlays()
    {
        base.LayoutOverlays();
        PositionHelpBadge();
    }

    private void MarkHelpSeen()
    {
        if (_helpBadge == null) return;
        Root.Children.Remove(_helpBadge);
        _helpBadge = null;
        _settings.HelpSeen = true;
        _settings.Save();
    }

    // ---------- Hauptschleife ----------

    private void OnFrame()
    {
        double now = Now;
        double dt = Math.Clamp(now - _lastTick, 0, 0.1);
        _lastTick = now;

        // Sekündlich prüfen, ob der Monitor noch da ist (abgesteckt, Auflösung oder Taskleiste geändert).
        if (_state != State.Held && now > _nextAreaCheck)
        {
            _nextAreaCheck = now + 1;
            FollowMonitorAt(new Point(_x + CrabWidth / 2, Area.Bottom - _lift - CrabHeight / 2));
        }

        var wa = Area;
        double minX = wa.Left, maxX = wa.Right - CrabWidth;

        DodgeRestingCursor(now, minX, maxX);

        switch (_state)
        {
            case State.Idle:
                // Nicht einschlafen, solange sie etwas fragt oder der Rundgang läuft: schlafend stellt sie keine Frage und zeigt den Ausweg nicht.
                if (now - _lastInteraction > SleepAfter && _tour == Tour.Off && !BubbleHoldsPet && !(_lobbyWindow?.IsActive ?? false) && !(_helpWindow?.IsActive ?? false))
                    Enter(State.Sleep, double.MaxValue);
                else if (now < _dizzyUntil && !BubbleHoldsPet) _x += Math.Sin(now * 4) * 70 * dt; // torkelt
                else if (now > _stateUntil)
                {
                    if (_settings.Walking && !Calm && !BubbleHoldsPet && Rnd.NextDouble() < 0.7)
                    {
                        _targetX = minX + Rnd.NextDouble() * (maxX - minX);
                        if (Math.Abs(_targetX - _x) < 80) _targetX = Math.Clamp(_x + (Rnd.Next(2) == 0 ? -160 : 160), minX, maxX);
                        Enter(State.Walk, double.MaxValue);
                    }
                    else _stateUntil = now + 3 + Rnd.NextDouble() * 5;
                }
                break;

            case State.Walk:
                // Steht eine Frage oder ein Hinweis in der Blase, bleibt die Krabbe stehen: Knöpfe und Text wandern sonst mit.
                // Platzmachen gilt auch bei "Herumlaufen" aus: sie geht dann nur aus dem Weg, nicht spazieren.
                if ((!_settings.Walking && !_dodging) || Calm || BubbleHoldsPet) { _dodging = false; Enter(State.Idle, now + 3); break; }
                double diff = _targetX - _x;
                _facing = Math.Sign(diff) == 0 ? _facing : Math.Sign(diff);
                double step = (_dodging ? DodgeSpeed : WalkSpeed) * dt;
                if (Math.Abs(diff) <= step) { _x = _targetX; _dodging = false; Enter(State.Idle, now + 3 + Rnd.NextDouble() * 6); }
                else _x += _facing * step;
                break;

            case State.Petted:
                if (now > _nextFx) { SpawnHeart(); _nextFx = now + 0.28; }
                if (now > _stateUntil) Enter(State.Idle, now + 2 + Rnd.NextDouble() * 3);
                break;

            case State.Sleep:
                if (now > _nextFx) { SpawnZ(); _nextFx = now + 1.5; }
                break;

            case State.Held:
                break; // Position kommt aus OnMouseMove

            case State.Falling:
                _vy += Gravity * dt;
                _lift -= _vy * dt;
                _x += _vx * dt;
                // Geworfen: prallt von den Bildschirmrändern ab und hüpft beim Aufschlag noch einmal.
                _spin += _spinRate * dt;
                if ((_x < minX && _vx < 0) || (_x > maxX && _vx > 0)) { HitWall(Math.Abs(_vx)); _vx = -_vx * 0.6; _facing = Math.Sign(_vx); }
                if (_lift > wa.Height - CrabHeight && _vy < 0) { Impact(-_vy); _vy = 0; } // an der Decke
                if (_lift <= 0)
                {
                    _lift = 0;
                    HitFloor(_vy);
                    if (_vy > 900 && !Calm) { _vy = -_vy * 0.35; _vx *= 0.6; break; }
                    _vy = 0; _vx = 0; _puff = 0;
                    Enter(State.Landing, now + 0.18);
                }
                break;

            case State.Landing:
                if (now <= _stateUntil) break;
                if (_lulled) Enter(State.Sleep, double.MaxValue); // in den Schlaf gewiegt
                else Enter(State.Idle, now + 2);
                _lulled = false;
                if (now < _rainbowUntil) StartDance();
                break;

            case State.Float: FloatFrame(now, dt); break;
            case State.Climb: ClimbFrame(now, dt, minX); break;
            case State.Hang: HangFrame(now, dt, minX, maxX); break;
            case State.Tag: TagFrame(now, dt, minX, maxX); break;

            case State.Dance:
                if (now > _stateUntil) Enter(State.Idle, now + 2);
                break;
        }

        _x = Math.Clamp(_x, minX, Math.Max(minX, maxX));
        _lift = Math.Clamp(_lift, 0, wa.Height - CrabHeight);

        UpdatePlay(now, dt);
        UpdateTour(now);
        UpdateCounter(now);
        WatchUpdate(now);
        if (_helpBadge != null)
        {
            var want = BubbleBusy ? Visibility.Hidden : Visibility.Visible;
            if (_helpBadge.Visibility != want) _helpBadge.Visibility = want;
        }

        var basePose = WithPlay(ComputePose(now), now);
        var pose = WithTyping(basePose, now);
        ShowPose(pose);
        PlaceCrab(_x, _lift);
        UpdateEffects(dt);

        if (_session.InLobby && now > _nextNetSend)
        {
            _nextNetSend = now + (_session.Players.Count > 7 ? 0.16 : 0.1); // bei vielen Gästen seltener: jeder bekommt sonst bis zu 150 Zustände je Sekunde
            double xNorm = maxX > minX ? (_x - minX) / (maxX - minX) : 0;
            // Ohne Freigabe geht nur die Pose ohne Tipp-Scheren ins Netz: Freunde sehen nicht, wann man tippt.
            var sent = _settings.ShareTyping ? pose : basePose;
            _session.SendState(xNorm, _lift / wa.Height, _facing, sent.Encode(), AnimName);
        }
    }

    // ---------- Einladung über einen Link ----------

    /// <summary>Eine Einladung, die auf Antwort wartet. Back: die Frage nach einem Neustart, ob es zurück in die eigene Lobby geht.</summary>
    private sealed record Offer(string Code, string Server, string Text, string Question, bool Back);

    private Offer? _offer; // steht auch im Menü und im Lobby-Fenster, bis sie beantwortet ist: eine Blase ist schnell verpasst
    private Action<bool?>? _offerChoice; // die offene Frage dazu in der Blase
    private string? _downloadInvite; // kam mit dem Download dieser exe (siehe OpenDownloadInvite)
    private (string Code, string Server)? _leftLobby, _goBack; // die Lobby vor einem Wechsel, und ob es dorthin zurückgehen soll
    private bool _sayArrived; // nach einem Ja sagt die Krabbe, wer da ist: ohne Lobby-Fenster sähe man in einer leeren Lobby sonst nichts

    /// <summary>
    /// Jemand hat einen Einladungslink angeklickt: die Krabbe fragt, bevor sie beitritt. Der Text ist fremde Eingabe,
    /// jede Webseite kann claudepet: aufrufen; deshalb steht ein anderer als der eigene Server in der Frage.
    /// </summary>
    public void OpenInvite(string link)
    {
        if (_updating || _settings.Frozen) return;
        var (code, server) = Invite.Parse(link);
        if (server == null || code.Length != ClaudePet.Shared.Protocol.CodeLength) return;
        if (!IsVisible) ToggleHidden();
        PauseTour(); // zuerst: sonst verdrängt der nächste Hinweis die Frage
        Interact();
        bool otherServer = !string.IsNullOrWhiteSpace(_settings.ServerUrl) && !string.Equals(server, _settings.ServerUrl.Trim(), StringComparison.OrdinalIgnoreCase);
        if (_session.InLobby && _session.Code == code && !otherServer)
        {
            ShowBubble("Du bist schon drin.", 4, BubbleLevel.Important);
            return;
        }
        var text = "Du bist eingeladen" + (otherServer ? $" (Server: {Invite.HostOf(server)})." : ".");
        var offer = new Offer(code, server, text, _session.InLobby ? "Lobby wechseln?" : "Lobby beitreten?", Back: false);
        // Wer noch nie einen Namen gewählt hat, soll ihn sehen, bevor Freunde ihn lesen: das Fenster fragt dann beides auf einmal.
        if (!_settings.NameChosen && !_session.InLobby)
        {
            HideBubble(); // eine offene Frage des Rundgangs stünde sonst neben dem Fenster; sie kommt danach wieder
            _offer = offer;
            OpenLobbyWindow();
        }
        else Ask(offer, "Beitreten");
    }

    /// <summary>
    /// Wurde diese exe über eine Einladungsseite heruntergeladen, fragt die Krabbe beim ersten Start gleich danach.
    /// false, wenn es keine solche Einladung gibt oder sie schon erledigt ist.
    /// </summary>
    public bool OpenDownloadInvite()
    {
        var invite = Invite.FromDownload(Environment.ProcessPath!);
        if (invite == null || invite == _settings.DownloadInvite) return false;
        _downloadInvite = invite;
        OpenInvite(invite);
        return true;
    }

    /// <summary>Nach einem normalen Start: war man in den letzten 24 Stunden in einer Lobby, fragt die Krabbe, ob sie zurück soll.</summary>
    public void OfferLastLobby()
    {
        var (code, server) = (_settings.LastLobbyCode, _settings.LastLobbyServer);
        if (code.Length == 0 || server.Length == 0 || DateTime.UtcNow - _settings.LastLobbyAt > TimeSpan.FromHours(24)) return;
        var soon = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; // erst soll die Krabbe da sein
        soon.Tick += (_, _) =>
        {
            soon.Stop();
            if (_session.InLobby || _session.Busy || Asking || _offer != null || _updating || _settings.Frozen || !_settings.Welcomed || !IsVisible) return;
            if (_tour != Tour.Off) _tourAt = Now + 60; // die nachgeholte Tipp-Frage würde diese sonst verdrängen
            Interact();
            Ask(new Offer(code, server, "Zurück in deine Lobby?", "", Back: true), "Ja");
        };
        soon.Start();
    }

    private void Ask(Offer offer, string yes)
    {
        Action<bool?> choice = answer =>
        {
            _offerChoice = null;
            // Ohne Antwort bleibt eine Einladung im Menü stehen; zurück in die eigene Lobby führt ohnehin "Freunde einladen".
            if (answer is bool a) AnswerOffer(a);
            else if (offer.Back && _offer == offer)
            {
                _offer = null;
                _lobbyWindow?.ClearInvite();
            }
        };
        ShowChoice($"{offer.Text} {offer.Question}".TrimEnd(), yes, "Nein danke", choice,
            spoken: $"Zum Antworten ohne Maus: Windows-Taste plus B, Krabben-Symbol öffnen, ganz oben im Menü: {OfferLabel(offer).Replace("_", "")}.");
        (_offer, _offerChoice) = (offer, choice); // erst danach: eine ältere offene Frage räumt beim Verdrängen ihren eigenen Merker ab
    }

    /// <summary>Der Beitritt hat nicht geklappt, die Einladung gilt noch: gleich nochmal oder später aus dem Menü.</summary>
    private void AskAgain(string msg)
    {
        Action<bool?> choice = answer =>
        {
            _offerChoice = null;
            if (answer == true) AnswerOffer(true);
            else if (answer == false) ShowBubble("Gut, du findest es ganz oben in meinem Menü.", 4);
        };
        ShowChoice(msg, "Nochmal", "Später", choice, // kurz: beide Knöpfe müssen in eine Zeile passen, sonst wird die Blase zu hoch
            spoken: $"Zum Antworten ohne Maus: Windows-Taste plus B, Krabben-Symbol öffnen, ganz oben im Menü: {OfferLabel(_offer!).Replace("_", "")}.");
        _offerChoice = choice;
    }

    private static string OfferLabel(Offer offer) => offer.Back ? "Zu_rück in deine Lobby" : "E_inladung annehmen";

    /// <summary>Die Antwort auf die wartende Einladung, aus Blase, Menü oder Lobby-Fenster.</summary>
    private void AnswerOffer(bool yes)
    {
        if (_offer is not { } offer) return;
        CloseOfferQuestion();
        if (!yes)
        {
            if (offer.Back) _session.ForgetLobby();
            else DownloadInviteDone();
            _offer = null;
            _lobbyWindow?.ClearInvite();
            return;
        }
        if (_updating || _settings.Frozen) return; // schon beim Neustart: beitreten würde die neue Instanz nicht mitbekommen
        if (!_settings.NameChosen && !_session.InLobby) { OpenLobbyWindow(); return; }
        _ = JoinInviteAsync(offer.Code, offer.Server); // erledigt ist sie erst, wenn man drin ist: bis dahin kann man es nochmal versuchen
    }

    /// <summary>Man ist in der Lobby, oder es gibt sie nicht mehr: die Einladung ist erledigt, wo auch immer die Antwort kam.</summary>
    private void OfferDone()
    {
        CloseOfferQuestion();
        _offer = null;
        DownloadInviteDone();
    }

    private void CloseOfferQuestion()
    {
        if (_offerChoice != null) DismissChoice(_offerChoice); // mit null schlösse es auch eine fremde Frage
        _offerChoice = null;
    }

    private void DownloadInviteDone()
    {
        if (_downloadInvite == null) return;
        _settings.DownloadInvite = _downloadInvite;
        _settings.Save();
        _downloadInvite = null;
    }

    private async Task JoinInviteAsync(string code, string server)
    {
        if (_session.Busy) return;
        _leftLobby = null;
        if (_session.InLobby)
        {
            var old = (_session.Code!, _session.Server);
            await _session.LeaveAsync(forget: false); // erst raus: sonst verbindet sich die Sitzung beim Server-Wechsel in die alte Lobby zurück
            _leftLobby = old;
        }
        _sayArrived = true;
        // Bis zur Antwort können Sekunden vergehen; ein offenes Lobby-Fenster zeigt "Verbinde …" selbst. 18 s: länger wartet die Sitzung nie.
        if (_lobbyWindow is not { IsLoaded: true }) ShowBubble("Ich klopfe an …", 18);
        await _session.JoinAsync(code, server);
    }

    /// <summary>"Du bist drin! Tom und Lea sind hier."</summary>
    private static string ArrivedText(IReadOnlyList<string> names) => "Du bist drin! " + names.Count switch
    {
        0 => "Noch ist niemand da. Ich sage Bescheid, sobald jemand kommt.",
        1 => $"{names[0]} ist hier.",
        2 => $"{names[0]} und {names[1]} sind hier.",
        _ => $"{names[0]}, {names[1]} und {names.Count - 2} mehr sind hier.",
    };

    private string AnimName => _state switch
    {
        State.Petted => "petted",
        State.Sleep => "sleep",
        State.Walk => "walk",
        State.Held => "held",
        State.Falling => "fall",
        _ => "idle",
    };

    private CrabPose ComputePose(double now)
    {
        var p = new CrabPose();
        switch (_state)
        {
            case State.Idle:
                p = p with { Bob = Calm ? 0 : (int)(now * 1.6) % 2 };
                break;
            case State.Walk:
                p = p with { Legs = (int)(now * 8) % 2 + 1, Look = _facing, Bob = (int)(now * 4) % 2 }; // wippt beim Gehen
                break;
            case State.Petted:
                int beat = (int)(now * 5) % 2;
                p = p with { Eyes = Eyes.Happy, Cheeks = true, Bob = beat, Arms = beat == 0 ? Arms.Up : Arms.Down };
                break;
            case State.Sleep:
                p = p with { Eyes = Eyes.Sleep, Cheeks = true, Bob = Calm ? 0 : (int)(now * 0.7) % 2 };
                break;
            case State.Held:
                p = _lulled ? p with { Eyes = Eyes.Sleep, Cheeks = true } : p with { Legs = (int)(now * 12) % 2 + 1, Arms = Arms.Up };
                break;
            case State.Falling:
                p = p with { Arms = Arms.Up, Turn = (int)Math.Floor(_spin) & 3 };
                break;
            case State.Float:
                p = p with { Arms = Arms.Up, Eyes = Eyes.Happy, Cheeks = true };
                break;
            case State.Climb:
                p = p with { Legs = (int)(now * 8) % 2 + 1, Turn = _x < Area.Width / 2 ? 1 : 3 }; // die Füße an der Wand
                break;
            case State.Hang:
                p = p with { Legs = (int)(now * 8) % 2 + 1, Turn = 2, Look = -_hangDir };
                break;
            case State.Tag:
                bool wave = (int)(now * 5) % 2 == 0;
                p = _lift > 0 ? p with { Arms = Arms.Up, Look = _facing }
                    : _fleeing ? p with { Legs = (int)(now * 16) % 2 + 1, Look = _facing }
                    : p with { Eyes = Eyes.Happy, Bob = wave ? 1 : 0, Arms = wave ? Arms.LeftUp : Arms.RightUp }; // ätsch!
                break;
            case State.Landing:
                p = p with { Squash = true, Eyes = Eyes.Closed };
                break;
            case State.Dance:
                int step = (int)(now * 4) % 4;
                p = p with { Eyes = Eyes.Happy, Cheeks = true, Bob = step % 2, Legs = step % 2 + 1, Arms = step switch { 0 => Arms.LeftUp, 2 => Arms.RightUp, _ => Arms.Up } };
                break;
        }

        // Blinzeln
        if (now > _nextBlink)
        {
            _blinkUntil = now + 0.14;
            _nextBlink = now + 2.5 + Rnd.NextDouble() * 4;
        }
        if (now < _blinkUntil && _state is State.Idle or State.Walk)
            p = p with { Eyes = Eyes.Closed };

        return p;
    }

    /// <summary>Tippen: Scheren abwechselnd hoch (wie Bongo Cat). Nur für die eigene Anzeige, siehe <see cref="AppSettings.ShareTyping"/>.</summary>
    private CrabPose WithTyping(CrabPose p, double now)
    {
        bool typing = now - _lastKey < 0.18;
        if (typing && _state is State.Idle or State.Walk or State.Petted)
            p = p with { Arms = _armToggle ? Arms.LeftUp : Arms.RightUp };
        return p;
    }

    private void Enter(State s, double until)
    {
        _state = s;
        _stateUntil = until;
        _nextFx = 0;
    }

    private void Interact()
    {
        _lastInteraction = Now;
        if (_state == State.Sleep) Enter(State.Idle, Now + 2);
    }

    // ---------- Rundgang ----------

    private void StartTour(double delay)
    {
        Interact(); // "Rundgang nochmal" aus der Hilfe: eine schlafende Krabbe wacht dafür auf
        _tour = Tour.Stroke;
        _pausedTour = Tour.Off;
        _skipRest = false;
        _tourShown = 0;
        _tourAt = Now + delay;
    }

    private string TourText(Tour t) => t switch
    {
        Tour.Stroke => "Hallo! Streichle mich: Maus hin und her. Keine Lust? Rechtsklick.",
        // Gelobt wird nur, was wirklich passiert ist: ging es weiter, weil niemand gestreichelt hat, ohne "Schön!".
        Tour.Lift => _tourStepDone ? "Schön! Zieh mich hoch und lass los." : "Noch was: Zieh mich hoch und lass los.",
        Tour.Typing => "Beim Tippen wackle ich mit und zähle. Nie, was.",
        Tour.Menu => "Rechtsklick öffnet mein Menü: Lobby, Verstecken und mehr.", // wo sie versteckt wohnt, sagt ToggleHidden
        _ => "",
    };

    /// <summary>Weiter zum nächsten Hinweis, nach delay Sekunden (Zeit für die Reaktion, z. B. Herzchen).</summary>
    /// <param name="done">false, wenn der Hinweis ohne Reaktion übersprungen wurde.</param>
    private void NextTourStep(double delay, bool done = true)
    {
        _tourStepDone = done;
        _tour = _tour switch
        {
            // Den Ausweg (Rechtsklick) nennt schon die erste Blase; die Menü-Blase folgt beim ersten Mal erst nach Farbe und Tipp-Frage.
            // Die Farbe wählt, wer die Krabbe zum ersten Mal sieht; "Rundgang nochmal" fragt nicht erneut.
            Tour.Stroke => _settings.Welcomed ? Tour.Menu : Tour.Color,
            // Beim ersten Mal kommt die Tipp-Frage gleich nach der Farbe, solange die Person noch hinschaut; beim Wiederholen steht Tippen am Ende.
            Tour.Color => Tour.Typing,
            Tour.Typing => _settings.Welcomed ? Tour.Done : Tour.Menu,
            Tour.Menu => Tour.Lift,
            Tour.Lift => _settings.Welcomed ? Tour.Typing : Tour.Done,
            _ => Tour.Off,
        };
        _tourShown = 0;
        _tourAt = Now + delay;
        if (_tour == Tour.Off) EndTour();
    }

    private Tour _pausedTour = Tour.Off;

    /// <summary>Eine Einladung geht vor: der Rundgang wartet und macht danach beim selben Hinweis weiter.</summary>
    private void PauseTour()
    {
        if (_tour == Tour.Off) return;
        // Vor der neuen Frage: die Antwort auf eine verdrängte Rundgang-Frage findet so keinen Rundgang, den sie weiterschalten könnte.
        (_pausedTour, _tour) = (_tour, Tour.Off);
        _tourAt = Now + 3;
    }

    /// <summary>Weiter, wenn die Einladung erledigt ist: keine Frage oder Meldung mehr, Beitritt durch, Lobby-Fenster (Namensfeld) zu.</summary>
    private void ResumeTour(double now)
    {
        if (BubbleHoldsPet || _session.Busy || _lobbyWindow is { IsVisible: true }) { _tourAt = now + 3; return; }
        if (now < _tourAt) return;
        (_tour, _pausedTour) = (_pausedTour, Tour.Off);
        _tourShown = 0;
        Interact(); // eine inzwischen eingeschlafene Krabbe wacht dafür auf
    }

    private void EndTour()
    {
        Interact(); // die Schlafuhr beginnt neu: der letzte Hinweis (Menü, Symbol neben der Uhr) soll nicht vor einer schlafenden Krabbe stehen
        _tour = Tour.Off;
        if (_typingUndecided)
        {
            // nie gefragt oder abgebrochen: im Zweifel bleibt der Hook aus, die Frage kommt beim nächsten Start einmal wieder
            HideBubble();
            SetTyping(false);
            _settings.TypingOpen = !_lateAsk;
            _settings.Save();
        }
        if (_settings.Welcomed) return;
        _settings.Welcomed = true;
        _settings.Save();
    }

    private void UpdateTour(double now)
    {
        if (_pausedTour != Tour.Off && IsVisible && !Crab.ContextMenu.IsOpen) ResumeTour(now);
        if (_tour == Tour.Off || now < _tourAt || !IsVisible || Crab.ContextMenu.IsOpen) return; // versteckt oder Menü offen: kein Hinweis ins Leere
        // Nicht dazwischenreden, wenn die Krabbe schläft, gehalten wird oder fällt.
        if (_state is not (State.Idle or State.Walk)) { _tourAt = now + 3; return; }

        if (_tour == Tour.Typing && !_typingUndecided && !_settings.ShowTyping) { NextTourStep(0); return; } // nichts zu zeigen, wenn aus
        if (_tour == Tour.Typing && _typingUndecided)
        {
            // Der Hook hängt erst nach einem Ja. Ohne Antwort (45 s) oder bei Rechtsklick bleibt er aus.
            ShowChoice("Soll ich beim Tippen mit den Scheren wackeln und mitzählen? Welche Taste, merke ich mir nie.", "Ja", "Nein danke", answer =>
            {
                Interact();
                // Keine Antwort (Zeit um): der Hook bleibt aus, aber entschieden ist nichts; EndTour fragt beim nächsten Start nochmal.
                if (answer is bool yes) SetTyping(yes);
                ContinueAfterTypingQuestion();
            }, spoken: "Zum Antworten ohne Maus: Windows-Taste plus B, beim Krabben-Symbol das Menü öffnen, dann Tippen, Auf Tippen reagieren.");
            _tourAt = double.MaxValue; // auf die Antwort warten
            return;
        }
        if (_tour == Tour.Color)
        {
            // Zufällig vergeben ist die Farbe schon (AppSettings): wer nichts wählt, behält sie.
            ShowColorChoice("Welche Farbe soll ich haben? Geht später auch unter „Aussehen …“.", _settings.Color, key =>
            {
                Interact();
                if (key != null && key != _settings.Color)
                {
                    _settings.Color = key;
                    _settings.Save();
                    SetColor(key);
                }
                if (_tour == Tour.Color) NextTourStep(1.5, done: key != null); // beim Rechtsklick ging es schon weiter
            }, spoken: "Zum Antworten ohne Maus: Windows-Taste plus B, Krabben-Symbol öffnen, im Menü Aussehen.");
            _tourAt = double.MaxValue; // auf die Antwort warten
            return;
        }
        if (_tour == Tour.Done)
        {
            EndTour(); // zuerst: bei offener Tipp-Frage räumt EndTour die Blase weg
            Hop();
            var type = _settings.ShowTyping ? " Tipp mal was." : "";
            var rest = _helpBadge != null ? "Den Rest verrät gleich mein „?“." : "Den Rest findest du in meinem Menü unter „So geht's“.";
            ShowBubble($"Fertig!{type} {rest}", 9, BubbleLevel.Important);
            return;
        }
        if (_tour == Tour.Menu)
        {
            // Der Menü-Hinweis bleibt länger stehen als die Gesten: er ist der Ausweg. Danach geht es mit den Gesten weiter.
            ShowBubble(TourText(_tour), 10, BubbleLevel.Important);
            NextTourStep(12, done: false);
            return;
        }
        // Zwei Hinweise ohne Reaktion: die Person will diese Geste gerade nicht, also weiter.
        if (_tourShown >= 2) { NextTourStep(1, done: false); return; }

        ShowBubble(TourText(_tour), 7, BubbleLevel.Important);
        _tourShown++;
        _tourAt = now + 12;
    }

    private void ContinueAfterTypingQuestion()
    {
        if (_tour != Tour.Typing) return;
        if (_lateAsk || _skipRest) EndTour(); else NextTourStep(1.5);
    }

    /// <summary>Kleiner Hüpfer, den jemand anders auslöst (Zwicken, High-Five, Kitzeln). Ruhig: nur die Blase, kein Hüpfer.</summary>
    private void Hop()
    {
        Interact();
        _dodging = _byHand = false;
        _vx = 0;
        if (Calm) return;
        _vy = -Math.Min(700, 900 * PxDip / 5); // bei kleiner Krabbe kleiner
        Enter(State.Falling, double.MaxValue);
    }

    /// <summary>Tanzt 6 s: Scheren und Beine wechseln im Takt, die anderen sehen es über die Pose. Ruhig und gehalten: kein Tanz.</summary>
    private void StartDance()
    {
        Interact();
        if (Calm || Airborne || _state == State.Tag) return;
        _dodging = false;
        Enter(State.Dance, Now + 6);
    }

    private void Pet()
    {
        Interact();
        LastPet = Now;
        if (_tour == Tour.Stroke) NextTourStep(2.5);
        if (Airborne || _state == State.Tag) return;
        if (_state != State.Petted) Enter(State.Petted, Now + 1.6);
        else _stateUntil = Now + 1.6;
    }

    private void OnKey()
    {
        _keyCount++;
        _lastKey = Now;
        _armToggle = !_armToggle;
        Interact();
        if (_tour == Tour.Typing) NextTourStep(3.5); // die Scheren zeigen selbst, was gemeint war
        // Der Zähler erscheint erst nach einer Tipp-Pause (siehe OnFrame), nur Meilensteine melden sich sofort.
        if (_keyCount % 1000 == 0) ShowBubble($"{_keyCount:N0} Tasten – fleißig!", 4);
    }

    /// <summary>Zähler mit Beschriftung, aber nur in der Pause und nur, wenn die Blase frei ist: er überdeckt nie eine Meldung.</summary>
    private void UpdateCounter(double now)
    {
        // Ruhig: erst nach einer längeren Pause und höchstens alle 20 s, sonst poppt nach jedem Satz eine Zahl auf.
        if (!_settings.ShowCounter || _keyCount == _countShown || now - _lastKey < 2.5 || now - _counterAt < 20 || BubbleBusy) return;
        _countShown = _keyCount;
        _counterAt = now;
        ShowBubble($"{_keyCount:N0} Tasten", 2.5, BubbleLevel.Ambient);
    }

    /// <summary>Verbindungsabbruch auch dann sichtbar machen, wenn das Lobby-Fenster zu ist (die Gäste verschwinden sonst grundlos).</summary>
    private void OnSessionChanged()
    {
        if (_session.Reconnecting && !_reconnectShown && _lobbyWindow is not { IsLoaded: true })
        {
            _reconnectShown = true;
            ShowBubble("Verbindung zur Lobby verloren, ich versuche es weiter …", 5, BubbleLevel.Important);
        }
        else if (!_session.Reconnecting) _reconnectShown = false;

        if (_goBack is { } back && !_session.Busy)
        {
            _goBack = null;
            if (!_session.InLobby) _ = _session.JoinAsync(back.Code, back.Server);
            return;
        }

        if (_session.InLobby && _session.Code == _offer?.Code) OfferDone();
        if (_session.InLobby && _sayArrived)
        {
            _sayArrived = false;
            _leftLobby = null;
            // Das offene Lobby-Fenster zeigt es selbst.
            if (_lobbyWindow is { IsLoaded: true }) { if (!Asking) HideBubble(); }
            else ShowBubble(ArrivedText(_session.Players.Select(p => p.Name).ToList()), 5);
        }

        // Beim ersten Freund einmal zeigen, was mit fremden Krabben geht; ein Rundgang oder eine Frage hat Vorrang, dann beim nächsten Mal.
        if (!_settings.GesturesShown && _session.Players.Count > 0 && IsVisible && !BubbleHoldsPet)
        {
            _settings.GesturesShown = true;
            _settings.Save();
            ShowBubble($"Da ist {_session.Players[^1].Name}! Doppelklick auf die Krabbe zwickt sie. Rechtsklick zeigt, was du sonst noch mit ihr machen kannst.", 10, BubbleLevel.Important);
        }
    }

    // ---------- Maus ----------

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_state == State.Tag)
        {
            Caught(Area.Left, Area.Right - CrabWidth);
            e.Handled = true;
            return;
        }
        _pressed = true;
        _pressPoint = CursorLocal();
        Crab.CaptureMouse();
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        // Die Krabbe lebt auf dem Monitor, auf dem man sie loslässt; nachgeschaut wird nur, wenn der Zeiger ihren verlässt.
        if (_dragging && !Monitor.Work.Contains(Native.CursorPx())) SetMonitor(Native.MonitorAt(Native.CursorPx()));
        var pos = CursorLocal();
        var wa = Area;

        if (_pressed)
        {
            if (!_dragging && (pos - _pressPoint).Length > 5)
            {
                _dragging = true;
                Interact();
                if (_tour == Tour.Lift) NextTourStep(3);
                double crabTop = wa.Bottom - _lift - CrabHeight;
                _grabOffset = new Point(pos.X - _x, pos.Y - crabTop);
                DragStarted(caughtInFlight: _state == State.Falling && _lift > 60);
                Enter(State.Held, double.MaxValue);
            }
            if (_dragging)
            {
                _x = pos.X - _grabOffset.X;
                double crabBottom = pos.Y - _grabOffset.Y + CrabHeight;
                _lift = Math.Clamp(wa.Bottom - crabBottom, 0, Math.Max(0, wa.Height - CrabHeight));
                _x = Math.Clamp(_x, wa.Left, Math.Max(wa.Left, wa.Right - CrabWidth));
                // Wurf-Tempo, geglättet über die letzten Bewegungen (DIP/s; y nach unten positiv wie _vy).
                double t = Now, step = t - _lastDragMove;
                if (step > 0.001 && step < 0.1)
                {
                    _throwVx = 0.5 * _throwVx + 0.5 * (pos.X - _lastMouse.X) / step;
                    _throwVy = 0.5 * _throwVy + 0.5 * (pos.Y - _lastMouse.Y) / step;
                }
                _lastDragMove = t;
                PlaceCrab(_x, _lift); // sofort, nicht erst beim nächsten Takt: sonst hängt sie der Maus hinterher
                Dragged(pos, wa.Left, Math.Max(wa.Left, wa.Right - CrabWidth));
            }
        }
        else
        {
            // Streicheln: genug Mausbewegung über der Krabbe in kurzer Zeit
            double now = Now;
            if (now - _lastStroke > 0.6) _strokeDist = 0;
            else _strokeDist += (pos - _lastMouse).Length;
            _lastStroke = now;
            if (_strokeDist > PetStrokeDistance)
            {
                _strokeDist = 0;
                Pet();
            }
        }
        _lastMouse = pos;
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        bool wasDragging = _dragging;
        _pressed = false;
        _dragging = false;
        Crab.ReleaseMouseCapture();
        if (wasDragging) DropCrab(thrown: true);
        else if (_state == State.Float) PopBalloon();
        else Pet();
        e.Handled = true;
    }

    /// <summary>Ruht der Zeiger auf ihr, trippelt sie zur Seite (im Ruhig-Modus steht sie sofort daneben), statt versteckt werden zu müssen.</summary>
    private void DodgeRestingCursor(double now, double minX, double maxX)
    {
        // Mit offenem Menü ruht der Zeiger auf einem Eintrag, nicht auf der Krabbe: sie darf ihm nicht unter den Händen wegziehen.
        bool allowed = !_pressed && !_dodging && !Crab.ContextMenu.IsOpen && (_state is State.Idle or State.Walk or State.Sleep);
        if (DodgeTarget(now, _x, _lift, minX, maxX, allowed) is not double target) return;
        _targetX = target;
        Interact();
        if (Calm) { _x = _targetX; Enter(State.Idle, now + 3); return; }
        _dodging = true;
        Enter(State.Walk, double.MaxValue);
    }

    /// <summary>Monitor und Stelle merken, damit sie nach einem Neustart dort steht.</summary>
    private void RememberHome()
    {
        double room = Area.Width - CrabWidth;
        _settings.Monitor = Monitor.Name;
        _settings.MonitorX = room > 0 ? Math.Clamp(_x / room, 0, 1) : 0.5;
        _settings.Save();
    }

    /// <param name="thrown">Mit der Maus losgelassen: sie fliegt mit deren Tempo weiter (stand die Maus zuletzt still, fällt sie nur).</param>
    private void DropCrab(bool thrown = false)
    {
        _dragging = false;
        _pressed = false;
        bool moving = thrown && !Calm && Now - _lastDragMove < 0.08; // Ruhig: kein Flug, sie fällt nur
        const double MaxThrow = 2500;
        _vx = moving ? Math.Clamp(_throwVx, -MaxThrow, MaxThrow) : 0;
        _vy = moving ? Math.Clamp(_throwVy, -MaxThrow, MaxThrow) : 0;
        _throwVx = _throwVy = 0;
        if (Math.Abs(_vx) > 50) _facing = Math.Sign(_vx);
        RememberHome();
        _byHand = thrown;
        if (thrown && ReleasedIntoPlay(Area.Left, Math.Max(Area.Left, Area.Right - CrabWidth))) return;
        if (_lift > 0 || _vy < 0) Enter(State.Falling, double.MaxValue);
        else Enter(State.Landing, Now + 0.18);
    }

    // ---------- Rechtsklick-Menü ----------

    /// <summary>
    /// Das Menü als Daten: Rechtsklick-Menü und Tray-Menü zeigen beide genau das hier.
    /// Oben, was man jetzt gleich braucht (weg da, Lobby, Hilfe), in der Mitte Einstellungen, unten Beenden allein.
    /// In der Lobby wandern die Lobby-Aktionen unter einen Eintrag, damit die oberste Ebene bei sieben bleibt.
    /// "Freunde einladen" steht immer an derselben Stelle, ob mit oder ohne Lobby.
    /// Eine unbeantwortete Einladung und ein wartendes Update stehen ganz oben: wer die Blase verpasst oder "Später" gesagt hat, findet sie dort wieder.
    /// </summary>
    private List<MenuEntry> BuildMenuModel()
    {
        var loading = MenuEntry.Item("Lade Update …", () => { }, enabled: false);
        // Während die neue Instanz startet, geht nichts: Verlassen löschte die Lobby, Beenden nähme das Zurückrollen mit.
        if (_settings.Frozen) return new() { loading };

        var items = new List<MenuEntry>
        {
            MenuEntry.Item(IsVisible ? "_Verstecken (30 Min.)" : "Krabbe wieder _zeigen", ToggleHidden),
            MenuEntry.Item("_Freunde einladen", () => InviteFriends()),
            _session.InLobby ? LobbyMenu() : MenuEntry.Item("_Lobby …", OpenLobbyWindow),
        };

        // Ein Weg zum anderen Bildschirm ohne Maus (und wenn die Krabbe hinter einem Vollbildfenster steckt).
        if (Native.Monitors().Count > 1)
            items.Insert(1, MenuEntry.Item("Auf den _anderen Bildschirm", MoveToNextMonitor));

        items.Add(MenuEntry.Item("Ausse_hen …", OpenLook));
        items.Add(PlayMenu());
        items.Add(MenuEntry.Item("_So geht's", OpenHelp));

        if (LastBubble != null)
            items.Add(MenuEntry.Item("Letzte Sprechblase _nochmal", () => ShowBubble(LastBubble, 6, BubbleLevel.Important)));

        items.Add(MenuEntry.Separator());

        // Alles zum Tippen an einer Stelle. Ohne Hook gibt es weder Zähler noch etwas zu zeigen: dann steht nur der Hauptschalter da, keine grauen Einträge.
        var typing = new List<MenuEntry> { MenuEntry.Toggle("Auf Tippen _reagieren (ohne mitzulesen)", _settings.ShowTyping, AnswerTypingFromMenu) };
        if (_settings.ShowTyping)
            typing.AddRange(new[]
            {
                MenuEntry.Toggle("Zähler _anzeigen", _settings.ShowCounter, on => { _settings.ShowCounter = on; _settings.Save(); if (!on) HideAmbientBubble(); }),
                MenuEntry.Toggle("_Meine Scheren für Lobby-Freunde zeigen", _settings.ShareTyping, on => { _settings.ShareTyping = on; _settings.Save(); }),
                MenuEntry.Item("Zähler zurück_setzen", () => { _keyCount = 0; _countShown = 0; ShowBubble("Ich zähle wieder bei 0", 2); }),
            });
        items.Add(MenuEntry.Group("_Tippen", typing.ToArray()));

        // Größe steht als Abschnitt in derselben Ebene, statt eine dritte Menüebene aufzumachen.
        items.Add(MenuEntry.Group("_Größe und Bewegung",
            // Ruhig schließt Herumlaufen ein: solange es gilt, ist der Schalter grau, statt etwas anzuzeigen, das nichts bewirkt.
            MenuEntry.Heading("Bewegung"),
            MenuEntry.Toggle(Calm ? "_Herumlaufen (aus, solange ruhig)" : "_Herumlaufen", _settings.Walking && !Calm, on => { _settings.Walking = on; _settings.Save(); }, enabled: !Calm),
            MenuEntry.Toggle(SystemParameters.ClientAreaAnimation ? "_Ruhig (kein Laufen, kein Wippen)" : "_Ruhig (Windows-Animationen sind aus)", Calm, on => { _settings.Calm = on; _settings.Save(); },
                enabled: SystemParameters.ClientAreaAnimation),
            MenuEntry.Separator(),
            MenuEntry.Heading("Größe"),
            MenuEntry.Radio("_Klein", _settings.Scale == 3, _ => SetScale(3)),
            MenuEntry.Radio("_Mittel", _settings.Scale == 5, _ => SetScale(5)),
            MenuEntry.Radio("_Groß", _settings.Scale == 7, _ => SetScale(7))));

        items.Add(MenuEntry.Item("_Eigener Server …", () => OpenServerWindow()));

        if (Updater.Enabled)
            items.Add(MenuEntry.Toggle("Nach U_pdates suchen", _settings.CheckUpdates, SetCheckUpdates));

        items.Add(MenuEntry.Separator());
        items.Add(MenuEntry.Item("_Beenden", () => _ = QuitAsync()));

        if (_offer != null && !_session.Busy) items.Insert(0, MenuEntry.Item(OfferLabel(_offer), () => AnswerOffer(true)));
        if (_updating) items.Insert(0, loading);
        else if (_update is { } update) items.Insert(0, MenuEntry.Item($"_Update auf {update.Version}", () => _ = UpdateAsync()));
        return items;
    }

    /// <summary>
    /// Alles zur Lobby in einem Untermenü, außer dem Einladen: das steht eine Ebene höher.
    /// Die Emotes stehen als Abschnitt in derselben Ebene, statt eine dritte Menüebene aufzumachen.
    /// </summary>
    private MenuEntry LobbyMenu()
    {
        var entries = new List<MenuEntry>
        {
            MenuEntry.Item("Lobby-_Fenster …", OpenLobbyWindow),
            MenuEntry.Item("_Etwas sagen …", () => { OpenLobbyWindow(); _lobbyWindow?.FocusChat(); }),
            MenuEntry.Separator(),
            MenuEntry.Heading("Emote"),
        };
        entries.AddRange(EmoteLabels.Select(e => MenuEntry.Item(e.Key == "winken" ? "Wi_nken" : "_" + e.Label, () => _session.SendEmote(e.Key))));
        entries.Add(MenuEntry.Item("Alle _tanzen", () => _session.SendDance()));
        entries.Add(MenuEntry.Item(_session.LastHeard != null ? "Letzten _Satz nachäffen" : "Letzten _Satz nachäffen (noch keiner da)", () => _session.SendMock(), enabled: _session.LastHeard != null));
        return MenuEntry.Group("_Lobby", entries.ToArray());
    }

    /// <summary>"Freunde einladen" aus Menü und Lobby-Fenster: Lobby herstellen und den Link kopieren.</summary>
    /// <param name="done">Meldet, ob das Kopieren geklappt hat; ohne sagt es die Krabbe.</param>
    private void InviteFriends(Action<bool>? done = null)
    {
        if (_settings.Frozen) return;
        if (!_session.InLobby)
        {
            // Zuerst der Server: ohne ihn wäre der Name umsonst eingetippt. Nach dem Speichern geht es hier von selbst weiter.
            if (string.IsNullOrWhiteSpace(_settings.ServerUrl)) { OpenServerWindow(() => InviteFriends(done)); return; }
            // Wer noch nie einen Namen gewählt hat, soll ihn sehen, bevor Freunde ihn lesen.
            if (!_settings.NameChosen) { OpenLobbyWindow(); return; }
        }
        _session.GatherFriends(() =>
        {
            bool copied = true;
            try { Clipboard.SetText(Invite.Format(_session.Code!, _session.Server)); }
            catch { copied = false; } // ein anderes Programm hält die Zwischenablage
            if (done != null) done(copied);
            // Sagen statt "kopiert" vorzutäuschen oder zu schweigen.
            else if (!copied) ShowBubble("Das Kopieren hat nicht geklappt, die Zwischenablage ist gerade belegt. Versuch es gleich nochmal.", 5, BubbleLevel.Important);
            else if (Invite.IsLocalOnly(_session.Server))
                ShowBubble("Link kopiert. Achtung: localhost gibt es nur auf diesem Rechner, Freunde kommen damit nicht rein.", 6, BubbleLevel.Important);
            else ShowBubble("Link kopiert! Schick ihn deinen Freunden.", 4);
        });
    }

    /// <param name="invite">"Freunde einladen" ohne bekannten Server: läuft, sobald eine Adresse gespeichert ist.</param>
    private void OpenServerWindow(Action? invite = null)
    {
        if (_settings.Frozen) return;
        Interact();
        if (_serverWindow is not { IsLoaded: true })
        {
            _serverWindow = new ServerWindow(_settings, invite);
            Native.ShowCentered(_serverWindow, Monitor);
        }
        _serverWindow.Activate();
    }

    private ServerWindow? _serverWindow;

    private void BuildMenu(ContextMenu menu)
    {
        menu.Items.Clear();
        PixelMenu.Fill(menu.Items, BuildMenuModel());
    }

    /// <summary>Antwort über das Menü: die offene Frage in der Blase ist damit beantwortet und geht zu, ohne als "Nein" zu zählen.</summary>
    private void AnswerTypingFromMenu(bool on)
    {
        DismissChoice();
        SetTyping(on);
        ContinueAfterTypingQuestion();
    }

    /// <summary>Hauptschalter für alles, was mit Tastatureingaben zu tun hat: aus = Hook ausgehängt, kein Zähler, keine Scheren.</summary>
    private void SetTyping(bool on)
    {
        _typingUndecided = false;
        _settings.TypingOpen = false; // entschieden (auch über das Menü): nichts mehr nachzufragen
        _settings.ShowTyping = on;
        _settings.Save();
        if (on) { _keys.Start(); return; }
        _keys.Stop();
        _lastKey = -10;
        HideAmbientBubble();
    }

    /// <summary>
    /// Die Krabbe ist immer im Vordergrund und fängt Klicks in ihrem Rechteck ab. Wer gerade etwas an dieser Stelle
    /// anklicken muss, schickt sie für 30 Minuten weg; über das Tray-Symbol holt man sie früher zurück.
    /// </summary>
    private void ToggleHidden()
    {
        if (IsVisible)
        {
            if (_state == State.Tag) EndTag();
            Hide();
            foreach (var b in _babies) b.Hide();
            _session.SetHidden(true); // "Verstecken" heißt: der Bildschirm ist frei, auch von den Gästen
            _hiddenAt = Now;
            PauseBubble();
            if (!_hideNoticeShown)
            {
                _hideNoticeShown = true; // einmal pro Start: sagen, wo die Krabbe jetzt wohnt
                _tray.Notify("Ich bin im Symbol neben der Uhr (ggf. unter ^). Ein Klick darauf holt mich zurück. Spätestens in 30 Minuten komme ich selbst.");
            }
            _tray.SetHint($"Versteckt bis {DateTime.Now.AddMinutes(30):HH:mm} Uhr. Klick holt mich zurück.");
            _hideTimer?.Stop();
            _hideTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(30) };
            _hideTimer.Tick += (_, _) => ToggleHidden();
            _hideTimer.Start();
        }
        else
        {
            _hideTimer?.Stop();
            _hideTimer = null;
            Show(); // ShowActivated = false: nimmt keinen Fokus weg
            foreach (var b in _babies) b.Show();
            _tray.SetHint(null);
            _session.SetHidden(false);
            _lastInteraction = Now; // sonst schläft sie nach 30 versteckten Minuten sofort wieder ein
            // Ungesehen läuft nichts ab: Blase und Rundgang haben dieselbe Zeit wie vor dem Verstecken.
            double away = Now - _hiddenAt;
            ResumeBubble();
            if (_tour != Tour.Off && _tourAt != double.MaxValue) _tourAt += away;
        }
    }

    private async Task QuitAsync()
    {
        if (_settings.Frozen) return; // ein Menü, das beim Start der neuen Instanz schon offen war
        await _session.LeaveAsync(forget: false);
        Application.Current.Shutdown();
    }

    private void OpenHelp() => OpenHelp(secrets: false);

    private void OpenHelp(bool secrets)
    {
        Interact();
        MarkHelpSeen();
        if (_helpWindow is { IsLoaded: true })
        {
            if (secrets) _helpWindow.ShowSecrets();
            _helpWindow.Activate();
            return;
        }
        _helpWindow = new HelpWindow(_settings.Color, _settings.ShowTyping, _settings.Found, () => StartTour(delay: 1));
        if (secrets) _helpWindow.ShowSecrets();
        Native.ShowCentered(_helpWindow, Monitor); // auf dem Monitor der Krabbe, nicht dort, wo gerade die Maus steht
        _helpWindow.Activate();
    }

    /// <summary>Setzt die Krabbe auf den nächsten Monitor, an dieselbe Stelle (anteilig), und zeigt sie dort.</summary>
    private void MoveToNextMonitor()
    {
        var all = Native.Monitors();
        if (all.Count < 2) return;
        double room = Area.Width - CrabWidth;
        double share = room > 0 ? _x / room : 0.5;
        int i = all.FindIndex(m => m.Name == Monitor.Name);
        SetMonitor(all[(i + 1) % all.Count]);
        _x = share * Math.Max(0, Area.Width - CrabWidth);
        _lift = 0;
        _lastInteraction = Now;
        Enter(State.Idle, Now + 3);
        RememberHome();
        if (!IsVisible) ToggleHidden();
        ShowBubble("Hier wohne ich jetzt!", 3);
    }

    private void SetScale(int scale)
    {
        _settings.Scale = scale;
        _settings.Save();
        ApplyScale(scale);
        foreach (var b in _babies) b.FitTo(scale);
        _session.ApplyScale(scale);
    }

    private void OpenLobbyWindow()
    {
        if (_settings.Frozen) return; // dort könnte man die Lobby verlassen, die die neue Instanz gleich wieder betritt
        RaiseLobbyWindow();
        _lobbyWindow!.ShowLobby();
        if (_offer != null) _lobbyWindow.OfferInvite(Invite.Token(_offer.Code, _offer.Server), _offer.Text);
    }

    /// <summary>Farbe und Zubehör direkt aus dem Menü, ohne Umweg über die Lobby: "Fertig" schließt das Fenster dann wieder.</summary>
    private void OpenLook()
    {
        if (_settings.Frozen) return;
        bool wasOpen = _lobbyWindow is { IsLoaded: true };
        RaiseLobbyWindow();
        _lobbyWindow!.EditLook(closeAfter: !wasOpen);
    }

    private void RaiseLobbyWindow()
    {
        Interact();
        if (_lobbyWindow is { IsLoaded: true })
        {
            if (_lobbyWindow.WindowState == WindowState.Minimized) _lobbyWindow.WindowState = WindowState.Normal;
            _lobbyWindow.Activate();
        }
        else
        {
            _lobbyWindow = new LobbyWindow(_settings, _session, () => { SetColor(_settings.Color); SetHat(_settings.Hat); }, InviteFriends, () => AnswerOffer(false));
            Native.ShowCentered(_lobbyWindow, Monitor);
            _lobbyWindow.Activate();
        }
    }
}
