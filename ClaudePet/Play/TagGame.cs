namespace ClaudePet.Play;

/// <summary>Regeln für "Fang mich!": wohin die Krabbe vor dem Zeiger flieht und wie schnell. Alles in DIP.</summary>
public static class TagGame
{
    public const double Seconds = 30;
    /// <summary>So nah muss der Zeiger sein, damit sie losrennt; weiter weg bleibt sie stehen und neckt.</summary>
    public const double FearDistance = 300;

    /// <summary>Mit jedem Fang flinker, bis man sie gerade noch erwischen kann.</summary>
    public static double Speed(int caught) => Math.Min(1100, 480 + 60 * caught);

    /// <summary>Weg vom Zeiger; steht sie dort schon am Rand, springt sie in die andere Richtung über ihn hinweg.</summary>
    public static (int Dir, bool Jump) Flee(double x, double width, double cursorX, double minX, double maxX)
    {
        int away = cursorX < x + width / 2 ? 1 : -1;
        double room = away > 0 ? maxX - x : x - minX;
        return room < width / 2 ? (-away, true) : (away, false);
    }
}
