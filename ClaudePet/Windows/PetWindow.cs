using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ClaudePet.Interop;
using ClaudePet.Sprites;

namespace ClaudePet.Windows;

/// <summary>
/// Transparentes, randloses Fenster mit einer Krabbe, Sprechblase und Partikeln (Herzchen, Zzz).
/// Basis für die eigene Krabbe und die Gast-Krabben aus der Lobby.
/// </summary>
public class PetWindow : Window
{
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    protected static double Now => Clock.Elapsed.TotalSeconds;

    private static BitmapSource? _heartBmp, _zBmp;

    protected readonly Canvas Root = new();
    protected readonly Image Crab = new();
    private const double TailUnit = 3; // Wunschgröße eines Schwanz-Pixels in DIP; real: ganze Bildschirm-Pixel (siehe ApplyScale)
    private readonly Image _tail;

    // Schwanz der Sprechblase: K = Tinte, C = Creme (ersetzt die Randlinie darüber), Spitze nach unten.
    private static readonly BitmapSource BubbleTail = MakeTail();

    private static BitmapSource MakeTail()
    {
        string[] rows = { "KCCCCK", ".KCCK.", "..KK.." };
        var g = new char[6, 3];
        for (int y = 0; y < 3; y++)
            for (int x = 0; x < 6; x++)
                g[x, y] = rows[y][x];
        var bmp = SpriteRenderer.Create(g, new Dictionary<char, Color> { ['K'] = Palette.Ink, ['C'] = Palette.Cream });
        bmp.Freeze();
        return bmp;
    }

    /// <summary>Wichtigkeit einer Sprechblase: Niedrigeres überschreibt nie Höheres, solange es zu sehen ist.</summary>
    public enum BubbleLevel { Ambient, Normal, Important, Choice }

    private readonly StackPanel _bubble;
    private readonly TextBlock _bubbleText;
    private readonly WrapPanel _choiceRow;
    private BubbleLevel _bubbleLevel;
    private Action<bool?>? _choice; // null = Frage geschlossen, ohne dass jemand geantwortet hat
    private bool _themed;
    private double _bubbleUntil;
    private readonly List<Particle> _particles = new();
    protected readonly Random Rnd = new();

    private readonly WriteableBitmap _bmp;
    private Dictionary<char, Color> _palette;
    private CrabPose? _lastPose;
    private double _crabOffsetX;   // die Krabbe steht mittig im Fenster ...
    private double _crabInWin;     // ... bis sie am Bildschirmrand steht: dann bleibt das Fenster im Bild und sie rückt darin zur Seite
    private double _lastLeft = double.NaN, _lastTop = double.NaN, _lastMove = -1;

    /// <summary>
    /// Ein gemeinsamer Takt für alle Krabben, 30-mal je Sekunde. Vorher hing jede an <c>CompositionTarget.Rendering</c>: das weckt WPF bei
    /// jedem Bild des Monitors (bis 144 Hz), und jedes Verschieben eines durchsichtigen Fensters malt es ganz neu. Für Pixel-Krabben reichen 30;
    /// Ziehen folgt der Maus direkt (siehe <see cref="PlaceCrab"/> in den Maus-Handlern), nicht dem Takt.
    /// </summary>
    private static readonly System.Windows.Threading.DispatcherTimer Ticker = new() { Interval = TimeSpan.FromMilliseconds(30) };

    /// <summary>Meldet sich am gemeinsamen Takt an, bis das Fenster zu ist.</summary>
    protected void OnTick(Action frame)
    {
        EventHandler h = (_, _) => frame();
        Ticker.Tick += h;
        Ticker.Start();
        Closed += (_, _) => Ticker.Tick -= h;
    }

    public int PixelScale { get; private set; }

    /// <summary>
    /// Ein Sprite-Pixel in DIP: immer eine ganze Zahl echter Bildschirm-Pixel (bei 150 % statt 7,5 also 8),
    /// sonst werden die Pixel der Krabbe abwechselnd breit und schmal oder weich gezeichnet.
    /// </summary>
    public double PxDip { get; private set; }
    public double CrabWidth => CrabSprites.W * PxDip;
    public double CrabHeight => CrabSprites.H * PxDip;

    /// <summary>Mitte der Krabbe im Fenster (DIP): Blase, Zipfel und Namensschild zeigen darauf, auch wenn sie am Rand nicht mehr mittig steht.</summary>
    protected double CrabCenterInWindow => _crabInWin + CrabWidth / 2;

