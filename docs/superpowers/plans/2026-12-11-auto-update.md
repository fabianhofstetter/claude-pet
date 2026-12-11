# Automatisches Update – Umsetzungsplan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Die Krabbe merkt, dass es ein neues Release gibt, fragt, lädt es, tauscht ihre exe und startet in derselben Lobby neu.

**Architecture:** Die ganze Update-Logik (prüfen, laden, tauschen, starten) liegt ohne Oberfläche in `ClaudePet/Net/Updater.cs`. Die Oberfläche (Frage, Fortschritt, Menü) liegt in `ClaudePet/Windows/LocalPetWindow.Update.cs`. Am Server ändert sich nichts.

**Tech Stack:** .NET 11, WPF, `HttpClient`, `System.Text.Json`. Keine neuen Pakete.

**Spec:** `docs/superpowers/specs/2026-12-11-auto-update-design.md`

## Global Constraints

- Es bleibt eine einzelne exe ohne Installer, keine neuen NuGet-Pakete.
- Release-Adresse: `https://api.github.com/repos/fabianhofstetter/claude-pet/releases/latest`, Header `User-Agent: ClaudePet`.
- Asset-Name `ClaudePet.exe`; ohne passende Größe **und** SHA-256 wird nichts getauscht.
- Version ohne Angabe ist `0.0.0`; dann wird nie nach Updates gesucht. Verglichen werden immer drei Stellen.
- Testadresse über Umgebungsvariable `CLAUDEPET_UPDATE_URL`, nur `http`/`https` auf localhost.
- Texte genau so: `Version {v} ist da. Jetzt aktualisieren?` mit Knöpfen `Ja` / `Später` · `Lade Update … {p} %` · `Ich bin jetzt Version {v}` · Menü `Update auf {v}` und `Nach Updates suchen` · Fehler `Das Update hat nicht geklappt. Im Menü kannst du es nochmal versuchen.`
- Code-Kommentare auf Deutsch, wie im Rest des Projekts.
- Nichts pushen, taggen oder veröffentlichen.

## Review Focus

1. Offline, GitHub-Limit oder unerwartete Antwort beim Start: keine Blase, kein Absturz (Task 1).
2. Download bricht ab oder ist verfälscht: alte Version läuft weiter, keine halbe Datei bleibt liegen (Task 1).
3. Neue exe startet nicht (Virenscanner, kaputt): alte exe liegt wieder an ihrem Platz (Task 2).
4. Reste eines früheren Versuchs (`.old`, `.new`) und Pfade wie `ClaudePet (1).exe`: Update geht trotzdem (Task 2).
5. Allein in einer Lobby beim Update: die Lobby ist danach noch da (Task 3).

---

### Task 1: Neue Version finden und laden

**Files:**
- Create: `ClaudePet/Net/Updater.cs`
- Create: `tests/UpdaterTests.cs` (Ein-Datei-Programm, kein Testprojekt)
- Modify: `ClaudePet/ClaudePet.csproj` (`<Version>0.0.0</Version>`)
- Modify: `.github/workflows/release.yml` (Schritt `Build`)

**Interfaces – Produces** (Namespace `ClaudePet.Net`):
```csharp
public sealed record UpdateInfo(Version Version, string Url, long Size, string Sha256); // Sha256: 64 Hex-Zeichen, klein
public static class Updater
{
    public const string LatestUrl;
    public static Version Current { get; }                 // Assembly-Version, drei Stellen
    public static bool Enabled { get; }                    // Current > 0.0.0
    public static string Feed(string? overrideUrl);        // overrideUrl nur bei http/https auf localhost, sonst LatestUrl
    public static UpdateInfo? Parse(string json, Version current, bool localFeed); // wirft nie
    public static Task<UpdateInfo?> CheckAsync();          // liest CLAUDEPET_UPDATE_URL; jeder Fehler = null; 15 s Zeitgrenze
    public static Task DownloadAsync(UpdateInfo info, string path, IProgress<int>? progress); // wirft bei Fehler und löscht path
}
```

- [ ] **Step 1: Test schreiben** – `tests/UpdaterTests.cs`

