using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClaudePet.Interop;
using ClaudePet.Sprites;

namespace ClaudePet.Windows;

/// <summary>
/// Eine geschlüpfte Baby-Krabbe: läuft der eigenen hinterher, lässt sich ziehen, werfen und auf Mamas Kopf setzen.
/// Den Takt gibt die Mama vor (<see cref="Frame"/>), damit beide im selben Bild an ihrer Stelle sind. Nur auf diesem Bildschirm, nicht in der Lobby.
/// </summary>
public sealed class BabyPetWindow : PetWindow
{
    private const double Gravity = 3000, WalkSpeed = 110, MaxThrow = 1800;

    private double _x, _lift, _vx, _vy;
    private bool _pressed, _dragging;
    private Point _pressPoint, _grab, _lastMouse;
    private double _throwVx, _throwVy, _lastMove;
    private double _strokeDist, _lastStroke, _happyUntil, _nextFx;
    private double? _dodgeTo; // Platz gemacht: bleibt dort, bis der Zeiger weg ist
    private Point _dodgeFrom;

    /// <summary>Sitzt auf Mamas Kopf (oder auf dem Baby darunter).</summary>
    public bool Riding { get; private set; }

    /// <summary>Losgelassen; die Mama entscheidet, ob es auf ihrem Kopf gelandet ist.</summary>
    public event Action<BabyPetWindow>? Released;
    public event Action<BabyPetWindow>? SentHome;

    /// <summary>Von den Füßen bis zum Scheitel: so hoch sitzt das nächste Baby darüber.</summary>
    public double BodyHeight => CrabHeight - TopRow * PxDip;
    public bool Dragging => _dragging;
    public Point Center => new(_x + CrabWidth / 2, _lift + BodyHeight / 2);

    public BabyPetWindow(string color, int mumScale, MonitorInfo monitor, double centerX, double lift) : base(color, ScaleFor(mumScale))
    {
        Title = "Baby-Krabbe";
        System.Windows.Automation.AutomationProperties.SetName(Crab, "Baby-Krabbe");
        SetHat(Accessories.EggShell);
        SetMonitor(monitor);
        _x = centerX - CrabWidth / 2;
        _lift = lift;
        Hop();

        Crab.MouseLeftButtonDown += (_, e) =>
        {
            _pressed = true;
            _pressPoint = CursorLocal();
            Crab.CaptureMouse();
            e.Handled = true;
        };
        Crab.MouseMove += OnMouseMove;
        Crab.MouseLeftButtonUp += (_, e) =>
        {
            bool wasDragging = _dragging;
            _pressed = false;
            Crab.ReleaseMouseCapture(); // lässt ein gezogenes Baby über LostMouseCapture los
            if (!wasDragging) Pet();
            e.Handled = true;
        };
        Crab.LostMouseCapture += (_, _) => { _pressed = false; if (_dragging) Release(); };
        Crab.ContextMenu = new ContextMenu();
        PixelTheme.Apply(Crab.ContextMenu);
        PixelMenu.Fill(Crab.ContextMenu.Items, new[] { MenuEntry.Item("Ab ins _Nest", () => SentHome?.Invoke(this)) });
        PlaceCrab(_x, _lift);
    }

    private static int ScaleFor(int mumScale) => (mumScale + 1) / 2;

    public void FitTo(int mumScale) => ApplyScale(ScaleFor(mumScale));