    /// <summary>Skalierung des Fensters (DIP zu Bildschirm-Pixel) auf dem Monitor, auf dem es gerade liegt.</summary>
    protected double Dpi => VisualTreeHelper.GetDpi(this).DpiScaleX;

    /// <summary>Auf ganze Bildschirm-Pixel aufrunden, in DIP.</summary>
    protected double Snap(double dip) => Math.Ceiling(dip * Dpi - 1e-6) / Dpi;
    public string ColorKey { get; private set; }

    public PetWindow(string colorKey, int scale)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent; // Alpha 0 => Klicks gehen durch
        Topmost = true;
        UseLayoutRounding = true; // Bild und Text landen auf ganzen Bildschirm-Pixeln
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Content = Root;

        RenderOptions.SetBitmapScalingMode(Crab, BitmapScalingMode.NearestNeighbor);
        Crab.Stretch = Stretch.Fill;
        Crab.Cursor = System.Windows.Input.Cursors.Hand;

        // Sprechblase im Pixelstil wie Lobby und Hilfe: eckig, 2 px Tintenrand, Pixel-Schwanz zur Krabbe.
        _bubbleText = new TextBlock
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontWeight = FontWeights.SemiBold,
            FontSize = PixelType.Body, // wie der Fließtext der Fenster; die Blase ist das, was zuerst gelesen wird
            Foreground = Palette.InkBrush,
            TextWrapping = TextWrapping.Wrap, // lange Meldungen umbrechen statt abschneiden
        };
        _choiceRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
        var tail = _tail = new Image
        {
            Source = BubbleTail,
            Stretch = Stretch.Fill,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, -6, 4, 0), // die erste Reihe überdeckt den unteren Rand (2 px, über dem 4-px-Schatten): die Blase "öffnet" sich zur Krabbe; rechts 4 px, damit der Schwanz unter der Tafel sitzt, nicht unter dem Schatten
            IsHitTestVisible = false,
        };
        RenderOptions.SetBitmapScalingMode(tail, BitmapScalingMode.NearestNeighbor);
        var box = PixelPanel(new StackPanel { Children = { _bubbleText, _choiceRow } }, new Thickness(8, 4, 8, 5));
        _bubble = new StackPanel
        {
            Children = { box, tail },
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
        };

        // Für Screenreader: die Krabbe hat einen Namen, Blasen sind eine Live-Region (siehe ShowBubble).
        AutomationProperties.SetName(Crab, "Claude-Krabbe");
        AutomationProperties.SetHelpText(Crab, "Rechtsklick öffnet das Menü. Ohne Maus: Symbol im Infobereich der Taskleiste (Windows-Taste + B), dort ist dasselbe Menü.");
        AutomationProperties.SetLiveSetting(_bubbleText, AutomationLiveSetting.Polite);

        Root.Children.Add(Crab);
        Root.Children.Add(_bubble);
        Panel.SetZIndex(_bubble, 10); // Herzchen und Zzz kommen später dazu und lägen sonst über Text und Knöpfen

        ColorKey = colorKey;
        _palette = PetColors.Palette(colorKey);
        _bmp = SpriteRenderer.Create(CrabSprites.Compose(new CrabPose()), _palette);
        Crab.Source = _bmp;

        ApplyScale(scale);
        SourceInitialized += (_, _) => Native.MakeToolWindow(this);
    }

    private string? _hat;

    public void SetHat(string? hat)
    {
        if (hat == _hat) return;
        _hat = hat;
        _lastPose = null; // neu zeichnen
        LayoutOverlays(); // die Blase sitzt über dem Hut
    }

    public void SetColor(string colorKey)
    {
        ColorKey = colorKey;
        _palette = PetColors.Palette(colorKey);
        _lastPose = null; // neu zeichnen
    }

    /// <summary>Platz oberhalb der Krabbe für Sprechblase, Namensschild und Partikel.</summary>
    /// <remarks>Reicht für die längste Fehlermeldung samt Knöpfen und Hinweiszeile, auch über einem Hut; das Fenster ist oben durchsichtig, Klicks gehen durch.</remarks>
    protected virtual double TopSpace => 12 * PxDip + PixelType.Scaled(150);

    public virtual void ApplyScale(int scale)
    {
        PixelScale = scale;
        double dpi = Dpi;
        PxDip = Math.Max(1, Math.Round(scale * dpi, MidpointRounding.AwayFromZero)) / dpi;
        double tailPx = Math.Max(1, Math.Round(TailUnit * dpi, MidpointRounding.AwayFromZero)) / dpi;
        _tail.Width = 6 * tailPx;
        _tail.Height = 3 * tailPx;
        Crab.Width = CrabWidth;
        Crab.Height = CrabHeight;
        Width = Snap(Math.Max(CrabWidth + 12 * PxDip, PixelType.Scaled(240))); // breit genug für ca. 28 Zeichen je Zeile; das Fenster ist oben durchsichtig
        _bubble.MaxWidth = Width - 8;
        Height = Snap(CrabHeight + TopSpace);
        _crabOffsetX = _crabInWin = Math.Floor((Width - CrabWidth) / 2 * dpi) / dpi;
        Canvas.SetLeft(Crab, _crabInWin);
        Canvas.SetTop(Crab, Height - CrabHeight);
        _lastLeft = _lastTop = double.NaN;
        _lastPose = null; // Drehen und Aufpumpen rechnen mit der neuen Pixelgröße
        LayoutOverlays();
    }

    private MonitorInfo _mon = Native.Primary();
    private bool _sizeDirty;

    /// <summary>Der Monitor, auf dem die Krabbe wohnt.</summary>
    public MonitorInfo Monitor => _mon;

    /// <summary>Der Monitor hat sich geändert (hingezogen, abgesteckt, Auflösung oder Skalierung umgestellt).</summary>
    public event Action? MonitorChanged;

    /// <summary>
    /// Der Bereich, in dem die Krabbe lebt: der Arbeitsbereich ihres Monitors in DIP, mit (0, 0) links oben.
    /// Alle Koordinaten der Krabbe sind relativ dazu; jeder Monitor hat seine eigene Skalierung, eine gemeinsame DIP-Fläche gibt es nicht.
    /// </summary>
    protected Rect Area => new(0, 0, _mon.Work.Width / _mon.Scale, _mon.Work.Height / _mon.Scale);

    public void SetMonitor(MonitorInfo m)
    {
        if (m == _mon) return;
        _mon = m;
        _lastLeft = _lastTop = double.NaN;
        MonitorChanged?.Invoke();
    }

    /// <summary>Welcher Monitor liegt unter diesem Punkt (DIP, relativ zum aktuellen Arbeitsbereich)? Der Monitor wird dann der der Krabbe.</summary>
    protected void FollowMonitorAt(Point local) =>
        SetMonitor(Native.MonitorAt(new System.Drawing.Point(
            _mon.Work.Left + (int)Math.Round(local.X * _mon.Scale), _mon.Work.Top + (int)Math.Round(local.Y * _mon.Scale))));

    /// <summary>Mausposition in DIP, relativ zum Arbeitsbereich des aktuellen Monitors.</summary>
    protected Point CursorLocal()
    {
        var p = Native.CursorPx();
        return new Point((p.X - _mon.Work.Left) / _mon.Scale, (p.Y - _mon.Work.Top) / _mon.Scale);
    }

    protected virtual double DodgeAfter => 1.5; // so lange ruht der Zeiger auf ihr, bevor sie Platz macht: genug Zeit, um nach dem Hinfahren rechts zu klicken
    private Point _restPos;
    private double _restSince = Now;
    /// <summary>Zuletzt gestreichelt: Wer gerade streichelt, will nicht, dass sie wegläuft.</summary>
    protected double LastPet = -10;

    /// <summary>
    /// Krabben sind immer im Vordergrund und fangen Klicks ab. Ruht der Zeiger 1,5 s auf dem sichtbaren Körper, ohne zu streicheln,
    /// will jemand an die Stelle darunter: Liefert dann das Ziel-X knapp neben dem Zeiger, sonst null. Muss jedes Bild laufen, damit die Ruhezeit stimmt.
    /// </summary>
    protected double? DodgeTarget(double now, double x, double lift, double minX, double maxX, bool allowed)
    {
        var p = CursorLocal();
        if ((p - _restPos).Length > 4) { _restPos = p; _restSince = now; return null; }
        if (!allowed) { _restSince = now; return null; } // offenes Menü: die Ruhezeit beginnt erst danach, sonst springt sie beim Schließen sofort weg
        if (now - _restSince < DodgeAfter || now - LastPet < 3 || BubbleHoldsPet) return null;
        double bottom = Area.Bottom - lift, top = bottom - CrabHeight + BodyTopRow * PxDip;
        if (p.X < x || p.X > x + CrabWidth || p.Y < top || p.Y > bottom) return null;

        _restSince = double.MaxValue; // einmal je Ruhepause; bewegt sich der Zeiger, beginnt sie neu
        const double Gap = 24;
        double right = p.X + Gap, left = p.X - Gap - CrabWidth;
        // Weg von der Seite, auf der der Zeiger steht; ist dort der Bildschirmrand, auf die andere Seite.
        bool goRight = p.X < x + CrabWidth / 2 ? right <= maxX : left < minX;
        return Math.Clamp(goRight ? right : left, minX, maxX);
    }

    /// <summary>Die Skalierung des Fensters hat sich geändert (auf einen anderen Monitor gewandert): Krabbe in ganzen Pixeln neu aufbauen.</summary>
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        // Mitten im Ereignis liest WPF Width/Height noch mit der alten Skalierung und setzt danach die Größe, die Windows vorschlägt:
        // erst danach in ganzen Pixeln neu aufbauen.
        Dispatcher.BeginInvoke(() =>
        {
            ApplyScale(PixelScale);
            _sizeDirty = true;
        }, System.Windows.Threading.DispatcherPriority.Render);
    }

    /// <summary>Y-Koordinate (im Fenster), an der die Unterkante der Sprechblase sitzt.</summary>
    /// <remarks>
    /// Das Sprite hat oben leere Reihen für die hochgereckten Scheren (Körper ab Reihe 5, Scheren ab Reihe 2). Der Zipfel zeigt darum
    /// knapp über den Körper; tiefer nur so weit, dass der Kasten selbst über erhobenen Scheren bleibt.
    /// </remarks>
    protected virtual double BubbleBottom => Height - CrabHeight + Math.Min(TopRow * PxDip, 2 * PxDip + _tail.Height) - 2;

    /// <summary>Erste Reihe der Körperkontur im Sprite (ohne Wippen): bis dahin ist es über der Krabbe leer, außer bei erhobenen Scheren.</summary>
    protected const int BodyTopRow = 5;

    /// <summary>Wie <see cref="BodyTopRow"/>, aber mit dem, was auf dem Kopf sitzt.</summary>
    protected int TopRow => BodyTopRow + Math.Min(0, Accessories.Find(_hat) is { Spot: Spot.Hat or Spot.Top } a ? a.Y : 0);

    protected virtual void LayoutOverlays()
    {
        _bubble.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = _bubble.DesiredSize;
        // Über der Krabbe, aber immer ganz im Fenster (und das liegt ganz im Bild): am Rand rückt die Blase zur Seite, nur der Zipfel bleibt bei der Krabbe.
        double left = Math.Clamp(CrabCenterInWindow - size.Width / 2, 0, Math.Max(0, Width - size.Width));
        Canvas.SetLeft(_bubble, left);
        Canvas.SetTop(_bubble, BubbleBottom - size.Height);

        // Die Tafel ist 4 px schmaler als die Blase (Schatten): der Zipfel sitzt unter ihr, mit Abstand zu den Ecken.
        double tailW = _tail.Width, inset = tailW / 2 + 6;
        double centre = Math.Clamp(CrabCenterInWindow - left - 2, inset, Math.Max(inset, size.Width - 4 - inset)); // -2: Mitte der Tafel statt der Blase samt Schatten
        _tail.HorizontalAlignment = HorizontalAlignment.Left;
        _tail.Margin = new Thickness(Math.Round((centre - tailW / 2) * Dpi) / Dpi, -6, 0, 0);
    }

    public void ShowPose(CrabPose p)
    {
        if (_lastPose == p) return;
        _lastPose = p;
        SpriteRenderer.RenderInto(_bmp, CrabSprites.Compose(p, _hat), _palette);
        Crab.RenderTransform = TransformOf(p);
    }

    /// <summary>Vierteldrehung und Aufpumpen, beides in ganzen Bildschirm-Pixeln: sonst werden die Pixel der Krabbe weich oder ungleich breit.</summary>
    private Transform TransformOf(CrabPose p)
    {
        if (p.Turn == 0 && p.Puff == 0) return Transform.Identity;
        var m = Matrix.Identity;
        double pxDevice = Math.Round(PxDip * Dpi), puff = Math.Round(pxDevice * (1 + 0.13 * p.Puff)) / pxDevice;
        m.ScaleAt(puff, puff, CrabWidth / 2, CrabHeight); // wächst nach oben, die Füße bleiben am Boden
        m.RotateAt(90 * p.Turn, CrabWidth / 2, CrabHeight / 2);
        // Quer ist sie höher als breit: hochrücken, damit unten nichts abgeschnitten wird, und mit den Füßen an die Wand.
        double gap = (CrabWidth - CrabHeight) / 2;
        if (p.Turn % 2 == 1) m.Translate(p.Turn == 1 ? -gap : gap, -gap);
        return new MatrixTransform(m);
    }

    /// <summary>Setzt das Fenster so, dass die Krabbe bei crabLeft steht, um lift DIP über dem Boden (beides relativ zum Monitor).</summary>
    public void PlaceCrab(double crabLeft, double lift)
    {
        var wa = Area;
        // Alles in ganzen Bildschirm-Pixeln. Das Fenster ist breiter als die Krabbe (Platz für Blase und Schild) und ragt sonst über den
        // Rand: dort ginge ein Teil der Blase verloren, bei Fragen auch ein Knopf. Darum bleibt es im Arbeitsbereich, und die Krabbe rückt darin.
        int cx = _mon.Work.Left + (int)Math.Round(crabLeft * _mon.Scale);
        int offPx = (int)Math.Round(_crabOffsetX * Dpi), widthPx = (int)Math.Round(Width * Dpi);
        int x = Math.Clamp(cx - offPx, _mon.Work.Left, Math.Max(_mon.Work.Left, _mon.Work.Right - widthPx));
        int y = _mon.Work.Top + (int)Math.Round((wa.Bottom - Height - lift) * _mon.Scale);
        double inWin = (cx - x) / Dpi;
        if (Math.Abs(inWin - _crabInWin) > 0.01)
        {
            _crabInWin = inWin;
            Canvas.SetLeft(Crab, inWin);
            LayoutOverlays();
        }
        if (x == _lastLeft && y == _lastTop && !_sizeDirty) return;
        // Jedes Verschieben malt das durchsichtige Fenster ganz neu: beim Ziehen höchstens 125-mal je Sekunde (eine Maus meldet bis zu 1000-mal).
        // Was hier ausfällt, setzt der nächste Takt nach.
        double now = Now;
        if (!_sizeDirty && now - _lastMove < 0.008) return;
        _lastMove = now;
        // In echten Pixeln setzen: Left/Top rechnen mit der Skalierung des alten Monitors und landen beim Wechsel daneben.
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle();
        if (_sizeDirty)
        {
            // Beim Monitorwechsel legt Windows das Fenster auf die alte Größe mal Skalierung: auf unsere ganze-Pixel-Größe zurücksetzen.
            Native.MoveAndResize(hwnd, x, y, (int)Math.Round(Width * Dpi), (int)Math.Round(Height * Dpi));
            _sizeDirty = false;
        }
        else Native.MoveTo(hwnd, x, y);
        _lastLeft = x;
        _lastTop = y;
    }

    /// <summary>Zuletzt gezeigte Blase (ohne den Tipp-Zähler), zum Nachlesen.</summary>
    public string? LastBubble { get; private set; }

    /// <summary>Gerade ist eine Blase zu sehen.</summary>
    public bool BubbleBusy => _bubble.Visibility == Visibility.Visible && Now < _bubbleUntil;

    /// <summary>
    /// Eine Frage oder Meldung, die jemand lesen oder beantworten soll, ist zu sehen: die Krabbe bleibt dann stehen,
    /// sonst wandern Text und Knöpfe unter der Maus weg. Der Tipp-Zähler und kurze Rückmeldungen zählen nicht.
    /// </summary>
    protected bool BubbleHoldsPet => BubbleBusy && _bubbleLevel >= BubbleLevel.Important;

    /// <summary>Eine Frage wartet auf Antwort: bis dahin verschluckt sie jede andere Blase.</summary>
    protected bool Asking => _choice != null;

    /// <summary>
    /// Zeigt eine Sprechblase. Eine niedrigere Stufe verdrängt keine höhere, die noch zu sehen ist
    /// (der Tipp-Zähler überschreibt also weder Rundgang noch Fehler). Längere Texte bleiben länger stehen.
    /// </summary>
    /// <param name="spoken">Was ein Screenreader statt des sichtbaren Textes sagt (z. B. mit einem Weg ohne Maus).</param>
    public void ShowBubble(string text, double seconds, BubbleLevel level = BubbleLevel.Normal, string? spoken = null)
    {
        if (BubbleBusy && level < _bubbleLevel) return;
        if (_choice != null) ResolveChoice();
        _choiceRow.Visibility = Visibility.Collapsed;
        _bubble.IsHitTestVisible = false;
        _bubbleLevel = level;
        _bubbleText.Text = text;
        if (spoken != null) AutomationProperties.SetName(_bubbleText, text + " " + spoken);
        else _bubbleText.ClearValue(AutomationProperties.NameProperty);
        // Eine Frage gehört nicht ins Nachlesen: ohne ihre Knöpfe wäre sie nur ein Satz, auf den man nicht antworten kann.
        if (level is BubbleLevel.Normal or BubbleLevel.Important) LastBubble = text;
        _bubble.Visibility = Visibility.Visible;
        _bubble.Opacity = 1;
        _bubbleUntil = Now + Math.Max(seconds, 1.6 + text.Length * 0.055);
        _bubbleLeftAtHide = 0; // eine neue Blase hat ihre eigene Zeit
        _bubble.UpdateLayout(); // sonst misst LayoutOverlays eine veraltete Größe aus dem Zwischenspeicher
        LayoutOverlays();
        // Der Tipp-Zähler wäre ein Dauerfeuer von Ansagen; alles andere soll ein Screenreader sagen.
        if (level != BubbleLevel.Ambient && AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
            UIElementAutomationPeer.CreatePeerForElement(_bubbleText)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    /// <summary>
    /// Tafel wie das Rechtsklick-Menü (siehe "PixelPanel" in <see cref="PixelTheme"/>): 2 px Tintenrand, Ecken um ein Raster-Pixel gestuft,
    /// darunter ein harter, 4 px versetzter Schatten ohne Unschärfe. Rechts und unten bleiben deshalb 4 px für den Schatten.
    /// </summary>
    private static Grid PixelPanel(UIElement content, Thickness padding)
    {
        Rectangle Bar(Thickness m) => new() { Fill = Palette.InkBrush, Margin = m };
        Rectangle Dot(HorizontalAlignment h, VerticalAlignment v) =>
            new() { Fill = Palette.InkBrush, Width = 2, Height = 2, Margin = new Thickness(2), HorizontalAlignment = h, VerticalAlignment = v };
        var face = new Grid { Margin = new Thickness(0, 0, 4, 4) };
        face.Children.Add(Bar(new Thickness(2, 0, 2, 0)));
        face.Children.Add(Bar(new Thickness(0, 2, 0, 2)));
        face.Children.Add(new Rectangle { Fill = Palette.CreamBrush, Margin = new Thickness(2) });
        face.Children.Add(Dot(HorizontalAlignment.Left, VerticalAlignment.Top));
        face.Children.Add(Dot(HorizontalAlignment.Right, VerticalAlignment.Top));
        face.Children.Add(Dot(HorizontalAlignment.Left, VerticalAlignment.Bottom));
        face.Children.Add(Dot(HorizontalAlignment.Right, VerticalAlignment.Bottom));
        face.Children.Add(new Border { Margin = new Thickness(2), Padding = padding, Child = content });
        var shadow = new Grid { Margin = new Thickness(4, 4, 0, 0), Opacity = 0.3 };
        shadow.Children.Add(Bar(new Thickness(2, 0, 2, 0)));
        shadow.Children.Add(Bar(new Thickness(0, 2, 0, 2)));
        return new Grid { Children = { shadow, face } };
    }

    /// <summary>Eine Frage mit zwei Knöpfen in der Blase. Ohne Antwort nach 45 s zählt das als Nein.</summary>
    public void ShowChoice(string text, string yes, string no, Action<bool?> answer, string? spoken = null)
    {
        EnsureTheme();
        ShowBubble(text, 45, BubbleLevel.Choice, spoken);
        _choice = answer;
        _bubbleUntil = Now + 45;
        _bubbleLeftAtHide = 0;
        _choiceRow.Children.Clear();
        _choiceRow.Children.Add(ChoiceButton(yes, true));
        _choiceRow.Children.Add(ChoiceButton(no, false));
        // Wer die Blase nicht anklicken kann, sieht auch, wo es weitergeht (Screenreader bekommen mit "spoken" den ganzen Weg).
        if (spoken != null)
            _choiceRow.Children.Add(new TextBlock
            {
                Text = "Ohne Maus: Windows-Taste + B", FontSize = PixelType.Scaled(11), Foreground = Palette.HintBrush,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 0, 0),
            });
        _choiceRow.Visibility = Visibility.Visible;
        _bubble.IsHitTestVisible = true;
        _bubble.UpdateLayout();
        LayoutOverlays();
    }

    /// <summary>Eine Frage mit den Farbfeldern in der Blase. Die Antwort ist der Farbschlüssel, null ohne Wahl (Zeit um, verdrängt).</summary>
    public void ShowColorChoice(string text, string current, Action<string?> answer, string? spoken = null)
    {
        EnsureTheme();
        ShowBubble(text, 45, BubbleLevel.Choice, spoken);
        _choice = r => { if (r == null) answer(null); }; // Zeit um oder verdrängt; ein Klick räumt _choice selbst ab
        _bubbleUntil = Now + 45;
        _bubbleLeftAtHide = 0;
        _choiceRow.Children.Clear();
        var style = (Style)FindResource("Swatch");
        var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5 }; // 5 × 2 bei zehn Farben
        foreach (var c in PetColors.All)
        {
            var key = c.Key;
            var b = new RadioButton { GroupName = "crab-color", Style = style, Background = new SolidColorBrush(c.Main), IsChecked = key == current, ToolTip = c.Label };
            System.Windows.Automation.AutomationProperties.SetName(b, "Farbe " + c.Label);
            b.Click += (_, _) =>
            {
                _choice = null; // sonst würde HideBubble() die Frage als unbeantwortet melden
                HideBubble();
                answer(key);
            };
            grid.Children.Add(b);
        }
        _choiceRow.Children.Add(grid);
        _choiceRow.Visibility = Visibility.Visible;
        _bubble.IsHitTestVisible = true;
        _bubble.UpdateLayout();
        LayoutOverlays();
    }

    /// <summary>Knöpfe in diesem Fenster (Antwort in der Blase, Wegweiser) bekommen die eckige Vorlage; einmal reicht.</summary>
    protected void EnsureTheme()
    {
        if (_themed) return;
        PixelTheme.Apply(this);
        _themed = true;
    }

    private Button ChoiceButton(string label, bool value)
    {
        var b = new Button
        {
            Content = label,
            Padding = new Thickness(12, 4, 12, 4),
            MinHeight = PixelType.Scaled(32), MinWidth = PixelType.Scaled(64), // ein Ziel, das man auch mit der Maus in Eile trifft
            FontSize = PixelType.Body,
            Margin = new Thickness(0, 0, 8, 2),
        };
        // Beide Antworten gleich gewichtet: eine Zustimmung (z. B. zum Tastatur-Hook) soll eine echte Wahl sein, kein hervorgehobenes Ja.
        b.Click += (_, _) =>
        {
            var answer = _choice;
            _choice = null; // sonst würde HideBubble() die Frage als "Nein" beantworten
            HideBubble();
            answer?.Invoke(value);
        };
        return b;
    }

    /// <summary>Die Frage geht zu, ohne dass jemand einen Knopf gedrückt hat (Zeit um, von einer anderen Blase verdrängt): Antwort ist null, kein "Nein".</summary>
    private void ResolveChoice()
    {
        var c = _choice;
        _choice = null;
        c?.Invoke(null);
    }

    /// <summary>Schließt eine offene Frage, weil sie anderswo beantwortet wurde (Menü): ohne sie als unbeantwortet zu melden.</summary>
    /// <param name="only">Nur schließen, wenn gerade genau diese Frage offen ist.</param>
    public void DismissChoice(Action<bool?>? only = null)
    {
        if (_choice == null || (only != null && _choice != only)) return;
        _choice = null;
        HideBubble();
    }

    private double _bubbleLeftAtHide;

    /// <summary>Merkt sich, wie lange die Blase noch stünde, wenn die Krabbe sich versteckt: ungesehen läuft nichts ab.</summary>
    public void PauseBubble() => _bubbleLeftAtHide = _bubble.Visibility == Visibility.Visible ? Math.Max(0, _bubbleUntil - Now) : 0;

    /// <summary>Gibt der Blase nach dem Verstecken die Restzeit von vorher; eine, die erst während des Versteckens entstand, behält ihre eigene.</summary>
    public void ResumeBubble()
    {
        if (_bubbleLeftAtHide > 0 && _bubble.Visibility == Visibility.Visible) _bubbleUntil = Now + _bubbleLeftAtHide;
        _bubbleLeftAtHide = 0;
    }

    /// <summary>Blendet nur den Tipp-Zähler aus, keine Meldung, die jemand lesen soll.</summary>
    public void HideAmbientBubble()
    {
        if (_bubbleLevel == BubbleLevel.Ambient) HideBubble();
    }

    /// <summary>Blendet die Blase aus, außer sie stellt gerade eine Frage: ein Menü darf kein "Nein" daraus machen.</summary>
    public void HideBubbleUnlessAsking()
    {
        if (_choice == null) HideBubble();
    }

    public void HideBubble()
    {
        _bubble.Visibility = Visibility.Collapsed;
        _bubble.IsHitTestVisible = false;
        if (_choice != null) ResolveChoice();
    }

    /// <summary>Emotes zum Anklicken: Schlüssel wie in <see cref="Protocol.Emotes"/>, Beschriftung für Knöpfe und Menü.</summary>
    public static readonly (string Key, string Label)[] EmoteLabels =
        { ("herz", "Herz"), ("lachen", "Lachen"), ("wut", "Wütend"), ("winken", "Winken"), ("baeh", "Bäh"), ("gaehnen", "Gähnen") };

    /// <summary>Spielt ein Emote: Blase und/oder Partikel. Unbekannte Schlüssel (neuere App) zeigen nichts.</summary>
    public void PlayEmote(string key)
    {
        switch (key)
        {
            case "herz": for (int i = 0; i < 5; i++) SpawnHeart(); break;
            case "lachen": ShowBubble("Hahaha!", 2.5); break;
            case "wut": ShowBubble("Grrrr!", 2.5); break;
            case "winken": ShowBubble("Huhu!", 2.5); break;
            case "baeh": ShowBubble("Bääääh! :P", 2.5); break;
            case "gaehnen": ShowBubble("Gääähn … langweilig.", 3); SpawnZ(); break;
        }
    }

    public void SpawnHeart() => Spawn(_heartBmp ??= Freeze(CrabSprites.Heart), Drift, -45, 1.3);
    public void SpawnZ() => Spawn(_zBmp ??= Freeze(CrabSprites.Zzz), Drift, -22, 2.2);

    private double Drift => (Rnd.NextDouble() - 0.5) * 30;

    /// <summary>Sprudelt aus der Krabbe hoch und fällt wieder: Splitter, Sterne, Tascheninhalt.</summary>
    protected void Burst(char[,] sprite, int count)
    {
        var bmp = Freeze(sprite, ColorKey);
        for (int i = 0; i < count; i++) Spawn(bmp, (Rnd.NextDouble() - 0.5) * 260, -120 - Rnd.NextDouble() * 140, 1.1, gravity: 500);
    }

    private static BitmapSource Freeze(char[,] grid, string color = "orange")
    {
        var bmp = SpriteRenderer.Create(grid, PetColors.Palette(color));
        bmp.Freeze();
        return bmp;
    }

    private void Spawn(BitmapSource src, double vx, double vy, double life, double gravity = 0)
    {
        double px = Math.Max(2, Math.Round(PixelScale * 0.7 * Dpi, MidpointRounding.AwayFromZero)) / Dpi;
        var img = new Image
        {
            Source = src,
            Width = src.PixelWidth * px,
            Height = src.PixelHeight * px,
            IsHitTestVisible = false,
        };
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        var p = new Particle
        {
            Img = img,
            X = CrabCenterInWindow - img.Width / 2 + (Rnd.NextDouble() - 0.5) * CrabWidth * 0.6,
            Y = Height - CrabHeight + 3 * PxDip - img.Height,
            Vx = vx,
            Vy = vy,
            Gravity = gravity,
            Life = life,
            MaxLife = life,
            Px = px,
        };
        _particles.Add(p);
        Root.Children.Add(img);
        Move(p);
    }

    /// <summary>Partikel bewegen und Sprechblase ausblenden – einmal pro Frame aufrufen.</summary>
    protected void UpdateEffects(double dt)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= dt;
            if (p.Life <= 0)
            {
                Root.Children.Remove(p.Img);
                _particles.RemoveAt(i);
                continue;
            }
            p.Vy += p.Gravity * dt;
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            // In ganzen Partikel-Pixeln und vier Stufen: jede Änderung malt das ganze durchsichtige Fenster neu, so nur ein paar Mal je Sekunde.
            p.Img.Opacity = Math.Ceiling(Math.Min(1, p.Life / p.MaxLife * 1.5) * 4) / 4;
            Move(p);
        }

        if (_bubble.Visibility == Visibility.Visible && IsVisible) // versteckt läuft keine Blase ab (siehe PauseBubble)
        {
            double left = _bubbleUntil - Now;
            if (left <= 0) HideBubble();
            else _bubble.Opacity = Math.Min(1, left / 0.4);
        }
    }

    private static void Move(Particle p)
    {
        Canvas.SetLeft(p.Img, Math.Round(p.X / p.Px) * p.Px);
        Canvas.SetTop(p.Img, Math.Round(p.Y / p.Px) * p.Px);
    }

    private sealed class Particle
    {
        public Image Img = null!;
        public double X, Y, Vx, Vy, Gravity, Life, MaxLife, Px;
    }
}
