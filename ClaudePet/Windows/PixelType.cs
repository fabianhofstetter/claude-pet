using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace ClaudePet.Windows;

/// <summary>
/// Die Schrift der Oberfläche an einer Stelle. Es gibt zwei Rollen in Segoe UI: Text (14 px, Tinte oder Hinweisgrau)
/// und Feldname (14 px, halbfett). Hinweis und Fließtext unterscheiden sich durch Farbe (6,1:1), nicht durch kleinere Schrift;
/// 13 px war für einen Absatz zu klein. Der Code der Lobby (Consolas) und die Titel (Pixelschrift) sind eigene Rollen.
/// Die Windows-Einstellung "Textgröße" (Barrierefreiheit) wird wie in anderen Programmen übernommen: Schrift und Fensterbreiten wachsen mit.
/// </summary>
public static class PixelType
{
    /// <summary>1,0 bis 2,0: Windows → Barrierefreiheit → Textgröße. Gelesen beim Start; zum Testen übersteuert <c>CLAUDEPET_TEXT_SCALE</c> (in Prozent).</summary>
    public static double Factor { get; } = ReadFactor();

    public static double Body => 14 * Factor;
    public static double Code => 18 * Factor;

    /// <summary>Raster-Einheit der Pixelschrift (Titel, Code) bei Textgröße: n Pixel je Rasterpunkt, nie weniger als 1.</summary>
    public static int Unit(int n) => (int)Math.Max(1, Math.Round(n * Factor));

    /// <summary>Eine Breite oder Höhe, die zur Schrift passt, auf ganze Pixel gerundet.</summary>
    public static double Scaled(double px) => Math.Round(px * Factor);

    /// <summary>
    /// Gibt einem Pixel-Bild <paramref name="unit"/> DIP je Bild-Pixel, aufgerundet auf ganze Bildschirm-Pixel des Monitors, auf dem es liegt
    /// (bei 150 % statt 4,5 also 5 Pixel). Sonst sind die Pixel abwechselnd breit und schmal. Folgt einem Wechsel des Monitors.
    /// </summary>
    public static void SnapPixels(Image img, int cols, int rows, double unit)
    {
        void Apply()
        {
            double dpi = System.Windows.Media.VisualTreeHelper.GetDpi(img).DpiScaleX;
            double u = Math.Max(1, Math.Round(unit * dpi, MidpointRounding.AwayFromZero)) / dpi;
            img.Width = cols * u;
            img.Height = rows * u;
        }
        Apply();
        img.Loaded += (_, _) => Apply();
        img.DpiChanged += (_, _) => Apply();
    }

    private static double ReadFactor()
    {
        try
        {
            int? percent = int.TryParse(Environment.GetEnvironmentVariable("CLAUDEPET_TEXT_SCALE"), out int env)
                ? env
                : Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", null) as int?;
            return percent is int p ? Math.Clamp(p, 100, 200) / 100.0 : 1.0;
        }
        catch
        {
            return 1.0; // ohne lesbare Einstellung die normale Größe
        }
    }

    /// <summary>Absatz mit Hinweis oder Erklärung: Hinweisgrau, großzügiger Zeilenabstand (20 px bei 14 px Schrift).</summary>
    public static TextBlock Hint(string text, Thickness margin = default) => new()
    {
        Text = text, Foreground = Palette.HintBrush, FontSize = Body, TextWrapping = TextWrapping.Wrap, Margin = margin,
        LineHeight = Body * 1.43, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
    };

    /// <summary>Feldname oder Zwischenüberschrift: Tinte und halbfett, damit er sich vom grauen Erklärtext absetzt.</summary>
    public static TextBlock Label(string text, Thickness margin = default) => new()
    {
        Text = text, Foreground = Palette.InkBrush, FontWeight = FontWeights.SemiBold, FontSize = Body, TextWrapping = TextWrapping.Wrap,
        Margin = margin,
    };
}