```csharp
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
        c.Response.ContentLength64 = body.Length;
        await c.Response.OutputStream.WriteAsync(body);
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

Directory.Delete(dir, true);
Console.WriteLine($"FAILS={fails}");
return fails;
```

- [ ] **Step 2: Test laufen lassen, er muss scheitern**
Run: `dotnet run --file tests/UpdaterTests.cs`
Expected: Build-Fehler, `Updater` existiert nicht.

- [ ] **Step 3: `Updater` laut Interface schreiben**
`Parse`: Tag ohne führendes `v` per `Version.TryParse`; Download-URL muss `https` und Host `github.com` sein, bei `localFeed` Loopback. `DownloadAsync`: `HttpCompletionOption.ResponseHeadersRead`, Abbruch nach 30 s ohne neue Daten und sobald mehr als `Size` Bytes kommen; SHA-256 beim Schreiben mitrechnen (`IncrementalHash`); `progress` in ganzen Prozent, nur bei Änderung.

- [ ] **Step 4: Version setzen**
`ClaudePet.csproj`: `<Version>0.0.0</Version>` mit Kommentar, dass der Release-Workflow sie setzt. In `release.yml` bekommt der Build-Schritt `shell: pwsh` und `-p:Version=$($env:GITHUB_REF_NAME.TrimStart('v'))`; der Rest des Befehls bleibt. Direkt danach, vor dem Signieren, ein Schritt, der den Job abbricht, wenn die Version nicht angekommen ist (eine `0.0.0`-exe würde nie wieder nach Updates suchen):
```yaml
      - name: Version prüfen
        shell: pwsh
        run: |
          $soll = $env:GITHUB_REF_NAME.TrimStart('v') + '.0'
          $ist = (Get-Item dist/win-x64/ClaudePet.exe).VersionInfo.FileVersion
          if ($ist -ne $soll) { throw "exe meldet $ist, Tag verlangt $soll" }
```

- [ ] **Step 5: Test und Version prüfen**
Run: `dotnet run --file tests/UpdaterTests.cs` → `FAILS=0`
Run: den Publish-Befehl aus `release.yml` mit `-p:Version=0.7.0`, dann `(Get-Item dist/win-x64/ClaudePet.exe).VersionInfo.FileVersion` → `0.7.0.0`

- [ ] **Step 6: Commit** – `Update: neue Version finden und geprüft herunterladen`

---

### Task 2: Exe tauschen, neu starten, wieder in die Lobby

**Files:**
- Modify: `ClaudePet/Net/Updater.cs`, `tests/UpdaterTests.cs`
- Modify: `ClaudePet/Program.cs`
- Modify: `ClaudePet/Net/LobbySession.cs` (`JoinAsync`, um Zeile 102)

**Interfaces – Produces:**
```csharp
// Updater
public static List<string> RestartArgs(string profile, string? code, string? server, string? rejoinKey);
public static void Swap(string exePath, string newPath, Action start); // exe -> exe.old, new -> exe, start(); bei Fehler zurück und weiterwerfen
public static void Start(string exePath, IEnumerable<string> args, string profile); // kehrt zurück, sobald die neue Instanz "bereit" meldet; sonst Prozess beenden und werfen
public static void SignalReady(string profile);
public static void DeleteLeftovers(string exePath);  // exe.old und exe.new, Fehler egal
// LobbySession
public Task JoinAsync(string code, string? inviteServer = null, string? rejoinKey = null);
public string? RejoinKey { get; }
```

- [ ] **Step 1: Tests ergänzen** – in `tests/UpdaterTests.cs` vor `Directory.Delete`

```csharp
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
Reset();
Updater.DeleteLeftovers(exe);
Check("Reste weg", File.Exists(exe) && !File.Exists(fresh) && !File.Exists(exe + ".old"));

// Neustart
Check("ohne Lobby", Updater.RestartArgs("", null, null, null).SequenceEqual(new[] { "--updated" }));
Check("mit Profil und Lobby", Updater.RestartArgs("2", "K7M3QX", "wss://x/ws", "ABC")
    .SequenceEqual(new[] { "--updated", "--profile", "2", "--join", "K7M3QX@wss://x/ws", "--rejoin", "ABC" }));
Check("Programm endet ohne Meldung: Fehler", await Throws(() => { Updater.Start(Path.Combine(Environment.SystemDirectory, "where.exe"), new[] { "x-gibt-es-nicht" }, "test"); return Task.CompletedTask; }));
```

