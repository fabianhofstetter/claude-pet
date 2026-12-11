#:project "../ClaudePet/ClaudePet.csproj"
#:property TargetFramework=net11.0-windows
#:property PublishAot=false
using System.Net;
using System.Security.Cryptography;
using ClaudePet.Net;

int fails = 0;
void Check(string name, bool ok) { Console.WriteLine((ok ? "OK   " : "FAIL ") + name); if (!ok) fails++; }
async Task<bool> Throws(Func<Task> f) { try { await f(); return false; } catch { return true; } }

var dir = Directory.CreateTempSubdirectory("claudepet test (1) ").FullName;
var body = "neu"u8.ToArray();
var hash = Convert.ToHexStringLower(SHA256.HashData(body));
var v6 = new Version(0, 6, 0);
const string Gh = "https://github.com/fabianhofstetter/claude-pet/releases/download/v0.7.0/ClaudePet.exe";
const string Local = "http://localhost:5097/ClaudePet.exe";

string Json(string tag, string asset = "ClaudePet.exe", bool digest = true, string url = Gh) =>
    $$"""{"tag_name":"{{tag}}","assets":[{"name":"{{asset}}","size":3,"digest":{{(digest ? $"\"sha256:{hash}\"" : "null")}},"browser_download_url":"{{url}}"}]}""";

// Prüfen
Check("Entwicklerbuild sucht nicht", !Updater.Enabled);
Check("neuere Version wird angeboten", Updater.Parse(Json("v0.7.0"), v6, false) is { Size: 3 } i && i.Version == new Version(0, 7, 0) && i.Sha256 == hash && i.Url == Gh);
Check("gleiche Version nicht", Updater.Parse(Json("v0.6.0"), v6, false) == null);
Check("aeltere Version nicht", Updater.Parse(Json("v0.5.0"), v6, false) == null);
Check("ohne ClaudePet.exe nicht", Updater.Parse(Json("v0.7.0", asset: "x.zip"), v6, false) == null);
Check("ohne Pruefsumme nicht", Updater.Parse(Json("v0.7.0", digest: false), v6, false) == null);
Check("fremder Server nicht", Updater.Parse(Json("v0.7.0", url: "https://example.com/ClaudePet.exe"), v6, false) == null);
Check("localhost nicht bei GitHub-Antwort", Updater.Parse(Json("v0.7.0", url: Local), v6, false) == null);
Check("GitHub nur mit https", Updater.Parse(Json("v0.7.0", url: Gh.Replace("https:", "http:")), v6, false) == null);
Check("bei lokaler Testadresse nur der eigene Rechner", Updater.Parse(Json("v0.7.0"), v6, true) == null);
Check("localhost bei lokaler Testadresse", Updater.Parse(Json("v0.7.0", url: Local), v6, true) != null);
foreach (var junk in new[] { "", "{}", "[]", "<html>", "{\"tag_name\":5}", "{\"tag_name\":\"v9.0.0\",\"assets\":[{}]}" })
    Check($"Unsinn ergibt null: {junk}", Updater.Parse(junk, v6, false) == null);
Check("ohne Variable GitHub", Updater.Feed(null) == Updater.LatestUrl);
Check("fremde Testadresse ignoriert", Updater.Feed("https://example.com/x") == Updater.LatestUrl);
Check("Datei-Adresse ignoriert", Updater.Feed("file:///C:/x") == Updater.LatestUrl);
Check("localhost gilt", Updater.Feed("http://localhost:5097/latest") == "http://localhost:5097/latest");

// Laden
using var web = new HttpListener();
web.Prefixes.Add("http://localhost:5097/");
web.Start();
_ = Task.Run(async () =>
{
    while (true)
    {
        var c = await web.GetContextAsync();
        // unter /feed liegt ein gültiges Release, überall sonst die "exe"
        var answer = c.Request.Url!.AbsolutePath == "/feed" ? System.Text.Encoding.UTF8.GetBytes(Json("v0.7.0", url: Local)) : body;
        c.Response.ContentLength64 = answer.Length;
        await c.Response.OutputStream.WriteAsync(answer);
        c.Response.Close();
    }
});
var target = Path.Combine(dir, "dl.new");
var good = new UpdateInfo(new Version(0, 7, 0), Local, 3, hash);
await Updater.DownloadAsync(good, target, null);
Check("Download stimmt", File.ReadAllText(target) == "neu");
foreach (var (name, bad) in new[] {
    ("falsche Pruefsumme", good with { Sha256 = new string('0', 64) }),
    ("zu kurz", good with { Size = 99 }),
    ("zu lang", good with { Size = 2 }),
    ("Server weg", good with { Url = "http://localhost:5096/x" }) })
    Check($"{name}: Fehler und keine Datei", await Throws(() => Updater.DownloadAsync(bad, target, null)) && !File.Exists(target));

