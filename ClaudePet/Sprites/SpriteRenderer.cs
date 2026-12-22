using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ClaudePet.Sprites;

public static class PetColors
{
    public static readonly (string Key, string Label, Color Main, Color Shade)[] All =
    {
        ("orange", "Orange", Hex("#D97757"), Hex("#B4583B")),
        ("blue",   "Blau",   Hex("#5B8DEF"), Hex("#3D68C2")),
        ("pink",   "Pink",   Hex("#F28DB2"), Hex("#CC6690")),
        ("green",  "Grün",   Hex("#6CC57C"), Hex("#479A57")),
        ("purple", "Lila",   Hex("#A47BE0"), Hex("#7C55B8")),
        ("yellow", "Gelb",   Hex("#F2C14E"), Hex("#C7972A")),
        ("red",    "Rot",    Hex("#E5484D"), Hex("#B93338")),
        ("teal",   "Türkis", Hex("#3FB5AE"), Hex("#2A8A84")),
        ("white",  "Weiß",   Hex("#F0EDE6"), Hex("#C9C4B8")),
        ("gray",   "Grau",   Hex("#6E6E7E"), Hex("#4D4D5B")),
    };

    public static Dictionary<char, Color> Palette(string colorKey)
    {
        var c = All.FirstOrDefault(a => a.Key == colorKey);
        if (c.Key == null) c = All[0];
        return new Dictionary<char, Color>
        {
            ['O'] = c.Main,
            ['S'] = c.Shade,
            ['D'] = Hex("#1F1A17"),
            ['P'] = Hex("#FF9EB8"),
            ['H'] = Hex("#FF5C82"),
            ['Z'] = Hex("#8FA8FF"),
            ['T'] = Hex("#3A3547"), // Zylinder
            // Zubehör: Großbuchstabe = Farbe, Kleinbuchstabe = ihre dunkle Kante
            ['W'] = Hex("#FBF8F1"), ['w'] = Hex("#AEB4C2"),
            ['G'] = Hex("#FFD23F"), ['g'] = Hex("#A8690F"),
            ['R'] = Hex("#D42F3C"), ['r'] = Hex("#861A28"),
            ['B'] = Hex("#3569D4"), ['b'] = Hex("#1F3F8A"),
            ['L'] = Hex("#4FA84B"), ['l'] = Hex("#27602F"),
            ['V'] = Hex("#7A45C9"), ['v'] = Hex("#452480"),
            ['N'] = Hex("#9A5F33"), ['n'] = Hex("#54301A"),
            ['Y'] = Hex("#EBCB82"), ['y'] = Hex("#B58A3C"),
            ['C'] = Hex("#7FD9F2"),
            ['Q'] = Hex("#F0802A"),
            ['K'] = Hex("#2B1F1A"), // Kontur: dunkles Braun, hält die Silhouette auf jedem Hintergrund
        };
    }

    public static Color Main(string colorKey) =>
        All.FirstOrDefault(a => a.Key == colorKey) is { Key: not null } c ? c.Main : All[0].Main;

    public static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);
}

/// <summary>Macht aus einem Zeichen-Raster ein Bitmap (1 Raster-Pixel = 1 Bitmap-Pixel).</summary>
public static class SpriteRenderer
{
    public static WriteableBitmap Create(char[,] grid, IReadOnlyDictionary<char, Color> palette)
    {
        var bmp = new WriteableBitmap(grid.GetLength(0), grid.GetLength(1), 96, 96, PixelFormats.Bgra32, null);
        RenderInto(bmp, grid, palette);
        return bmp;
    }

    public static void RenderInto(WriteableBitmap bmp, char[,] grid, IReadOnlyDictionary<char, Color> palette)
    {
        int w = grid.GetLength(0), h = grid.GetLength(1);
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!palette.TryGetValue(grid[x, y], out var c)) continue; // transparent
                int i = (y * w + x) * 4;
                px[i] = c.B; px[i + 1] = c.G; px[i + 2] = c.R; px[i + 3] = 255;
            }
        bmp.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0);
    }
}
