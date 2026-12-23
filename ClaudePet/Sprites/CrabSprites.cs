namespace ClaudePet.Sprites;

public enum Eyes { Open, Closed, Happy, Sleep, Dizzy }
public enum Arms { Down, Up, LeftUp, RightUp }

/// <summary>Beschreibt, wie die Krabbe in einem Frame aussieht.</summary>
public record struct CrabPose(
    int Bob = 0,           // 0/1: Körper 1 Pixel tiefer (Wippen/Atmen)
    Eyes Eyes = Eyes.Open,
    Arms Arms = Arms.Down,
    int Legs = 0,          // 0 = stehen, 1/2 = abwechselnd ein Beinpaar angehoben
    int Look = 0,          // -1 links, 0 geradeaus, 1 rechts
    bool Cheeks = false,   // rosa Bäckchen
    bool Squash = false,   // plattgedrückt (Landung)
    int Cracks = 0,        // 0..3: Risse im Panzer
    int Turn = 0,          // Vierteldrehungen im Uhrzeigersinn: 2 = kopfüber
    int Puff = 0)          // 0..3: aufgepumpt
{
    /// <summary>Kompakt als int, um es übers Netz zu schicken. Ältere Apps lesen nur die Bits 0 bis 11: Neues kommt dahinter.</summary>
    public int Encode() =>
        (Cracks & 3) << 12 | ((int)Eyes >> 2 & 1) << 14 | (Turn & 3) << 15 | (Puff & 3) << 17 |
        (Bob & 3) | ((int)Eyes & 3) << 2 | ((int)Arms & 3) << 4 | (Legs & 3) << 6 |
        ((Look + 1) & 3) << 8 | (Cheeks ? 1 : 0) << 10 | (Squash ? 1 : 0) << 11;

    public static CrabPose Decode(int v) => new(
        Bob: Math.Min(v & 3, 1),
        Eyes: ((v >> 14) & 1) == 1 ? Eyes.Dizzy : (Eyes)((v >> 2) & 3),
        Arms: (Arms)((v >> 4) & 3),
        Legs: Math.Min((v >> 6) & 3, 2),
        Look: Math.Clamp(((v >> 8) & 3) - 1, -1, 1),
        Cheeks: ((v >> 10) & 1) == 1,
        Squash: ((v >> 11) & 1) == 1,
        Cracks: (v >> 12) & 3,
        Turn: (v >> 15) & 3,
        Puff: (v >> 17) & 3);
}

/// <summary>
/// Zeichnet die Claude-Krabbe als Pixel-Raster.
/// Zeichen: '.' transparent, '_' durchsichtig, aber ohne Kontur daneben (das Loch im Heiligenschein), 'O' Körper, 'S' Schattenkante, 'D' Augen, 'P' Bäckchen, 'K' dunkle Kontur.
/// Die Kontur sorgt dafür, dass die Krabbe auf hellen, dunklen und orangefarbenen Hintergründen gleich lesbar bleibt.
/// </summary>
public static class CrabSprites
{
    private const int InnerW = 20, InnerH = 16;
    public const int Pad = 1; // 1 Pixel Rand rundherum für die Kontur
    public const int W = InnerW + 2 * Pad;
    public const int H = InnerH + 2 * Pad;

    public static char[,] Compose(CrabPose p, string? hat = null) => Outline(ComposeBody(p, hat), Pad);

    /// <summary>Legt um jedes gefüllte Pixel (4er-Nachbarschaft) eine 1 Pixel breite Kontur 'K' und vergrößert das Raster um pad.</summary>
    public static char[,] Outline(char[,] src, int pad)
    {
        int w = src.GetLength(0) + 2 * pad, h = src.GetLength(1) + 2 * pad;
        var g = new char[w, h];
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
                g[x, y] = '.';
        for (int x = 0; x < src.GetLength(0); x++)
            for (int y = 0; y < src.GetLength(1); y++)
                g[x + pad, y + pad] = src[x, y];

        var o = (char[,])g.Clone();
        for (int x = 0; x < w; x++)
            for (int y = 0; y < h; y++)
            {
                if (g[x, y] != '.') continue;
                if ((x > 0 && g[x - 1, y] != '.') || (x < w - 1 && g[x + 1, y] != '.') ||
                    (y > 0 && g[x, y - 1] != '.') || (y < h - 1 && g[x, y + 1] != '.'))
                    o[x, y] = 'K';
            }
        return o;
    }

