using System.Windows;
using System.Windows.Media;
using ClaudePet.Sprites;

namespace ClaudePet.Windows;

/// <summary>
/// Die Farben der Oberfläche an einer Stelle. Normal sind es die der Krabbe (Tinte, Creme, Terrakotta);
/// bei eingeschaltetem Windows-Kontrastmodus die Systemfarben, damit die Fenster die Wahl der Person respektieren.
/// Der Dunkelmodus wird bewusst nicht übernommen: Fenster und Sprechblase sind wie die Krabbe selbst hell und eigen.
/// Gelesen wird beim Erstellen eines Fensters; wer den Kontrastmodus mitten im Betrieb wechselt, sieht ihn in neuen Fenstern.
/// </summary>
public static class Palette
{
    public static bool HighContrast => SystemParameters.HighContrast;

    public static Color Ink => HighContrast ? SystemColors.WindowTextColor : PetColors.Hex("#3A2A22");      // 12,8:1 auf Creme
    public static Color Cream => HighContrast ? SystemColors.WindowColor : PetColors.Hex("#FAF7F2");
    public static Color Hint => HighContrast ? SystemColors.WindowTextColor : PetColors.Hex("#6B5B52");     // 6,1:1 auf Creme
    public static Color Accent => HighContrast ? SystemColors.HotTrackColor : PetColors.Hex("#B4583B");     // 4,47:1 auf Creme: knapp unter 4,5, darum nur als große Schrift (Lobby-Code) und als Fläche mit weißer Schrift
    public static Color Error => HighContrast ? SystemColors.WindowTextColor : PetColors.Hex("#8E2318");    // 8,2:1 auf Creme
    public static Color Rule => HighContrast ? SystemColors.WindowTextColor : PetColors.Hex("#D8C9BA");
    public static Color Dim => HighContrast ? SystemColors.GrayTextColor : PetColors.Hex("#7A6B62");        // nur für Ausgegrautes, 4,8:1 auf Creme
    public static Color Hover => HighContrast ? SystemColors.WindowColor : PetColors.Hex("#F1E4D7");

    public static Brush InkBrush => Brush(Ink);
    public static Brush CreamBrush => Brush(Cream);
    public static Brush HintBrush => Brush(Hint);
    public static Brush AccentBrush => Brush(Accent);
    public static Brush ErrorBrush => Brush(Error);

    public static SolidColorBrush Brush(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    public static string HexOf(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
}