- [ ] **Step 2: Test laufen lassen** – Expected: Build-Fehler, `Swap` fehlt.

- [ ] **Step 3: Methoden in `Updater` schreiben**
`Start`: benanntes `EventWaitHandle` `ClaudePet-ready-{profile|default}` anlegen, Prozess mit `ProcessStartInfo.ArgumentList` starten, in 200-ms-Schritten warten; endet der Prozess vorher oder vergehen 60 s: `Kill`, `WaitForExit`, werfen. `SignalReady` öffnet das Event, falls vorhanden, und setzt es.

- [ ] **Step 4: `Program.cs`**
- Bei `--updated`: nach dem Anlegen des Mutex `Updater.SignalReady(profile)`, dann bis zu 30 s auf den Mutex warten (`AbandonedMutexException` heißt: die alte ist weg, weiter). Erst wenn das nicht klappt, die „läuft schon“-Meldung.
- Danach, in jedem Start: `Updater.DeleteLeftovers(Environment.ProcessPath!)`.
- `--rejoin KEY` an `session.JoinAsync(code, server, key)` durchreichen.
- Nach `app.Run()`: `single.ReleaseMutex()`, damit die neue Instanz nicht warten muss, bis der alte Prozess ganz weg ist.

- [ ] **Step 5: `LobbySession`** – `rejoinKey` in die Join-Nachricht (`Rejoin = rejoinKey`), Property `RejoinKey` liefert `_rejoinKey`.

- [ ] **Step 6: Test und Build**
Run: `dotnet run --file tests/UpdaterTests.cs` → `FAILS=0`
Run: `dotnet build ClaudePet` → 0 Fehler

- [ ] **Step 7: Commit** – `Update: exe tauschen, neu starten und wieder in die Lobby`

---

### Task 3: Fragen, Fortschritt, Menü – und einmal alles echt durchspielen

**Files:**
- Create: `ClaudePet/Windows/LocalPetWindow.Update.cs`
- Create: `ClaudePet/update-test.ps1`
- Modify: `ClaudePet/Windows/LocalPetWindow.cs` (`partial`; Aufruf `WatchUpdate(now)` neben `WatchClipboard(now)`; `BuildMenuModel`)
- Modify: `ClaudePet/AppSettings.cs` (`bool CheckUpdates = true`; `[JsonIgnore] string Profile`, gesetzt in `Load`)
- Modify: `ClaudePet/Program.cs` (bei `--updated`: `pet.AnnounceUpdated()` nach `pet.Show()`)
- Modify: `README.md`

**Interfaces – Consumes:** alles aus Task 1 und 2.
**Produces:** `void LocalPetWindow.AnnounceUpdated()`

- [ ] **Step 1: Verhalten in `LocalPetWindow.Update.cs`**
- Prüfen: 5 s nach Start, dann alle 24 h, nur wenn `Updater.Enabled && _settings.CheckUpdates`.
- Fragen: `ShowChoice` (Ja / Später), je Version höchstens einmal pro Lauf, nur wenn `!_session.Busy && _tour == Tour.Off && !_typingUndecided && !BubbleBusy && IsVisible && !Crab.ContextMenu.IsOpen` und sie weder gehalten wird noch fällt; vorher `Interact()`. `spoken`: `Zum Antworten ohne Maus: Windows-Taste plus B, Krabben-Symbol öffnen, im Menü Update auf {v}.`
- Laden (Ja oder Menü, nie zweimal gleichzeitig): nach `Environment.ProcessPath + ".new"`; Fortschritt als `BubbleLevel.Ambient`, damit die Krabbe weiterläuft.
- Danach: `RememberHome()`, dann `await Task.Run(() => Updater.Swap(exe, neu, () => Updater.Start(exe, Updater.RestartArgs(...), _settings.Profile)))`, dann `Application.Current.Shutdown()`. **Nicht** `QuitAsync` oder `LeaveAsync`: sonst löscht der Server eine Lobby, in der man allein ist. In der Lobby sind `server = _settings.ServerUrl` und `rejoinKey = _session.RejoinKey`.
- Fehler irgendwo: Fehlertext als `BubbleLevel.Important`, Ausnahme in `error.log` (wie in `Program.cs`), Menüeintrag bleibt.
- `AnnounceUpdated()`: `Ich bin jetzt Version {Updater.Current}`.

