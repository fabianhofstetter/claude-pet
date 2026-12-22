#:project "../ClaudePet/ClaudePet.csproj"
#:property TargetFramework=net11.0-windows
#:property PublishAot=false
using ClaudePet.Shared;
using ClaudePet.Sprites;

int fails = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "OK   " : "FAIL ") + name); if (!ok) fails++; }

Check("Zeichnungen und Protocol.Hats sind dieselbe Liste", Accessories.All.Select(a => a.Key).SequenceEqual(Protocol.Hats));
Check("jeder Name nur einmal", Accessories.All.Select(a => a.Label).Distinct().Count() == Accessories.All.Length);
Check("keins und Unbekanntes bleiben ohne", Accessories.Find(null) == null && Accessories.Find("gibtsnicht") == null);

var palette = PetColors.Palette("orange");
foreach (var a in Accessories.All)
{
    int w = a.Art.GetLength(0), h = a.Art.GetLength(1);
    Check($"{a.Key}: nur bekannte Farben", a.Art.Cast<char>().All(c => c is '.' or '_' || palette.ContainsKey(c)));
    // Set schneidet still ab: Hüte stehen bei Bob 0 am höchsten (Oberkante 5), Körperteile bei Bob 1 und Squash am tiefsten (Unterkante 13).
    int look = a.Spot == Spot.Face && a.Key != "klappe" ? 1 : 0;
    int top = a.Spot == Spot.Body ? 12 + a.Y : 5 + a.Y, bottom = (a.Spot == Spot.Body ? 13 : 7) + a.Y + h - 1;
    Check($"{a.Key}: passt ins Raster", a.X - look >= 0 && a.X + w - 1 + look <= 19 && top >= 0 && bottom <= 15);
    bool aboveOk = a.Spot is Spot.Face or Spot.Body || Enumerable.Range(0, w).All(x => a.X + x is >= 4 and <= 15 || Enumerable.Range(0, Math.Min(h, -a.Y)).All(y => a.Art[x, y] == '.'));
    Check($"{a.Key}: Abstand zu den hochgereckten Scheren", aboveOk);
}

Console.WriteLine(fails == 0 ? "Alles OK" : $"{fails} fehlgeschlagen");
return fails == 0 ? 0 : 1;