    private static char[,] ComposeBody(CrabPose p, string? hat)
    {
        var g = new char[InnerW, InnerH];
        for (int x = 0; x < InnerW; x++)
            for (int y = 0; y < InnerH; y++)
                g[x, y] = '.';

        int b = p.Squash ? 2 : p.Bob;
        int bx0 = p.Squash ? 2 : 3, bx1 = p.Squash ? 17 : 16;
        int by0 = 5 + b, by1 = 12 + b;
        if (p.Squash) by1 = 13; // flacher und breiter

        // Körper
        Rect(g, bx0, by0, bx1, by1, 'O');
        Rect(g, bx0, by1, bx1, by1, 'S');

        // Scheren/Arme
        int armY = by0 + 2;
        bool lUp = p.Arms is Arms.Up or Arms.LeftUp;
        bool rUp = p.Arms is Arms.Up or Arms.RightUp;
        if (lUp) Rect(g, bx0 - 2, by0 - 3, bx0 - 1, by0, 'O');
        else Rect(g, bx0 - 2, armY, bx0 - 1, armY + 1, 'O');
        if (rUp) Rect(g, bx1 + 1, by0 - 3, bx1 + 2, by0, 'O');
        else Rect(g, bx1 + 1, armY, bx1 + 2, armY + 1, 'O');

        // Beine
        int[] legX = { bx0 + 1, bx0 + 3, bx1 - 3, bx1 - 1 };
        for (int i = 0; i < legX.Length; i++)
        {
            bool lifted = (p.Legs == 1 && i % 2 == 0) || (p.Legs == 2 && i % 2 == 1);
            int bottom = lifted ? InnerH - 2 : InnerH - 1;
            Rect(g, legX[i], by1 + 1, legX[i], bottom, 'O');
        }

        // Risse wie bei einem Ei: im Zickzack quer über den Bauch, jede Stufe verlängert die vorige; am Ende auch hoch zur Stirn.
        for (int i = 0; i < p.Cracks; i++)
            foreach (var (cx, cy) in CrackLines[i])
                if (by0 + cy < by1) Set(g, cx, by0 + cy, 'K');

        // Augen
        int ey = by0 + 2;
        foreach (int baseX in new[] { 6, 13 })
        {
            int ex = baseX + p.Look;
            switch (p.Eyes)
            {
                case Eyes.Open:
                    Set(g, ex, ey, 'D'); Set(g, ex, ey + 1, 'D');
                    break;
                case Eyes.Closed:
                    Set(g, ex - 1, ey + 1, 'D'); Set(g, ex, ey + 1, 'D'); Set(g, ex + 1, ey + 1, 'D');
                    break;
                case Eyes.Happy:
                    Set(g, ex - 1, ey + 1, 'D'); Set(g, ex, ey, 'D'); Set(g, ex + 1, ey + 1, 'D');
                    break;
                case Eyes.Sleep: // nach unten gebogen (‿): unterscheidet sich vom flachen Blinzeln
                    Set(g, ex - 1, ey + 1, 'D'); Set(g, ex, ey + 2, 'D'); Set(g, ex + 1, ey + 1, 'D');
                    break;
                case Eyes.Dizzy: // zwei Kreuze
                    Set(g, ex - 1, ey, 'D'); Set(g, ex + 1, ey, 'D'); Set(g, ex, ey + 1, 'D');
                    Set(g, ex - 1, ey + 2, 'D'); Set(g, ex + 1, ey + 2, 'D');
                    break;
            }
        }

        if (p.Cheeks)
        {
            int l = 6 + p.Look, r = 13 + p.Look;
            Rect(g, l - 3, ey + 2, l - 2, ey + 2, 'P');
            Rect(g, r + 2, ey + 2, r + 3, ey + 2, 'P');
        }

        // Zubehör sitzt über allem und folgt dem Wippen; was im Gesicht sitzt, auch dem Blick.
        // Die Augenklappe bleibt stehen: ihr Band reicht über den ganzen Körper.
        if (Accessories.Find(hat) is { } a)
        {
            int ax = a.X + (a.Spot == Spot.Face && a.Key != "klappe" ? p.Look : 0);
            int ay = a.Y + (a.Spot == Spot.Body ? by1 : by0);
            for (int x = 0; x < a.Art.GetLength(0); x++)
                for (int y = 0; y < a.Art.GetLength(1); y++)
                    if (a.Art[x, y] != '.') Set(g, ax + x, ay + y, a.Art[x, y]);
            // Auf dem Körper fehlt die Kontur: ein Rand in dessen Schattenfarbe hebt das Teil auch von einer gleichfarbigen Krabbe ab.
            if (a.Spot is Spot.Face or Spot.Body)
                for (int x = 0; x < a.Art.GetLength(0); x++)
                    for (int y = 0; y < a.Art.GetLength(1); y++)
                        if (a.Art[x, y] != '.')
                            foreach (var (nx, ny) in new[] { (ax + x - 1, ay + y), (ax + x + 1, ay + y), (ax + x, ay + y - 1), (ax + x, ay + y + 1) })
                                if (nx >= 0 && ny >= 0 && nx < InnerW && ny < InnerH && g[nx, ny] == 'O') g[nx, ny] = 'S';
        }
        return g;
    }