- [ ] **Step 2: Menü**
Liegt ein Update vor: ganz oben `_Update auf {v}` (während des Ladens `Lade Update …`, deaktiviert). Nach `_Größe und Bewegung`, nur wenn `Updater.Enabled`: Schalter `Nach U_pdates suchen`. Aus verwirft das gefundene Update; An prüft sofort.

- [ ] **Step 3: README**
- „Loslegen“: ein Satz, dass die Krabbe neue Versionen selbst anbietet.
- „Im Menü“: `Nach Updates suchen` ergänzen. „Entwicklung“: `dotnet run --file tests/UpdaterTests.cs` und `ClaudePet/update-test.ps1`.
- „Tippen und Privatsphäre“: neuer Punkt `**Updates:** Beim Start und einmal am Tag fragt die App bei GitHub nach der neuesten Version. GitHub sieht dabei deine IP-Adresse. Abschalten im Menü unter **Nach Updates suchen**.`
- „Privacy“: Der erste Satz bekommt die Ausnahme: `When it starts and once a day it asks GitHub for the latest Claude Pet release (GitHub sees your IP address); you can turn this off in the menu under “Nach Updates suchen”.`

- [ ] **Step 4: `ClaudePet/update-test.ps1`** (Stil wie `bench.ps1`, `Check`-Ausgabe wie `ClaudePet.Server/rejoin-test.ps1`, Parameter `-Corrupt`)
1. Zweimal in einen Temp-Ordner veröffentlichen, mit **genau den Schaltern aus `release.yml`** (nur so testet man das Entpacken beim ersten Start mit): einmal `-p:Version=0.0.1 -o <tmp>\alt`, einmal `-p:Version=0.0.2 -o <tmp>\neu`.
2. `%AppData%\ClaudePet\settings-updatetest.json` schreiben: `Welcomed`, `HelpSeen`, `NameChosen`, `GesturesShown` = true, `ShowTyping` = false.
3. Lobby-Server auf Port 5099 starten; Feed auf `http://localhost:5098/` (Job mit `HttpListener`): `/latest` liefert JSON mit `v0.0.2`, Größe und SHA-256 der neuen exe (bei `-Corrupt` eine falsche), `/ClaudePet.exe` die Datei.
4. Gast A erstellt eine Lobby. `alt\ClaudePet.exe --profile updatetest --join CODE@ws://localhost:5099/ws` mit `CLAUDEPET_UPDATE_URL` starten. Nach `playerJoined` verlässt A die Lobby: die Krabbe ist allein.
5. Knopf `Ja` per UI Automation im Fenster des Prozesses suchen (bis 30 s) und auslösen.
6. Prüfen, bis 90 s: Dateiversion von `alt\ClaudePet.exe` beginnt mit `0.0.2`; ein Prozess mit diesem Pfad läuft; Gast B tritt mit demselben Code bei und sieht genau einen Spieler.
   Bei `-Corrupt` stattdessen: nach 20 s immer noch Version `0.0.1`, alter Prozess läuft, keine `.new`-Datei.
7. Am Ende (`finally`) nur selbst gestartete Prozesse beenden, Einstellungsdatei und Temp-Ordner löschen.

- [ ] **Step 5: Durchspielen**
Run: `powershell -File ClaudePet/update-test.ps1` → alle `OK`, `FAILS=0`
Run: `powershell -File ClaudePet/update-test.ps1 -Corrupt` → `FAILS=0`
Run: `dotnet run --file tests/UpdaterTests.cs` → `FAILS=0`

- [ ] **Step 6: Ansehen** – 0.0.1 mit lokalem Feed starten und Screenshots machen: Frage in der Blase, Menü mit `Update auf 0.0.2` und Schalter, Blase nach dem Neustart.

- [ ] **Step 7: Commit** – `Update: Krabbe fragt, lädt und startet neu`
