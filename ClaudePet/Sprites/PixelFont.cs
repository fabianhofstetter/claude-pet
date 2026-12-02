using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ClaudePet.Sprites;

/// <summary>
/// Schrift für die Überschriften und den Einladungscode: 5x7 Pixel pro Buchstabe, auf demselben Raster wie die Krabbe selbst.
/// Es gibt nur Großbuchstaben, Ziffern und wenige Zeichen, genug für Titel und Code (das Code-Alphabet hat keine Umlaute).
/// Fließtext bleibt in Segoe UI: eine Pixelschrift ist zum Lesen längerer Sätze zu anstrengend.
/// </summary>
public static class PixelFont
{
    public const int GlyphW = 5, GlyphH = 7, Gap = 1, SpaceW = 3;

    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['A'] = new[] { ".XXX.", "X...X", "X...X", "XXXXX", "X...X", "X...X", "X...X" },
        ['B'] = new[] { "XXXX.", "X...X", "X...X", "XXXX.", "X...X", "X...X", "XXXX." },
        ['C'] = new[] { ".XXX.", "X...X", "X....", "X....", "X....", "X...X", ".XXX." },
        ['D'] = new[] { "XXXX.", "X...X", "X...X", "X...X", "X...X", "X...X", "XXXX." },
        ['E'] = new[] { "XXXXX", "X....", "X....", "XXXX.", "X....", "X....", "XXXXX" },
        ['F'] = new[] { "XXXXX", "X....", "X....", "XXXX.", "X....", "X....", "X...." },
        ['G'] = new[] { ".XXX.", "X...X", "X....", "X.XXX", "X...X", "X...X", ".XXXX" },
        ['H'] = new[] { "X...X", "X...X", "X...X", "XXXXX", "X...X", "X...X", "X...X" },
        ['I'] = new[] { ".XXX.", "..X..", "..X..", "..X..", "..X..", "..X..", ".XXX." },
        ['J'] = new[] { "..XXX", "...X.", "...X.", "...X.", "...X.", "X..X.", ".XX.." },
        ['K'] = new[] { "X...X", "X..X.", "X.X..", "XX...", "X.X..", "X..X.", "X...X" },
        ['L'] = new[] { "X....", "X....", "X....", "X....", "X....", "X....", "XXXXX" },
        ['M'] = new[] { "X...X", "XX.XX", "X.X.X", "X.X.X", "X...X", "X...X", "X...X" },
        ['N'] = new[] { "X...X", "XX..X", "X.X.X", "X..XX", "X...X", "X...X", "X...X" },
        ['O'] = new[] { ".XXX.", "X...X", "X...X", "X...X", "X...X", "X...X", ".XXX." },
        ['P'] = new[] { "XXXX.", "X...X", "X...X", "XXXX.", "X....", "X....", "X...." },
        ['Q'] = new[] { ".XXX.", "X...X", "X...X", "X...X", "X.X.X", "X..X.", ".XX.X" },
        ['R'] = new[] { "XXXX.", "X...X", "X...X", "XXXX.", "X.X..", "X..X.", "X...X" },
        ['S'] = new[] { ".XXXX", "X....", "X....", ".XXX.", "....X", "....X", "XXXX." },
        ['T'] = new[] { "XXXXX", "..X..", "..X..", "..X..", "..X..", "..X..", "..X.." },
        ['U'] = new[] { "X...X", "X...X", "X...X", "X...X", "X...X", "X...X", ".XXX." },
        ['V'] = new[] { "X...X", "X...X", "X...X", "X...X", "X...X", ".X.X.", "..X.." },
        ['W'] = new[] { "X...X", "X...X", "X...X", "X.X.X", "X.X.X", "XX.XX", "X...X" },
        ['X'] = new[] { "X...X", "X...X", ".X.X.", "..X..", ".X.X.", "X...X", "X...X" },
        ['Y'] = new[] { "X...X", "X...X", ".X.X.", "..X..", "..X..", "..X..", "..X.." },
        ['Z'] = new[] { "XXXXX", "....X", "...X.", "..X..", ".X...", "X....", "XXXXX" },
        // Umlaute: Punkte in den Ecken der obersten Zeile, der Buchstabe darunter eine Zeile kürzer (sonst wirkt er klein geschrieben)
        ['Ä'] = new[] { "X...X", ".XXX.", "X...X", "X...X", "XXXXX", "X...X", "X...X" },
        ['Ö'] = new[] { "X...X", ".XXX.", "X...X", "X...X", "X...X", "X...X", ".XXX." },
        ['Ü'] = new[] { "X...X", ".....", "X...X", "X...X", "X...X", "X...X", ".XXX." },
        ['0'] = new[] { ".XXX.", "X...X", "X..XX", "X.X.X", "XX..X", "X...X", ".XXX." },
        ['1'] = new[] { "..X..", ".XX..", "..X..", "..X..", "..X..", "..X..", ".XXX." },
        ['2'] = new[] { ".XXX.", "X...X", "....X", "...X.", "..X..", ".X...", "XXXXX" },
        ['3'] = new[] { "XXXX.", "....X", "....X", ".XXX.", "....X", "....X", "XXXX." },
        ['4'] = new[] { "...X.", "..XX.", ".X.X.", "X..X.", "XXXXX", "...X.", "...X." },
        ['5'] = new[] { "XXXXX", "X....", "XXXX.", "....X", "....X", "X...X", ".XXX." },
        ['6'] = new[] { "..XX.", ".X...", "X....", "XXXX.", "X...X", "X...X", ".XXX." },
        ['7'] = new[] { "XXXXX", "....X", "...X.", "..X..", ".X...", ".X...", ".X..." },
        ['8'] = new[] { ".XXX.", "X...X", "X...X", ".XXX.", "X...X", "X...X", ".XXX." },
        ['9'] = new[] { ".XXX.", "X...X", "X...X", ".XXXX", "....X", "...X.", ".XX.." },
        ['-'] = new[] { ".....", ".....", ".....", "XXXXX", ".....", ".....", "....." },
        ['\''] = new[] { "..X..", "..X..", ".X...", ".....", ".....", ".....", "....." },
        ['.'] = new[] { ".....", ".....", ".....", ".....", ".....", ".....", "..X.." },
    };

    /// <summary>
    /// Großschreiben und alles, was die Schrift nicht kennt, auf Zeichen bringen, die sie hat: ß wird SS,
    /// andere Akzente fallen weg (É wird E). Sonst stünde an der Stelle still eine Lücke, und "Größe" läse sich "GR  E".
    /// </summary>
    private static string Prepare(string text)
    {
        var sb = new System.Text.StringBuilder(text.Length + 2);
        foreach (var ch in text.ToUpperInvariant().Replace("ß", "SS"))
        {
            if (Glyphs.ContainsKey(ch) || ch == ' ') { sb.Append(ch); continue; }
            foreach (var d in ch.ToString().Normalize(System.Text.NormalizationForm.FormD))
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(d) != System.Globalization.UnicodeCategory.NonSpacingMark)
                    sb.Append(d);
        }
        return sb.ToString();
    }

    /// <summary>Breite in Raster-Pixeln (ohne Skalierung).</summary>
    public static int WidthOf(string text)
    {
        int w = 0;
        foreach (var ch in Prepare(text))
            w += (ch == ' ' || !Glyphs.ContainsKey(ch) ? SpaceW : GlyphW) + Gap;
        return Math.Max(0, w - Gap);
    }

    public static BitmapSource Render(string text, Color ink)
    {
        text = Prepare(text);
        int w = Math.Max(1, WidthOf(text));
        var grid = new char[w, GlyphH];
        int x = 0;
        foreach (var ch in text)
        {
            if (ch == ' ' || !Glyphs.TryGetValue(ch, out var rows)) { x += SpaceW + Gap; continue; }
            for (int y = 0; y < GlyphH; y++)
                for (int gx = 0; gx < GlyphW; gx++)
                    if (rows[y][gx] == 'X') grid[x + gx, y] = 'K';
            x += GlyphW + Gap;
        }
        var bmp = SpriteRenderer.Create(grid, new Dictionary<char, Color> { ['K'] = ink });
        bmp.Freeze();
        return bmp;
    }

    /// <summary>
    /// Fertiges Bild-Element. Ein Bild hat keinen Text, also bekommt es den Klartext als Namen für Screenreader;
    /// <paramref name="spoken"/> überschreibt ihn (ein Code wird Zeichen für Zeichen vorgelesen, nicht als Wort).
    /// </summary>
    public static Image Create(string text, Color ink, int scale, string? spoken = null)
    {
        var src = Render(text, ink);
        var img = new Image { Source = src, Stretch = Stretch.Fill, SnapsToDevicePixels = true };
        ClaudePet.Windows.PixelType.SnapPixels(img, src.PixelWidth, src.PixelHeight, scale);
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
        System.Windows.Automation.AutomationProperties.SetName(img, spoken ?? text);
        return img;
    }
}
