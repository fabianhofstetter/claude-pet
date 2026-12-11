using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ClaudePet.Sprites;
using ClaudePet.Windows;

namespace ClaudePet;

/// <summary>
/// Symbol im Infobereich der Taskleiste. Die Krabbe selbst ist ein Fenster ohne Fokus und Taskleisten-Eintrag,
/// ohne das Symbol gäbe es für Tastatur- und Screenreader-Nutzer keinen Weg zu den Einstellungen.
/// Das Menü ist dasselbe wie beim Rechtsklick auf die Krabbe (siehe <see cref="MenuEntry"/>) und wird bei jedem Öffnen neu gebaut.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    // WinForms zählt in Bildschirm-Pixeln, WPF in DIP: ohne den Faktor wären Titel und Häkchen bei 150 % kleiner als im Rechtsklick-Menü.
    private static double Dpi => SystemInformation.SmallIconSize.Width / 16.0;
    private static float TextPt => 10.5f * (float)PixelType.Factor;
    private readonly NotifyIcon _icon;

    public TrayIcon(Func<IReadOnlyList<MenuEntry>> buildMenu, Action onActivate)
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new PixelMenuRenderer(),
            BackColor = PixelMenuRenderer.Cream,
            ForeColor = PixelMenuRenderer.Ink,
            Font = new Font("Segoe UI", TextPt), // 10,5 pt = 14 px, wächst mit der Windows-Textgröße
            ShowCheckMargin = true,
            ShowImageMargin = false,
        };
        menu.Opening += (_, e) =>
        {
            // Über eine Kopie: Dispose nimmt den Eintrag selbst aus der Liste. Das Überschriften-Bild lässt es stehen.
            foreach (var old in menu.Items.Cast<ToolStripItem>().ToArray()) { old.Image?.Dispose(); old.Dispose(); }
            menu.Items.Clear();
            Fill(menu.Items, buildMenu());
            e.Cancel = false; // WinForms bricht das Öffnen eines noch leeren Menüs von vornherein ab
        };

        _icon = new NotifyIcon
        {
            Icon = BuildIcon(),
            Text = "Claude Pet",
            ContextMenuStrip = menu,
            Visible = true,
        };
        // Ein Klick genügt. Ein Doppelklick soll trotzdem nur einmal wirken, sonst holte er sie und öffnete gleich noch "So geht's".
        long last = -10_000;
        void Activate(MouseButtons button)
        {
            long now = Environment.TickCount64;
            if (button != MouseButtons.Left || now - last < SystemInformation.DoubleClickTime) return;
            last = now;
            onActivate();
        }
        _icon.MouseClick += (_, e) => Activate(e.Button);
        _icon.MouseDoubleClick += (_, e) => Activate(e.Button);
    }

    public static void Fill(ToolStripItemCollection target, IReadOnlyList<MenuEntry> entries)
    {
        foreach (var e in entries)
        {
            if (e.IsSeparator) { target.Add(new ToolStripSeparator()); continue; }
            if (e.IsHeading)
            {
                // Abschnittstitel in der Pixelschrift wie im Rechtsklick-Menü; der Klartext bleibt der Name für Screenreader.
                target.Add(new ToolStripLabel
                {
                    Image = PixelHeading(e.Header), DisplayStyle = ToolStripItemDisplayStyle.Image, AccessibleName = e.Header,
                    ImageScaling = ToolStripItemImageScaling.None, // sonst staucht WinForms den Schriftzug auf Symbolgröße
                    ImageAlign = System.Drawing.ContentAlignment.MiddleLeft,
                    Padding = new Padding(6, 6, 4, 4),
                });
                continue;
            }

            var item = new ToolStripMenuItem(e.Header.Replace('_', '&')) { Enabled = e.Enabled, Padding = new Padding(2, 7, 2, 7) };
            if (e.Children != null) Fill(item.DropDownItems, e.Children);
            else if (e.Checked is bool on)
            {
                if (e.IsRadio) item.Tag = "radio"; // zeichnet der Renderer als Punkt statt Häkchen
                item.CheckOnClick = true;
                item.Checked = on;
                item.Click += (_, _) => e.OnToggle?.Invoke(item.Checked);
            }
            else item.Click += (_, _) => e.OnClick?.Invoke();
            target.Add(item);
        }
    }

    /// <summary>Die Pixelschrift der Fenster als Bild, in ganzen Pixeln ohne Glättung (wie PixelMenu.Fill im Rechtsklick-Menü).</summary>
    private static Bitmap PixelHeading(string text)
    {
        var src = PixelFont.Render(text, ClaudePet.Windows.Palette.Hint);
        int w = src.PixelWidth, h = src.PixelHeight, u = (int)Math.Round(PixelType.Unit(2) * Dpi, MidpointRounding.AwayFromZero);
        var px = new byte[w * h * 4];
        new System.Windows.Media.Imaging.FormatConvertedBitmap(src, System.Windows.Media.PixelFormats.Bgra32, null, 0).CopyPixels(px, w * 4, 0);
        var bmp = new Bitmap(w * u, h * u, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                if (px[i + 3] == 0) continue;
                using var b = new SolidBrush(Color.FromArgb(px[i + 3], px[i + 2], px[i + 1], px[i]));
                g.FillRectangle(b, x * u, y * u, u, u);
            }
        return bmp;
    }

    public void Dispose()
    {
        _icon.Visible = false; // sonst bleibt das Symbol bis zum nächsten Mausüberflug stehen
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
    }

    /// <summary>Aus 16, 20, 24 px (100, 125, 150 %) und größer das Bild in der Größe des Infobereichs: jede ist ein scharfes Pixelbild.</summary>
    private static Icon BuildIcon()
    {
        // shortcut: nur beim Start gelesen; wer das Windows-Design umstellt, sieht die neue Kontur nach dem nächsten Start
        bool dark = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 1) is 0;
        using var ms = new MemoryStream(CrabIcon.Ico(dark));
        return new Icon(ms, SystemInformation.SmallIconSize); // ohne Größe nähme Windows die große und staucht sie
    }

    /// <summary>Tooltip des Symbols; null = nur der Name. Versteckt sagt er, bis wann und wie sie wiederkommt.</summary>
    public void SetHint(string? hint) => _icon.Text = hint ?? "Claude Pet";

    /// <summary>
    /// Kurze Sprechblase des Betriebssystems, z. B. "ich bin hier": die Krabbe selbst ist dann weg.
    /// </summary>
    public void Notify(string text) => _icon.ShowBalloonTip(4000, "Claude Pet", text, ToolTipIcon.None);

    /// <summary>Menü im Pixelstil wie die Fenster der Krabbe: Creme mit 2 px Tintenrand, markiert = invertiert, Pixel-Häkchen.</summary>
    public sealed class PixelMenuRenderer : ToolStripProfessionalRenderer
    {
        // Dieselben Farben wie die WPF-Fenster (Kontrastmodus eingeschlossen), als WinForms-Farben.
        private static Color D(System.Windows.Media.Color c) => Color.FromArgb(c.R, c.G, c.B);
        public static Color Ink => D(ClaudePet.Windows.Palette.Ink);
        public static Color Cream => D(ClaudePet.Windows.Palette.Cream);
        public static Color Hint => D(ClaudePet.Windows.Palette.Hint);
        private static Color Dim => D(ClaudePet.Windows.Palette.Dim);
        // Markierung wie im Rechtsklick-Menü: Terrakotta-Balken mit weißer Schrift, im Kontrastmodus die Systemmarkierung.
        private static Color Mark => ClaudePet.Windows.Palette.HighContrast ? SystemColors.Highlight : D(ClaudePet.Windows.Palette.Accent);
        private static Color OnMark => ClaudePet.Windows.Palette.HighContrast ? SystemColors.HighlightText : Color.White;

        public PixelMenuRenderer() : base(new Colors()) => RoundedEdges = false;

        private sealed class Colors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Cream;
            public override Color ImageMarginGradientBegin => Cream;
            public override Color ImageMarginGradientMiddle => Cream;
            public override Color ImageMarginGradientEnd => Cream;
            public override Color MenuBorder => Ink;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using var b = new SolidBrush(Cream);
            e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(Ink, 2) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset };
            e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { } // kein abgesetzter Streifen links

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var r = new Rectangle(Point.Empty, e.Item.Size);
            using var b = new SolidBrush(e.Item.Selected && e.Item.Enabled ? Mark : Cream);
            e.Graphics.FillRectangle(b, r);
        }

        // Punktlinie aus 2-px-Quadraten wie im Rechtsklick-Menü
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var b = new SolidBrush(Hint);
            for (int x = 6; x + 2 <= e.Item.Width - 6; x += 4) e.Graphics.FillRectangle(b, x, e.Item.Height / 2 - 1, 2, 2);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item is ToolStripLabel ? Hint
                : !e.Item.Enabled ? Dim
                : e.Item.Selected ? OnMark : Ink;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item is { Selected: true, Enabled: true } ? OnMark : Ink;
            base.OnRenderArrow(e);
        }

        // Dasselbe 7x5-Häkchen wie in den Fenstern, aus ganzen Pixeln ohne Kantenglättung.
        private static readonly (int X, int Y, int W)[] Tick = { (6, 0, 1), (5, 1, 2), (0, 2, 1), (4, 2, 2), (0, 3, 2), (3, 3, 2), (1, 4, 3) };

        // Einfachauswahl (die Größen): derselbe 8x8-Punkt wie im Rechtsklick-Menü statt des Häkchens.
        private static readonly (int X, int Y, int W, int H)[] Dot = { (2, 0, 4, 1), (1, 1, 6, 1), (0, 2, 8, 4), (1, 6, 6, 1), (2, 7, 4, 1) };

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle;
            using var b = new SolidBrush(e.Item.Selected && e.Item.Enabled ? OnMark : Ink);
            if (e.Item.Tag is "radio")
                Cells(e.Graphics, b, r, 8, 8, Math.Max(1, Math.Round(PixelType.Factor)) * Dpi, Dot);
            else
                Cells(e.Graphics, b, r, 7, 5, PixelType.Unit(2) * Dpi, Tick.Select(t => (t.X, t.Y, t.W, 1)).ToArray());
        }

        // Rasterbild mittig in r; Kanten auf ganze Pixel gerundet, so bleibt es auch bei 1,5 Pixeln je Zelle scharf und lückenlos.
        private static void Cells(Graphics g, Brush b, Rectangle r, int cols, int rows, double cell, (int X, int Y, int W, int H)[] cells)
        {
            int At(int n) => (int)Math.Round(n * cell, MidpointRounding.AwayFromZero);
            int x = r.X + (r.Width - At(cols)) / 2, y = r.Y + (r.Height - At(rows)) / 2;
            foreach (var (cx, cy, cw, ch) in cells) g.FillRectangle(b, x + At(cx), y + At(cy), At(cx + cw) - At(cx), At(cy + ch) - At(cy));
        }
    }
}
