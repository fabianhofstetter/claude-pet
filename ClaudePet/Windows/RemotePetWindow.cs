using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaudePet.Interop;
using ClaudePet.Net;
using ClaudePet.Shared;
using ClaudePet.Sprites;

namespace ClaudePet.Windows;

/// <summary>Krabbe eines anderen Lobby-Spielers. Zeigt an, was der Besitzer schickt; kann gestreichelt und woanders abgesetzt werden.</summary>
public sealed class RemotePetWindow : PetWindow
{
    private readonly LobbySession _session;
    private Border? _nameTag;
    private readonly TextBlock _tagText;
    private readonly Border _tagSwatch;

    private double _x, _targetX, _lift, _targetLift;
    private bool _hasState;
    private CrabPose _pose;
    private string _anim = "idle";
    private double _lastTick = Now, _nextFx, _lastPetSent = -10;
    private double _strokeDist, _lastStroke;
    private Point _lastMouse;
    // Platz machen: Die Stelle kommt vom Besitzer, darum weicht sie nur hier lokal um _dodge aus, bis der Zeiger weg ist.
    private double _dodge, _dodgeUntil;
    private Point _dodgeFrom;
    // Ziehen: solange gehalten, zählt die Maus statt des Besitzers. Nach dem Loslassen bleibt sie dort, bis der Besitzer
    // die neue Stelle bestätigt (sonst spränge sie mit einem Zustand, der schon unterwegs war, kurz zurück).
    private bool _pressed, _dragging, _poking;
    private Point _pressPoint, _grab;
    private double _placedX, _placedUntil;

    public string PlayerId { get; }

    public RemotePetWindow(PlayerInfo player, int scale, LobbySession session) : base(player.Color, scale)
    {
        _session = session;
        PlayerId = player.Id;
        Title = $"Claude Pet – {player.Name}";
        SetHat(player.Hat);
        _tagSwatch = new Border
        {
            Width = 9, Height = 9, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(PetColors.Main(player.Color)),
            BorderBrush = Palette.InkBrush, BorderThickness = new Thickness(1.5),
        };
        _tagText = new TextBlock
        {
            Text = player.Name,
            FontFamily = new FontFamily("Segoe UI"),
            FontWeight = FontWeights.SemiBold,
            FontSize = PixelType.Body, // wie der Fließtext der Fenster; 12 px war auf dem Desktop kaum zu lesen
            Foreground = Palette.InkBrush,
            TextTrimming = TextTrimming.CharacterEllipsis, // ein langer Name darf das Schild nicht über das Fenster hinaus ziehen
        };

        _nameTag = new Border
        {
            // Pixelstil wie die Sprechblase: eckig, 2 px Tintenrand; ein Farbquadrat zeigt, welche Krabbe gemeint ist.
            Background = Palette.CreamBrush,
            BorderBrush = Palette.InkBrush,
            BorderThickness = new Thickness(2),
            Padding = new Thickness(5, 1, 6, 1),
            IsHitTestVisible = false,
            Child = new DockPanel { Children = { _tagSwatch, _tagText } },
        };
        Root.Children.Add(_nameTag);
        LayoutOverlays();

        var wa = Area;
        _x = _targetX = wa.Left + Rnd.NextDouble() * (wa.Width - CrabWidth);
        Opacity = 0; // erst zeigen, wenn der erste Zustand da ist

        Crab.MouseLeftButtonDown += (_, e) =>
        {
            // Doppelklick zwickt: der Besitzer hüpft und schimpft. Der zweite Klick streichelt dann nicht auch noch.
            _poking = e.ClickCount == 2;
            if (_poking) { LastPet = Now; _session.SendPoke(PlayerId); }
            _pressed = true;
            _pressPoint = CursorLocal();
            Crab.CaptureMouse();
            e.Handled = true;
        };
        Crab.MouseMove += OnMouseMove;
        // Rechtsklick: dieselben Aktionen wie in der Spielerliste des Lobby-Fensters (siehe LobbySession.PlayerMenu).
        Crab.ContextMenu = new ContextMenu();
        PixelTheme.Apply(Crab.ContextMenu);
        Crab.ContextMenuOpening += (_, e) =>
        {
            _pressed = false;
            Crab.ContextMenu.Items.Clear();
            PixelMenu.Fill(Crab.ContextMenu.Items, _session.PlayerMenu(PlayerId));
            if (Crab.ContextMenu.Items.Count == 0) e.Handled = true;
        };
        Crab.MouseLeftButtonUp += (_, e) =>
        {
            bool wasDragging = _dragging;
            _pressed = false;
            Crab.ReleaseMouseCapture(); // setzt eine gezogene Krabbe über LostMouseCapture ab
            if (!wasDragging && !_poking) Pet();
            e.Handled = true;
        };
        Crab.LostMouseCapture += (_, _) => { _pressed = false; if (_dragging) SetDown(); };

        OnTick(OnFrame);
        PlaceCrab(_x, 0);
    }

    private double NameTagHeight => _nameTag?.DesiredSize.Height ?? 0;

    protected override double BubbleBottom => Height - CrabHeight - NameTagHeight - 4;

    protected override void LayoutOverlays()
    {
        if (_nameTag != null)
        {
            _nameTag.MaxWidth = Width - 8;
            _nameTag.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var s = _nameTag.DesiredSize;
            Canvas.SetLeft(_nameTag, Math.Clamp(CrabCenterInWindow - s.Width / 2, 0, Math.Max(0, Width - s.Width)));
            Canvas.SetTop(_nameTag, Height - CrabHeight - s.Height - 2);
        }
        base.LayoutOverlays();
    }

