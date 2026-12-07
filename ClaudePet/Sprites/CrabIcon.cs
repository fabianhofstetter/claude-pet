using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ClaudePet.Sprites;

/// <summary>
/// App- und Tray-Symbol: von Hand gezeichnete Pixel-Krabben in ganzzahligen Größen statt eines auf 32 px
/// hochgerechneten Sprites (das gab ungleich breite Pixel und auf 16 px einen weichen Fleck).
/// Es gibt ein 16x16- und ein 12x12-Raster; 16 px, 20 px (125 % Skalierung, mit 2 px Rand), 32 px, 48 px und 256 px kommen aus dem ersten, 24 px (150 %) aus dem zweiten.
/// </summary>
public static class CrabIcon
{
    // K = Kontur, O = Körper, S = Schatten, D = Auge, '.' = durchsichtig
    private static readonly string[] Grid16 =
    {
        "................",
        ".KK..........KK.",
        "KOOK........KOOK",
        "KOOK........KOOK",
        ".KOKKKKKKKKKKOK.",
        "..KOOOOOOOOOOK..",
        "..KOOOOOOOOOOK..",
        "..KOODOOOODOOK..",
        "..KOODOOOODOOK..",
        "..KOOOOOOOOOOK..",
        "..KSSSSSSSSSSK..",
        "...KKKKKKKKKK...",
        "..S.S.S..S.S.S..",
        "..S.S.S..S.S.S..",
        "................",
        "................",
    };

    private static readonly string[] Grid12 =
    {
        "............",
        ".KK......KK.",
        "KOOK....KOOK",
        ".KKKKKKKKKK.",
        ".KOOOOOOOOK.",
        ".KODOOOODOK.",
        ".KOOOOOOOOK.",
        ".KSSSSSSSSK.",
        "..KKKKKKKK..",
        ".S.S....S.S.",
        "............",
        "............",
    };

    private static readonly (int Size, string[] Grid, int Scale)[] Sizes =
    {
        (16, Grid16, 1), (20, Grid16, 1), (24, Grid12, 2), (32, Grid16, 2), (48, Grid16, 3), (256, Grid16, 16),
    };

    private static Color Of(char c, bool dark) => c switch
    {
        'K' => PetColors.Hex(dark ? "#A9553A" : "#2B1F1A"), // dunkle Taskleiste: hellere Kontur (3:1), sonst verschwindet sie
        'O' => PetColors.Hex("#D97757"),
        'S' => PetColors.Hex("#B4583B"),
        'D' => PetColors.Hex("#1F1A17"),
        _ => Colors.Transparent,
    };

    private static byte[] Png(int size, string[] grid, int scale, bool dark)
    {
        int n = grid.Length * scale;
        int pad = (size - n) / 2;
        var px = new byte[size * size * 4];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var c = Of(grid[y / scale][x / scale], dark);
                if (c.A == 0) continue;
                int i = ((y + pad) * size + x + pad) * 4;
                px[i] = c.B; px[i + 1] = c.G; px[i + 2] = c.R; px[i + 3] = 255;
            }
        var bmp = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, px, size * 4);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    /// <summary>Eine .ico-Datei im Speicher (PNG-Einträge), für Tray-Symbol, Fenster und die .exe.</summary>
    public static byte[] Ico(bool dark = false)
    {
        var images = Sizes.Select(s => Png(s.Size, s.Grid, s.Scale, dark)).ToArray();
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write((short)0); w.Write((short)1); w.Write((short)images.Length);
        int offset = 6 + 16 * images.Length;
        for (int i = 0; i < images.Length; i++)
        {
            int size = Sizes[i].Size;
            w.Write((byte)(size >= 256 ? 0 : size)); w.Write((byte)(size >= 256 ? 0 : size));
            w.Write((byte)0); w.Write((byte)0);
            w.Write((short)1); w.Write((short)32);
            w.Write(images[i].Length); w.Write(offset);
            offset += images[i].Length;
        }
        foreach (var img in images) w.Write(img);
        w.Flush();
        return ms.ToArray();
    }

    /// <summary>Symbol für Fenster (Titelleiste, Taskleiste, Alt+Tab).</summary>
    public static ImageSource WindowIcon()
    {
        var frame = BitmapFrame.Create(new MemoryStream(Ico()));
        frame.Freeze();
        return frame;
    }
}