// Prüfen übers Netz: nie ein Fehler nach außen
Environment.SetEnvironmentVariable("CLAUDEPET_UPDATE_URL", "http://localhost:5096/latest");
Check("Server weg: kein Update, kein Fehler", await Updater.CheckAsync() == null);
Environment.SetEnvironmentVariable("CLAUDEPET_UPDATE_URL", "http://localhost:5097/latest");
Check("Antwort ist kein JSON: kein Update", await Updater.CheckAsync() == null);
Environment.SetEnvironmentVariable("CLAUDEPET_UPDATE_URL", "http://localhost:5097/feed");
Check("lokales Release wird gefunden", await Updater.CheckAsync() is { } found && found.Version == new Version(0, 7, 0));

// Tauschen
var exe = Path.Combine(dir, "ClaudePet (1).exe");
var fresh = exe + ".new";
void Reset() { File.WriteAllText(exe, "alt"); File.WriteAllText(fresh, "neu"); File.WriteAllText(exe + ".old", "uralt"); }
Reset();
Updater.Swap(exe, fresh, () => { });
Check("getauscht, trotz altem .old", File.ReadAllText(exe) == "neu" && File.ReadAllText(exe + ".old") == "alt" && !File.Exists(fresh));
Reset();
Check("Start scheitert: Fehler kommt an", await Throws(() => { Updater.Swap(exe, fresh, () => throw new Exception("blockiert")); return Task.CompletedTask; }));
Check("Start scheitert: alte exe wieder da", File.ReadAllText(exe) == "alt");
Reset();
File.Delete(fresh);
Check("neue Datei fehlt: alte exe bleibt", await Throws(() => { Updater.Swap(exe, fresh, () => { }); return Task.CompletedTask; }) && File.ReadAllText(exe) == "alt");
// Die neue läuft noch oder ein Virenscanner hält sie: überschreiben geht dann nicht, beiseite schieben schon
Reset();
FileStream? held = null;
var failed = await Throws(() => { Updater.Swap(exe, fresh, () => { held = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete); throw new Exception("haengt"); }); return Task.CompletedTask; });
Check("neue noch offen: alte exe trotzdem wieder da", failed && File.ReadAllText(exe) == "alt");
held?.Dispose();
// Ein Virenscanner hält die neue kurz fest, ohne Umbenennen zu erlauben: das Zurückholen muss es nochmal versuchen
Reset();
var released = Task.CompletedTask;
failed = await Throws(() => { Updater.Swap(exe, fresh, () =>
{
    var scanner = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read);
    released = Task.Run(async () => { await Task.Delay(1000); scanner.Dispose(); });
    throw new Exception("gesperrt");
}); return Task.CompletedTask; });
await released;
Check("neue kurz gesperrt: alte exe danach wieder da", failed && File.ReadAllText(exe) == "alt");
Reset();
Updater.DeleteLeftovers(exe);
Check("Reste weg", File.Exists(exe) && !File.Exists(fresh) && !File.Exists(exe + ".old"));

// Neustart
Check("ohne Lobby", Updater.RestartArgs("", null, null, null).SequenceEqual(new[] { "--updated" }));
Check("mit Profil und Lobby", Updater.RestartArgs("2", "K7M3QX", "wss://x/ws", "ABC")
    .SequenceEqual(new[] { "--updated", "--profile", "2", "--join", "K7M3QX@wss://x/ws", "--rejoin", "ABC" }));
var waited = System.Diagnostics.Stopwatch.StartNew();
Check("Programm endet ohne Meldung: Fehler", await Throws(() => { Updater.Start(Path.Combine(Environment.SystemDirectory, "where.exe"), new[] { "x-gibt-es-nicht" }, "test"); return Task.CompletedTask; }));
Check("... sofort, nicht erst nach der Zeitgrenze", waited.Elapsed < TimeSpan.FromSeconds(20));

Directory.Delete(dir, true);
Console.WriteLine($"FAILS={fails}");
return fails;
