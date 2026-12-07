using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using ClaudePet.Interop;
using ClaudePet.Sprites;

namespace ClaudePet.Windows;

/// <summary>
/// Die Titelleiste von Lobby- und Hilfe-Fenster im Pixelstil: eckig, Creme mit Tintenrand, Krabben-Symbol, Titel, Schließen.
/// Sie ersetzt nur die Optik der Windows-Leiste; <see cref="WindowChrome"/> lässt Verschieben, Systemmenü (Rechtsklick, Alt+Leertaste)
/// und Alt+F4 bei Windows. Wie alle Fenster liest sie Farben aus <see cref="Palette"/> (Kontrastmodus eingeschlossen)
/// und wächst mit der Windows-Textgröße. Aufruf am Ende des Konstruktors, nach <see cref="PixelTheme.Apply"/>.
/// </summary>
public static class PixelChrome
{
    private const double Line = 2;           // Rand und Trennlinie, wie bei Sprechblase und Menü
    private const double IconDip = 16;

    private static double BarHeight => PixelType.Scaled(36);

    public static void Apply(Window w)
    {
        var bar = BuildBar(w);

        var content = (UIElement)w.Content;
        w.Content = null;
        var dock = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        dock.Children.Add(bar);
        // Ist die Arbeitsfläche niedriger als das Fenster (kleiner Laptop, große Textgröße), scrollt der Inhalt unter der Leiste,
        // statt unten abgeschnitten zu werden (siehe Native.ShowCentered). Sonst ist nichts zu sehen.
        dock.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        w.Content = new Border { BorderBrush = Palette.InkBrush, BorderThickness = new Thickness(Line), Child = dock };

        WindowChrome.SetWindowChrome(w, new WindowChrome
        {
            CaptionHeight = BarHeight + Line, // inklusive des oberen Rands: auch er zieht das Fenster
            ResizeBorderThickness = new Thickness(0),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false,
        });
        w.SourceInitialized += (_, _) => Native.SquareFrame(w); // Windows 11 rundet Ecken und zeichnet einen eigenen Rand: beides weg
    }

    private static UIElement BuildBar(Window w)
    {
        double iconDip = PixelType.Scaled(IconDip); // 16, bei Textgröße 200 % 32: das Raster hat beide Größen
        var icon = new Image { Width = iconDip, Height = iconDip, Margin = new Thickness(10, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.NearestNeighbor);
        void SetIcon() => icon.Source = IconFrame(iconDip * VisualTreeHelper.GetDpi(w).DpiScaleX);
        SetIcon();
        w.DpiChanged += (_, _) => SetIcon();

        // Wer den Fokus nicht hat, bekommt einen grauen Titel (6,1:1), wie die Windows-Leiste es zeigt.
        var title = new TextBlock
        {
            FontSize = PixelType.Body, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Palette.HintBrush, Margin = new Thickness(0, 0, 8, 0),
        };
        // Der Fenstertitel ("Claude Pet – Lobby") bleibt für Taskleiste und Alt+Tab; die Leiste zeigt nur den Namen der App,
        // denn das Fenster nennt sich darunter in Pixelschrift schon selbst.
        int dash = w.Title.IndexOf(" – ", StringComparison.Ordinal);
        title.Text = dash > 0 ? w.Title[..dash] : w.Title;
        w.Activated += (_, _) => title.Foreground = Palette.InkBrush;
        w.Deactivated += (_, _) => title.Foreground = Palette.HintBrush;

        var close = new Button { Style = (Style)w.FindResource("PixelCaptionButton"), Width = PixelType.Scaled(48), Tag = Math.Max(2.0, Math.Round(2 * PixelType.Factor)) };
        System.Windows.Automation.AutomationProperties.SetName(close, "Fenster schließen"); // Esc und Alt+F4 gibt es auch: der Knopf ist kein Tabstopp
        WindowChrome.SetIsHitTestVisibleInChrome(close, true);
        close.Click += (_, _) => w.Close();

        var row = new DockPanel { Background = Palette.CreamBrush };
        DockPanel.SetDock(close, Dock.Right);
        DockPanel.SetDock(icon, Dock.Left);
        row.Children.Add(close);
        // Die Fenster liegen immer im Vordergrund: wer das darunter braucht, ohne zu schließen, legt sie ab.
        if (w.ResizeMode == ResizeMode.CanMinimize)
        {
            var min = new Button { Style = (Style)w.FindResource("PixelCaptionButton"), Width = close.Width, Tag = close.Tag, Content = "min" };
            System.Windows.Automation.AutomationProperties.SetName(min, "Fenster minimieren");
            WindowChrome.SetIsHitTestVisibleInChrome(min, true);
            min.Click += (_, _) => w.WindowState = WindowState.Minimized;
            DockPanel.SetDock(min, Dock.Right);
            row.Children.Add(min);
        }
        row.Children.Add(icon);
        row.Children.Add(title);

        return new Border
        {
            Height = BarHeight, Background = Palette.CreamBrush,
            BorderBrush = Palette.InkBrush, BorderThickness = new Thickness(0, 0, 0, Line),
            Child = row,
        };
    }

    /// <summary>Das Bild aus dem Symbol, das der gewünschten Größe in Bildschirm-Pixeln am nächsten kommt: scharf statt aus 16 px hochgerechnet.</summary>
    private static BitmapSource IconFrame(double want)
    {
        var frames = BitmapDecoder.Create(new MemoryStream(CrabIcon.Ico()), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames;
        return frames.OrderBy(f => Math.Abs(f.PixelWidth - want)).ThenByDescending(f => f.PixelWidth).First();
    }
}
