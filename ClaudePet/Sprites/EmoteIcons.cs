namespace ClaudePet.Sprites;

/// <summary>Kleine Bilder für die Emote-Knöpfe: die eigene Krabbe als Gesicht ('O' Fell, 'D' Strich, 'P' Zunge), dazu das Herz.</summary>
public static class EmoteIcons
{
    public static char[,] For(string key) => key == "herz" ? CrabSprites.Heart : CrabSprites.Outline(CrabSprites.FromRows(Rows(key)), 1);

    private static string[] Rows(string key) => key switch
    {
        "lachen" => new[]
        {
            "OOOOOOOOOOO",
            "OODOOOOODOO",
            "ODODOOODODO",
            "OOOOOOOOOOO",
            "OODDDDDDDOO",
            "OODPPPPPDOO",
            "OOODDDDDOOO",
            "OOOOOOOOOOO",
        },
        "wut" => new[]
        {
            "ODOOOOOOODO",
            "OODDOOODDOO",
            "OOODOOODOOO",
            "OOOOOOOOOOO",
            "OOOOOOOOOOO",
            "OOODDDDDOOO",
            "OODOOOOODOO",
            "OOOOOOOOOOO",
        },
        "winken" => new[]
        {
            "..........O.O",
            "..........OOO",
            "OOOOOOOOO..O.",
            "ODOOOOODO..O.",
            "ODOOOOODOOOO.",
            "OOOOOOOOO....",
            "OODDDDDOO....",
            "OOOOOOOOO....",
        },
        "baeh" => new[]
        {
            "OOOOOOOOOOO",
            "OODOOOOOOOO",
            "OODOOOODDDO",
            "OOOOOOOOOOO",
            "OODDDDDDDOO",
            "OOOODPPDOOO",
            "OOOODPPDOOO",
            "OOOOODDOOOO",
        },
        _ => new[] // gähnen
        {
            "OOOOOOOOOOO",
            "OOOOOOOOOOO",
            "ODDDOOODDDO",
            "OOOOOOOOOOO",
            "OOOODDDOOOO",
            "OOODDDDDOOO",
            "OOOODDDOOOO",
            "OOOOOOOOOOO",
        },
    };
}