    private static readonly (int X, int Y)[][] CrackLines =
    {
        new[] { (3, 6), (4, 5), (5, 6), (6, 5), (7, 6) },
        new[] { (8, 5), (9, 6), (10, 5), (11, 6) },
        new[] { (12, 5), (13, 6), (14, 5), (15, 6), (16, 5), (10, 4), (9, 3), (10, 2), (9, 1), (10, 0) },
    };

    // Mit Kontur, damit Herzchen und Zzz auch auf hellem Hintergrund und über dem Körper lesbar bleiben.
    public static readonly char[,] Heart = Outline(FromRows(
        ".HH.HH.",
        "HHHHHHH",
        "HHHHHHH",
        ".HHHHH.",
        "..HHH..",
        "...H..."), 1);

    // Ein "z" in zwei Größen übereinander statt eines einzelnen Z, das wie ein Stundenglas aussieht.
    public static readonly char[,] Zzz = Outline(FromRows(
        ".....ZZZZZ",
        "........Z.",
        ".......Z..",
        "......Z...",
        ".....ZZZZZ",
        "..........",
        ".ZZZZ.....",
        "...Z......",
        "..Z.......",
        ".ZZZZ....."), 1);

    public static readonly char[,] Star = Outline(FromRows(
        "..G..",
        ".GGG.",
        "GGGGG",
        ".GGG.",
        ".G.G."), 1);

    /// <summary>Panzersplitter in der Farbe der Krabbe.</summary>
    public static readonly char[,] Shard = Outline(FromRows(
        "OO.",
        "OOO",
        ".S."), 1);

    public static readonly char[,] Coin = Outline(FromRows(
        ".GGG.",
        "GGgGG",
        "GGgGG",
        "GGgGG",
        ".ggg."), 1);

    public static readonly char[,] Seashell = Outline(FromRows(
        "..Y..",
        "YWYWY",
        "YWYWY",
        ".yYy."), 1);

    public static readonly char[,] Snow = Outline(FromRows(
        "W.W.W",
        ".WWW.",
        "WWCWW",
        ".WWW.",
        "W.W.W"), 1);

    public static char[,] FromRows(params string[] rows)
    {
        var g = new char[rows[0].Length, rows.Length];
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
                g[x, y] = rows[y][x];
        return g;
    }

    private static void Set(char[,] g, int x, int y, char c)
    {
        if (x >= 0 && y >= 0 && x < g.GetLength(0) && y < g.GetLength(1)) g[x, y] = c;
    }

    private static void Rect(char[,] g, int x0, int y0, int x1, int y1, char c)
    {
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                Set(g, x, y, c);
    }
}