    /// <summary>Ein Takt. Was die Mama gerade macht, macht das Baby auf seine Art mit.</summary>
    /// <param name="place">Der wievielte Platz neben der Mama frei ist (0 = direkt neben ihr).</param>
    public void Frame(double now, double dt, double mumX, double mumWidth, double mumLift, bool asleep, bool calm, int place)
    {
        var wa = Area;
        double minX = wa.Left, maxX = Math.Max(minX, wa.Right - CrabWidth);
        var pose = new CrabPose(Bob: calm ? 0 : (int)(now * 2.2 + place * 0.5) % 2);

        bool resting = !_pressed && !Crab.ContextMenu.IsOpen;
        if (DodgeTarget(now, _x, _lift, minX, maxX, resting && (Riding || _lift <= 0)) is double free)
        {
            Riding = false;
            _dodgeTo = free;
            _dodgeFrom = CursorLocal();
            if (calm) _x = free;
        }
        if (_dodgeTo != null && (CursorLocal() - _dodgeFrom).Length > 2 * CrabWidth) _dodgeTo = null;

        if (_dragging) pose = pose with { Arms = Arms.Up, Legs = (int)(now * 14) % 2 + 1 };
        else if (Riding) pose = pose with { Arms = mumLift > 0 ? Arms.Up : Arms.Down, Eyes = Eyes.Happy, Cheeks = true }; // die Stelle setzt Ride
        else if (_lift > 0 || _vy < 0)
        {
            _vy += Gravity * dt;
            _lift -= _vy * dt;
            _x += _vx * dt;
            if ((_x < minX && _vx < 0) || (_x > maxX && _vx > 0)) _vx = -_vx * 0.6;
            if (_lift <= 0)
            {
                _lift = 0;
                if (_vy > 700 && !calm) { _vy *= -0.45; _vx *= 0.6; } // leicht: hüpft öfter nach als die Mama
                else _vx = _vy = 0;
            }
            pose = pose with { Arms = Arms.Up };
        }
        else
        {
            // Bleibt auf der Seite der Mama, auf der es gerade ist; ist dort kein Platz, kommt es auf die andere.
            double mum = mumX + mumWidth / 2, gap = mumWidth / 2 + (place + 0.6) * CrabWidth;
            double left = mum - gap - CrabWidth / 2, right = mum + gap - CrabWidth / 2;
            double goal = _dodgeTo ?? (_x + CrabWidth / 2 < mum ? (left >= minX ? left : right) : (right <= maxX ? right : left));
            double diff = Math.Clamp(goal, minX, maxX) - _x;
            if (now < _happyUntil) pose = pose with { Eyes = Eyes.Happy, Cheeks = true, Arms = (int)(now * 6) % 2 == 0 ? Arms.Up : Arms.Down };
            else if (Math.Abs(diff) > (_dodgeTo != null ? 2 : CrabWidth * 0.5) && !calm && !asleep)
            {
                double speed = Math.Abs(diff) > 250 ? 2.5 * WalkSpeed : WalkSpeed; // abgehängt: rennt
                _x += Math.Sign(diff) * Math.Min(Math.Abs(diff), speed * dt);
                pose = pose with { Legs = (int)(now * 11) % 2 + 1, Look = Math.Sign(diff) };
            }
            else if (asleep) pose = pose with { Eyes = Eyes.Sleep, Cheeks = true, Bob = calm ? 0 : (int)(now * 0.7) % 2 };
            else if (mumLift > 0) pose = pose with { Arms = Arms.Up }; // Mama fliegt!
            else pose = pose with { Look = Math.Sign(mum - _x - CrabWidth / 2) };
        }
        if (now < _happyUntil && now > _nextFx) { SpawnHeart(); _nextFx = now + 0.4; }

        _x = Math.Clamp(_x, minX, maxX);
        _lift = Math.Clamp(_lift, 0, Math.Max(0, wa.Height - CrabHeight));
        ShowPose(pose);
        if (!Riding) PlaceCrab(_x, _lift);
        UpdateEffects(dt);
    }

    /// <summary>Auf Mamas Kopf setzen und dort halten.</summary>
    public void Ride(double centerX, double lift)
    {
        Riding = true;
        _vx = _vy = 0;
        _x = centerX - CrabWidth / 2;
        _lift = lift;
        PlaceCrab(_x, _lift);
    }

    /// <summary>Hüpft irgendwohin, auch von Mamas Kopf herunter.</summary>
    public void Hop()
    {
        Riding = false;
        _vx = (Rnd.Next(2) == 0 ? -1 : 1) * (120 + Rnd.NextDouble() * 160);
        _vy = -500 - Rnd.NextDouble() * 200;
    }

    private void Pet()
    {
        LastPet = Now;
        _happyUntil = Now + 1.6;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragging && !Monitor.Work.Contains(Native.CursorPx())) SetMonitor(Native.MonitorAt(Native.CursorPx()));
        var pos = CursorLocal();
        double now = Now;
        if (_pressed)
        {
            var wa = Area;
            if (!_dragging && (pos - _pressPoint).Length > 5)
            {
                _dragging = true;
                Riding = false;
                _grab = new Point(pos.X - _x, pos.Y - (wa.Bottom - _lift - CrabHeight));
                _throwVx = _throwVy = 0;
            }
            if (_dragging)
            {
                _x = Math.Clamp(pos.X - _grab.X, wa.Left, Math.Max(wa.Left, wa.Right - CrabWidth));
                _lift = Math.Clamp(wa.Bottom - (pos.Y - _grab.Y + CrabHeight), 0, Math.Max(0, wa.Height - CrabHeight));
                double step = now - _lastMove;
                if (step is > 0.001 and < 0.1)
                {
                    _throwVx = 0.5 * _throwVx + 0.5 * (pos.X - _lastMouse.X) / step;
                    _throwVy = 0.5 * _throwVy + 0.5 * (pos.Y - _lastMouse.Y) / step;
                }
                _lastMove = now;
                PlaceCrab(_x, _lift);
            }
        }
        else
        {
            _strokeDist = now - _lastStroke > 0.6 ? 0 : _strokeDist + (pos - _lastMouse).Length;
            _lastStroke = now;
            if (_strokeDist > 60) { _strokeDist = 0; Pet(); }
        }
        _lastMouse = pos;
    }

    private void Release()
    {
        _dragging = false;
        bool thrown = Now - _lastMove < 0.08;
        _vx = thrown ? Math.Clamp(_throwVx, -MaxThrow, MaxThrow) : 0;
        _vy = thrown ? Math.Clamp(_throwVy, -MaxThrow, MaxThrow) : 0;
        Released?.Invoke(this);
    }
}
