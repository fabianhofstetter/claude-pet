#:project "../ClaudePet/ClaudePet.csproj"
#:property TargetFramework=net11.0-windows
#:property PublishAot=false
using ClaudePet.Play;
using ClaudePet.Sprites;

int fails = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "OK   " : "FAIL ") + name); if (!ok) fails++; }

// Eine Mausbahn abspielen (125 Meldungen je Sekunde) und einsammeln, was erkannt wurde.
List<HandMove> Run(double seconds, Func<double, (double X, double Y)> path)
{
    var moves = new HandMoves();
    var seen = new List<HandMove>();
    for (double t = 0; t < seconds; t += 0.008)
        if (moves.Add(t, path(t).X, path(t).Y) is var m && m != HandMove.None) seen.Add(m);
    return seen;
}
bool Only(List<HandMove> seen, HandMove m) => seen.Count > 0 && seen.All(s => s == m);
double Wave(double t, double hz) => Math.Sin(t * hz * 2 * Math.PI);

Check("schnell links-rechts ist Schütteln", Only(Run(2, t => (100 * Wave(t, 3), 8 * Wave(t, 5))), HandMove.Shake));
Check("schnell hoch-runter ist Pumpen", Only(Run(2, t => (8 * Wave(t, 5), 100 * Wave(t, 2.5))), HandMove.Pump));
Check("im Kreis ist Drehen", Only(Run(3.5, t => (120 * Wave(t, 1.2), 120 * Wave(t + 0.25 / 1.2, 1.2))), HandMove.Spin));
Check("schnell im Kreis ist auch Drehen", Only(Run(2, t => (90 * Wave(t, 2.5), 80 * Wave(t + 0.1, 2.5))), HandMove.Spin));
Check("langsam links-rechts ist Wiegen", Only(Run(6, t => (80 * Wave(t, 0.6), 5 * Wave(t, 1))), HandMove.Rock));
Check("einfach wegtragen ist nichts", Run(4, t => (t * 300, 200 * Math.Sin(t))).Count == 0);
Check("Zittern beim Halten ist nichts", Run(4, t => (6 * Wave(t, 8), 6 * Wave(t, 7))).Count == 0);
Check("schräg wackeln ist kein Kreis", !Run(3, t => (100 * Wave(t, 3), 90 * Wave(t, 3))).Contains(HandMove.Spin));

// Fangen: weg vom Zeiger, in der Ecke über ihn hinweg.
Check("flieht vom Zeiger weg", TagGame.Flee(500, 100, 450, 0, 1000) == (1, false) && TagGame.Flee(500, 100, 700, 0, 1000) == (-1, false));
Check("in der Ecke springt sie über den Zeiger", TagGame.Flee(990, 100, 900, 0, 1000) == (-1, true) && TagGame.Flee(5, 100, 200, 0, 1000) == (1, true));
Check("wird schneller, aber nicht endlos", TagGame.Speed(3) > TagGame.Speed(0) && TagGame.Speed(500) == TagGame.Speed(1000));

// Pose: geht als Zahl durchs Netz, ältere Apps lesen nur die unteren 12 Bits.
var poses = from eyes in Enum.GetValues<Eyes>() from turn in Enumerable.Range(0, 4) from n in Enumerable.Range(0, 4)
            select new CrabPose(Bob: 1, Eyes: eyes, Arms: Arms.RightUp, Legs: 2, Look: -1, Cheeks: true, Cracks: n, Turn: turn, Puff: 3 - n);
Check("Pose übersteht den Weg durchs Netz", poses.All(p => CrabPose.Decode(p.Encode()) == p));
Check("alte Posen bleiben gleich kodiert", new CrabPose(Bob: 1, Eyes: Eyes.Sleep, Arms: Arms.Up, Legs: 1, Look: 1, Cheeks: true, Squash: true).Encode() == 0b111001011101);
Check("ältere Apps sehen bei neuen Augen offene", ((new CrabPose(Eyes: Eyes.Dizzy).Encode() >> 2) & 3) == (int)Eyes.Open);
Check("Unsinn aus dem Netz stürzt nicht ab", new[] { -1, int.MaxValue, int.MinValue }.All(v => CrabSprites.Compose(CrabPose.Decode(v)).Length > 0));

// Risse: jede Stufe sieht anders aus und verdeckt nie die Augen.
int Dark(int cracks) => CrabSprites.Compose(new CrabPose(Cracks: cracks)).Cast<char>().Count(c => c == 'K');
Check("jeder Riss ist sichtbar", Enumerable.Range(1, 3).All(n => Dark(n) > Dark(n - 1)));
Check("Risse lassen die Augen frei", Enumerable.Range(0, 4).All(n => CrabSprites.Compose(new CrabPose(Cracks: n)).Cast<char>().Count(c => c == 'D') == 4));

// Partikel und Eierschale benutzen nur bekannte Farben; die Schale steht nicht in der Auswahl.
var palette = PetColors.Palette("orange");
bool Known(char[,] g) => g.Cast<char>().All(c => c is '.' or '_' || palette.ContainsKey(c));
Check("neue Bilder haben nur bekannte Farben", new[] { CrabSprites.Star, CrabSprites.Shard, CrabSprites.Coin, CrabSprites.Seashell, CrabSprites.Snow, Accessories.Find(Accessories.EggShell)!.Art }.All(Known));
Check("Eierschale ist nicht wählbar", Accessories.All.All(a => a.Key != Accessories.EggShell));
Check("Geheimnisse: jeder Schlüssel nur einmal", Secrets.All.Select(s => s.Key).Distinct().Count() == Secrets.All.Length);

Console.WriteLine(fails == 0 ? "Alles OK" : $"{fails} fehlgeschlagen");
return fails == 0 ? 0 : 1;