    /// <summary>Name, Farbe oder Zubehör des Besitzers haben sich geändert.</summary>
    public void ApplyProfile(PlayerInfo p)
    {
        Title = $"Claude Pet – {p.Name}";
        SetColor(p.Color);
        SetHat(p.Hat);
        _tagText.Text = p.Name;
        _tagSwatch.Background = new SolidColorBrush(PetColors.Main(p.Color));
        LayoutOverlays();
    }

    /// <summary>Aktion aus dem Menü: "pet", "poke" oder eine Aktion aus <see cref="Protocol.Interactions"/>.</summary>
    public void Do(string key)
    {
        LastPet = Now; // wer gerade etwas mit ihr macht, will nicht, dass sie wegläuft
        switch (key)
        {
            case "pet": Pet(); break;
            case "poke": _session.SendPoke(PlayerId); break;
            default: if (_session.SendInteract(PlayerId, key)) SpawnHeart(); break; // sofortiges Feedback; die Wirkung zeigt der Besitzer
        }
    }

    public void ApplyState(NetMessage m)
    {
        var wa = Area;
        double minX = wa.Left, maxX = wa.Right - CrabWidth;
        _targetX = minX + Math.Clamp(m.X, 0, 1) * (maxX - minX);
        _targetLift = Math.Clamp(m.Y, 0, 1) * wa.Height;
        _pose = CrabPose.Decode(m.Pose);
        _anim = m.Anim ?? "idle";
        if (_dragging || (Now < _placedUntil && Math.Abs(_targetX - _placedX) > CrabWidth))
        {
            // Gehalten oder gerade abgesetzt: der Besitzer kennt die neue Stelle noch nicht.
            _targetX = _x;
            _targetLift = _lift;
        }
        else _placedUntil = 0;
        if (!_hasState)
        {
            _x = _targetX;
            _lift = _targetLift;
            _hasState = true;
            Opacity = 1;
        }
    }

    private void OnFrame()
    {
        double now = Now;
        double dt = Math.Clamp(now - _lastTick, 0, 0.1);
        _lastTick = now;

        var wa = Area;
        double minX = wa.Left, maxX = wa.Right - CrabWidth;
        if (_dragging)
        {
            ShowPose(_pose);
            PlaceCrab(_x, _lift);
            UpdateEffects(dt);
            return;
        }
        if (DodgeTarget(now, _x, _lift, minX, maxX, _hasState && _lift < 1 && !_pressed && !Crab.ContextMenu.IsOpen) is double dodgeTo)
        {
            _dodge = dodgeTo - _targetX;
            _dodgeUntil = now + 3;
            _dodgeFrom = CursorLocal();
            if (!SystemParameters.ClientAreaAnimation) _x = dodgeTo; // Animationen aus: sofort daneben statt gleiten
        }
        // Zurück an die echte Stelle erst, wenn der Zeiger die freigeräumte Stelle verlassen hat.
        if (_dodge != 0 && now > _dodgeUntil && (CursorLocal() - _dodgeFrom).Length > CrabWidth) _dodge = 0;
        double goal = Math.Clamp(_targetX + _dodge, minX, maxX);

        // Weich zum zuletzt empfangenen Zustand gleiten (Updates kommen nur 10x pro Sekunde)
        double k = Math.Min(1, dt * 12);
        _x = Math.Abs(goal - _x) > 400 ? goal : _x + (goal - _x) * k;
        _lift += (_targetLift - _lift) * k;

        if (_anim == "petted" && now > _nextFx) { SpawnHeart(); _nextFx = now + 0.28; }
        else if (_anim == "sleep" && now > _nextFx) { SpawnZ(); _nextFx = now + 1.5; }

        ShowPose(_pose);
        PlaceCrab(_x, Math.Max(0, _lift));
        UpdateEffects(dt);
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var pos = CursorLocal();
        if (_pressed)
        {
            var wa = Area;
            if (!_dragging && (pos - _pressPoint).Length > 5)
            {
                _dragging = true;
                _dodge = 0;
                _grab = new Point(pos.X - _x, pos.Y - (wa.Bottom - _lift - CrabHeight));
            }
            if (_dragging)
            {
                _x = Math.Clamp(pos.X - _grab.X, wa.Left, wa.Right - CrabWidth);
                _lift = Math.Clamp(wa.Bottom - (pos.Y - _grab.Y + CrabHeight), 0, wa.Height - CrabHeight);
                PlaceCrab(_x, _lift); // sofort, nicht erst beim nächsten Takt
            }
            return;
        }
        double now = Now;
        if (now - _lastStroke > 0.6) _strokeDist = 0;
        else _strokeDist += (pos - _lastMouse).Length;
        _lastStroke = now;
        _lastMouse = pos;
        if (_strokeDist > 80)
        {
            _strokeDist = 0;
            Pet();
        }
    }

    /// <summary>Losgelassen: Der Besitzer setzt seine Krabbe hier ab und lässt sie fallen, alle in der Lobby sehen das.</summary>
    private void SetDown()
    {
        _dragging = false;
        var wa = Area;
        double minX = wa.Left, maxX = wa.Right - CrabWidth;
        _targetX = _placedX = _x;
        _targetLift = _lift;
        _placedUntil = Now + 2;
        _session.SendPlace(PlayerId, maxX > minX ? (_x - minX) / (maxX - minX) : 0, _lift / wa.Height);
    }

    private void Pet()
    {
        LastPet = Now;
        SpawnHeart(); // sofortiges Feedback; der Besitzer schickt dann "petted" zurück
        if (Now - _lastPetSent > 0.8)
        {
            _lastPetSent = Now;
            _session.SendPet(PlayerId);
        }
    }
}
