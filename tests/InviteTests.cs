#:project "../ClaudePet/ClaudePet.csproj"
#:property TargetFramework=net11.0-windows
#:property PublishAot=false
using ClaudePet.Net;

int fails = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "OK   " : "FAIL ") + name); if (!ok) fails++; }
bool Reads(string text, string server) => Invite.Parse(text) == ("K7M3QX", server);
bool Rejects(string text) => Invite.Parse(text).Server == null && !Invite.LooksLikeInvite(text, serverKnown: true);

const string Wss = "wss://h:8443/ws", Link = "https://h:8443/j/K7M3QX";

// Link bauen
Check("wss wird https", Invite.Link("K7M3QX", Wss) == Link);
Check("ws wird http", Invite.Link("K7M3QX", "ws://localhost:5080/ws") == "http://localhost:5080/j/K7M3QX");
Check("Pfad davor bleibt", Invite.Link("K7M3QX", "wss://h/pet/ws") == "https://h/pet/j/K7M3QX");
Check("Adresse ohne /ws ergibt keinen Link", Invite.Link("K7M3QX", "wss://h/socket") == null);
Check("Einladung ist ein Satz mit Link", Invite.Format("K7M3QX", Wss) == "Komm in meine Claude-Pet-Lobby: " + Link);
Check("ohne Link bleibt der alte kurze Text", Invite.Format("K7M3QX", "wss://h/socket").EndsWith("K7M3QX@wss://h/socket"));

// Link lesen
Check("Link zurueck zur Server-Adresse", Reads(Link, Wss));
Check("http zurueck zu ws", Reads("http://localhost:5080/j/K7M3QX", "ws://localhost:5080/ws"));
Check("Pfad zurueck", Reads("https://h/pet/j/K7M3QX", "wss://h/pet/ws"));
Check("mitten in einer Nachricht, mit Punkt", Reads($"Komm rein: {Link}. Bis gleich", Wss));
Check("in spitzen Klammern", Reads($"<{Link}>", Wss));
Check("Schraegstrich am Ende", Reads(Link + "/", Wss));
Check("claudepet:-Aufruf", Reads("claudepet:" + Link, Wss));
Check("die kopierte Einladung", Reads(Invite.Format("K7M3QX", Wss), Wss));
Check("gekuerzt bleibt sie lesbar", Reads(Invite.Compact(Invite.Format("K7M3QX", Wss)), Wss));
Check("altes Format", Reads("K7M3QX@wss://h:8443/ws", Wss));
Check("Zwischenablage erkennt den Link", Invite.LooksLikeInvite(Link, serverKnown: false));

// Ablehnen
Check("ftp nicht", Rejects("ftp://h/j/K7M3QX"));
Check("Code zu lang nicht", Rejects("https://h/j/K7M3QXA"));
Check("Zeichen ausserhalb des Alphabets nicht", Rejects("https://h/j/K7M3Q0"));
Check("Pfad geht weiter nicht", Rejects("https://h/j/K7M3QX/mehr"));
Check("/j/ nur in der Abfrage nicht", Rejects("https://h/?x=/j/K7M3QX"));
Check("mit Benutzername nicht", Rejects("https://jemand@h/j/K7M3QX"));

// Einladung aus der Herkunftsmarke des Downloads (Zone.Identifier), so schreiben Chrome und Edge sie
string Mark(string host) => $"[ZoneTransfer]\r\nZoneId=3\r\nReferrerUrl=https://h:8443/\r\nHostUrl={host}\r\n";
Check("Marke mit Einladung", Invite.FromMark(Mark("https://cdn.example/a/b?sig=1&x=2#" + Link)) == "K7M3QX@" + Wss);
Check("Marke ohne Einladung", Invite.FromMark(Mark("https://cdn.example/a/b?sig=1")) == null);
Check("Marke ohne Herkunft", Invite.FromMark(Mark("about:internet")) == null);
Check("Marke mit fremdem Anhang", Invite.FromMark(Mark("https://cdn.example/a#K7M3QX")) == null);
Check("Link vor dem # zaehlt nicht", Invite.FromMark(Mark(Link + "#oben")) == null);
Check("leere Marke", Invite.FromMark("") == null);
Check("Datei ohne Marke", Invite.FromDownload(Path.Combine(Path.GetTempPath(), "gibt-es-nicht.exe")) == null);

// Aufruf ueber claudepet: ist fremde Eingabe
string[] injected = ["claudepet:" + Link, "--join", "K7M3QX@wss://boese/ws"];
Check("nach einem claudepet:-Argument zaehlt nichts mehr", Invite.SafeArgs(injected) is [var only] && only == injected[0]);
Check("eigene Argumente bleiben", Invite.SafeArgs(["--profile", "2"]) is ["--profile", "2"]);

Console.WriteLine(fails == 0 ? "Alles OK" : $"{fails} fehlgeschlagen");
return fails == 0 ? 0 : 1;
