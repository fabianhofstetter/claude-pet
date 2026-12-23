# Claude Pet 🦀

**Die Claude-Krabbe als Desktop-Maskottchen für Windows.** Sie läuft über der Taskleiste hin und her, lässt sich streicheln, wackelt beim Tippen mit den Scheren und kann mit Freunden in einer Lobby gemeinsam über eure Bildschirme laufen.

[**⬇ ClaudePet.exe herunterladen**](https://github.com/fabianhofstetter/claude-pet/releases/latest) · Windows 10/11 (x64) · eine Datei, keine Installation, kein .NET nötig

---

## Inhalt
- [Loslegen](#loslegen)
- [Was die Krabbe kann](#was-die-krabbe-kann)
- [Lobby mit Freunden](#lobby-mit-freunden)
- [Tippen und Privatsphäre](#tippen-und-privatsphäre)
- [Barrierefreiheit](#barrierefreiheit)
- [Eigener Lobby-Server](#eigener-lobby-server)
- [Entwicklung](#entwicklung)
- [Lizenz und Code-Signatur](#lizenz-und-code-signatur)

## Loslegen
1. `ClaudePet.exe` aus den [Releases](https://github.com/fabianhofstetter/claude-pet/releases/latest) laden und starten.
   **Windows blockiert die Datei?** Das ist Microsoft SmartScreen: Es warnt bei Programmen, die nicht signiert sind und die noch wenige heruntergeladen haben. Die Krabbe ist harmlos, der Quellcode liegt hier offen. So geht sie trotzdem auf, pro Datei nur einmal:
   - Im blauen Fenster auf *Weitere Informationen* klicken, dann auf *Trotzdem ausführen*.
   - Oder vorher: Rechtsklick auf `ClaudePet.exe` → *Eigenschaften* → unten bei *Sicherheit* den Haken *Zulassen* setzen → *OK*.
2. Die Krabbe zeigt in kurzen Sprechblasen, was man mit ihr machen kann: Streicheln, Farbe, die Frage nach dem Tippen, ihr Menü, Hochheben. Sie wartet jeweils, bis du es ausprobiert hast. Ein Rechtsklick beendet den Rundgang.
3. Nachlesen kannst du jederzeit unter **So geht's** im Rechtsklick-Menü.

Gibt es eine neue Version, bietet die Krabbe sie selbst an: Ein Klick auf **Ja**, und sie lädt sie und startet neu.

Neben der Uhr erscheint ein Krabben-Symbol, ggf. unter ^. Es hat dasselbe Menü wie der Rechtsklick und ist auch ohne Maus erreichbar (Win+B). Ist die Krabbe versteckt, holt ein Klick auf das Symbol sie zurück. Solange sie weg ist, sagt der Tooltip, bis wann.

## Was die Krabbe kann
| Aktion | Was passiert |
|---|---|
| Maus über die Krabbe hin und her bewegen | Streicheln, es gibt Herzchen |
| Klicken | sie freut sich kurz |
| Maus 1,5 s auf ihr ruhen lassen | sie macht Platz, damit du anklicken kannst, was darunter liegt |
| Ziehen | hochheben (sie zappelt); loslassen und sie fällt wieder runter |
| Schwungvoll ziehen und loslassen | werfen: sie fliegt, prallt von den Rändern ab und hüpft beim Aufschlag |
| Viermal hart aufprallen lassen (werfen oder in der Hand anklopfen wie ein Ei) | ihr Panzer bekommt Risse und bricht auf: heraus kommt eine Baby-Krabbe. Risse heilen nach 20 s |
| Baby-Krabbe ziehen oder werfen | sie läuft der großen sonst hinterher (bis zu drei Babys, nur auf deinem Bildschirm, bis zum Beenden) |
| Auf einen anderen Monitor ziehen | sie wohnt ab dann dort, auch nach einem Neustart |
| Tippen (irgendwo) | ihre Scheren wackeln abwechselnd, ein Zähler zählt mit |
| 60 s nichts tun | sie schläft ein (Zzz) |
| Rechtsklick | ihr Menü (siehe unten) |

**Fangen:** Im Menü unter **Spiel und Quatsch** startet *Fangen spielen*. 30 Sekunden lang rennt die Krabbe vor dem Mauszeiger weg, und du klickst sie so oft an, wie du kannst. Mit jedem Mal wird sie schneller; den Rekord merkt sie sich.

**Geheimnisse:** 13 Dinge entdeckt man nur, indem man die Krabbe bewegt. Was dir noch fehlt, steht als Rätsel unter **So geht's** → *Geheimnisse*. Im Ruhig-Modus sind Fangen, Risse und Geheimnisse aus.

**Im Menü:** Spiel und Quatsch (Fangen, Babys ins Nest bringen, Geheimnisse) · Größe · Herumlaufen an/aus · Ruhig (kein Laufen, kein Wippen) · Verstecken (30 Min., auch die Krabben deiner Freunde) · Tippen (Scheren, Zähler) · Aussehen … (Farbe und Zubehör) · So geht's · Freunde einladen · Lobby (in einer Lobby mit Fenster, Etwas sagen und Emote) · Einladung annehmen (solange eine wartet) · Eigener Server … · Letzte Sprechblase nochmal · Auf den anderen Bildschirm · Nach Updates suchen · Beenden

Am Bildschirmrand bleiben Sprechblase und Namensschilder im Bild: die Krabbe rückt dann in ihrem Fenster zur Seite.

## Lobby mit Freunden
Mit einer Lobby laufen eure Krabben gegenseitig über eure Bildschirme (bis zu 16 Spieler).

Lobbys laufen über einen Lobby-Server. Die App hat **keinen voreingestellten**: Die Adresse kommt mit dem ersten Link eines Freundes und bleibt dann gespeichert. Wer niemanden mit Server kennt, betreibt einen eigenen (siehe [Eigener Lobby-Server](#eigener-lobby-server)). Alles andere an der Krabbe geht auch ohne.

1. **Einladen:** Rechtsklick auf die Krabbe → **Freunde einladen**. Der Link liegt dann in der Zwischenablage, verschick ihn. Hast du deine letzte Lobby nicht selbst verlassen und es gibt sie noch, ist es wieder ihr Link, sonst entsteht eine neue.
2. **Beitreten:** Deine Freunde klicken den Link an. Wer die Krabbe noch nicht hat, wählt auf der Seite **Krabbe herunterladen** und startet sie: Sie weiß dann schon von der Einladung und fragt von selbst (falls nicht: auf der Seite **In der Krabbe öffnen**). Wer sie schon hat, wählt **Ich habe sie schon**. Antworten sie nicht gleich, bleibt die Einladung im Menü unter **Einladung annehmen** stehen.
3. **Klappt das Anklicken nicht:** den Link kopieren und unter **Lobby …** auf **Link einfügen** klicken (bist du noch in einer anderen Lobby, verlass sie vorher).

Nach einem Neustart fragt die Krabbe **Zurück in deine Lobby?**, wenn du in den letzten 24 Stunden dort warst und sie nicht selbst verlassen hast.

**In der Lobby:** Unter **Etwas sagen** (Lobby-Fenster oder Rechtsklick-Menü) chatten, die Zeile steht bei allen als Sprechblase über deiner Krabbe. Das Lobby-Fenster zeigt darüber die letzten 20 Zeilen zum Nachlesen (nur im Arbeitsspeicher, bis du die Lobby verlässt). Fremde Krabben lassen sich streicheln, woanders absetzen und mit **Doppelklick zwicken**: Sie hüpft und schimpft beim Besitzer. Ein **Rechtsklick auf eine fremde Krabbe** (oder **Aktionen** in der Spielerliste) bietet Streicheln, Zwicken, High-Five, Umarmen, Kitzeln und **Für mich ausblenden**; die Reaktion zeigt der Besitzer bei sich. **Alle tanzen** (Emote-Menü oder Lobby-Fenster) lässt alle 6 Sekunden lang tanzen. Unter **Emote** (Menü oder Lobby-Fenster) gibt es Herz, Lachen, Wütend, Winken, Bäh und Gähnen, dazu **Letzten Satz nachäffen** („hAlLo wEr wIlL …“).

Beim ersten Mal fragt vor dem Einladen oder Beitreten das Lobby-Fenster nach deinem Namen: So sehen dich die anderen. **Aussehen …** im Menü oder **Aussehen ändern** im Lobby-Fenster öffnet das jederzeit, auch mitten in der Lobby (dort an deiner Zeile in der Spielerliste): Name, eine von 10 Farben und eines von 49 Zubehörteilen (Hüte, Brillen, Schal, Schwimmring und mehr) sehen alle sofort. Reißt deine Verbindung ab, verbindet sich die App von selbst neu. Ein Link gilt, solange jemand in der Lobby ist, und noch 24 Stunden danach.

Die Krabben deiner Freunde kannst du streicheln, und sie machen Platz wie deine eigene, wenn die Maus kurz auf ihnen ruht. Sie bleiben weg, bis die Maus die Stelle verlassen hat.

Ist der Server gerade nicht erreichbar, sagt die Krabbe oder das Lobby-Fenster das direkt, und du kannst es gleich **nochmal** versuchen. Klappt ein Wechsel in eine andere Lobby nicht, geht es von selbst zurück in die alte.

## Tippen und Privatsphäre
- Die Krabbe merkt nur, **dass** eine Taste gedrückt wurde, nie welche. Es wird nichts gespeichert oder verschickt.
- Der Tastatur-Hook wird erst eingehängt, wenn du im Rundgang mit **Ja** zustimmst. Bei „Nein danke“ bleibt er aus.
- Später schaltest du das unter Rechtsklick → **Tippen** → *Auf Tippen reagieren* um. Ausgeschaltet hängt die App den Hook komplett aus. Solange du nicht geantwortet hast, steht der Schalter auf aus.
- Der **Zähler** ist ein eigener Schalter: Er zeigt sich nur nach einer längeren Tipp-Pause, höchstens alle 20 Sekunden.
- In einer Lobby sehen Freunde standardmäßig **nicht**, wann du tippst. Erlauben kannst du das in der Lobby oder unter **Tippen**.
- **Zwischenablage:** Gelesen wird sie nur, wenn du im Lobby-Fenster auf **Link einfügen** klickst. **Freunde einladen** legt den Link hinein.
- **Einladungslinks:** Damit man sie anklicken kann, trägt sich die App beim Start für `claudepet:`-Links ein (nur für deinen Windows-Benutzer, Registry `HKCU\Software\Classes\claudepet`). Lädst du die Krabbe über eine Einladungsseite, vermerkt dein Browser den Link in der Herkunftsmarke der Datei (`Zone.Identifier`); die App liest beim Start nur diese Marke an ihrer eigenen exe und fragt, bis du geantwortet hast. An GitHub geht der Link dabei nicht. Die Seite merkt sich nur in deinem Browser, dass du die Krabbe schon hast. Code und Server-Adresse der letzten Lobby stehen in der Einstellungsdatei, damit die Krabbe nach einem Neustart fragen kann, ebenso die erledigte Einladung aus dem Download, damit sie nicht noch einmal fragt. Verlangt der Server zum Öffnen einer Lobby einen Schlüssel, merkt sich die App auch den und schickt ihn nur an diesen Server.
- **Updates:** Beim Start und einmal am Tag fragt die App bei GitHub nach der neuesten Version. GitHub sieht dabei deine IP-Adresse. Abschalten im Menü unter **Nach Updates suchen**.

## Barrierefreiheit
- Ist in Windows *Animationen* ausgeschaltet, gilt automatisch der Ruhig-Modus.
- Die Windows-Einstellung *Textgröße* (Barrierefreiheit) gilt für Sprechblasen, Menü und Fenster. Sie wird beim Start gelesen.
- Alles im Menü ist auch über das Symbol im Infobereich per Tastatur erreichbar.
- Verpasste Meldungen zeigt **Letzte Sprechblase nochmal**, verpasste Chat-Zeilen stehen im Lobby-Fenster.

## Eigener Lobby-Server
Der Server ist klein und läuft auch auf einem Raspberry Pi. Von außen erreichbar machen ihn zum Beispiel ein Tailscale Funnel oder ein Reverse Proxy mit TLS (`wss://`).

```powershell
dotnet run --project ClaudePet.Server
```

Der Server läuft auf Port 5080 (änderbar mit der Umgebungsvariable `PORT`). Alternativ geht es per `ClaudePet.Server/Dockerfile`, der Build-Kontext ist das Repo-Wurzelverzeichnis.

- Trag die Adresse im Menü unter **Eigener Server …** ein. Deine Links zeigen dann auf diesen Server, Freunde müssen nichts eintragen.
- Die Seite hinter dem Link liefert der Server selbst unter `/j/CODE`. Ein Proxy davor muss also außer `/ws` auch `/j/…` durchreichen.
- Wer über den Link eines anderen Servers beitritt, übernimmt dessen Adresse, sobald der Beitritt klappt.
- **Nur Eingeladene sollen Lobbys öffnen?** Setz am Server die Umgebungsvariable `CREATE_KEY` auf einen langen Zufallswert (PowerShell: `[guid]::NewGuid().ToString("N")`) und trag ihn unter **Eigener Server …** als **Schlüssel** ein. Wer einmal über einen Link beitritt, bekommt ihn automatisch und kann danach selbst einladen, auch über einen weitergeleiteten Link. Einzelne Leute aussperren geht nicht: Ein neuer Schlüssel gilt für alle, und sie brauchen dann wieder einen Link.
- Zeigt die Adresse auf `localhost`, warnt das Lobby-Fenster, denn so kommen Freunde nicht hinein. Zum lokalen Testen: `ws://localhost:5080/ws`.

**Grenzen gegen Überlastung** (beitreten geht ohne Anmeldung, ohne `CREATE_KEY` auch Lobbys öffnen):

| Grenze | Wert |
|---|---|
| Verbindungen je Internetanschluss | 20 |
| Verbindungen insgesamt | 200 |
| Lobbys (eine leere bleibt 24 Stunden; ist der Server voll, weicht die am längsten leere sofort) | 100 |
| Nachrichten je Verbindung | 40 pro Sekunde |
| Beitrittsversuche je Anschluss (mit `CREATE_KEY` zählt auch jedes Öffnen einer Lobby) | 20 pro Minute |

Hinter einem Proxy auf demselben Rechner oder im lokalen Netz (Tailscale Funnel, Docker) zählt die Adresse aus `X-Forwarded-For`. Prüfen lässt sich das mit `ClaudePet.Server/limits-test.ps1`.

## Entwicklung
Voraussetzung ist das .NET-11-SDK.

| Ordner | Inhalt |
|---|---|
| `ClaudePet/` | die WPF-App |
| `ClaudePet.Server/` | der Lobby-Server (ASP.NET Core, WebSocket) |
| `ClaudePet.Shared/` | das gemeinsame Nachrichtenprotokoll |

```powershell
dotnet run --project ClaudePet
```

Eine zweite Instanz mit eigenen Einstellungen, etwa um die Lobby zu testen:

```powershell
dotnet run --project ClaudePet -- --profile 2
```

Lasttest der Lobby (lokaler Server auf Port 5099, drei Gast-Krabben, misst CPU und Ziehen): `ClaudePet/bench.ps1`. Server-Checks: `ClaudePet.Server/limits-test.ps1`, `rejoin-test.ps1`, `chat-test.ps1`, `invite-test.ps1` und, mit gesetztem `CREATE_KEY`, `create-key-test.ps1`.

Einladungen mit der echten App (Debug-Builds von App und Server): `ClaudePet/link-test.ps1`, `lobby-back-test.ps1`, `invite-friends-test.ps1`; das Link-Format allein: `dotnet run --file tests/InviteTests.cs`. Zubehör (Zeichnungen passen ins Raster und zur Liste im Protokoll): `dotnet run --file tests/AccessoryTests.cs`.

Bewegungserkennung, Fangen-Regeln und Pose: `dotnet run --file tests/PlayTests.cs`.

Update-Checks: `dotnet run --file tests/UpdaterTests.cs`, und einmal alles echt (zwei Releases bauen, Update anbieten, Neustart, zurück in die Lobby): `ClaudePet/update-test.ps1`, mit `-Corrupt` für einen verfälschten Download.

Release-Build (eine einzelne EXE):

```powershell
dotnet publish ClaudePet -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist/win-x64
```

`IncludeAllContentForSelfExtract` ist nötig, weil WPF die `DirectWriteForwarder.dll` nicht direkt aus dem Bundle laden kann.

Die Einstellungen liegen unter `%AppData%\ClaudePet\settings.json`, Fehler landen in `error.log` daneben.

## Lizenz und Code-Signatur
MIT, siehe [LICENSE](LICENSE).

### Code signing policy
Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

Releases are built from this repository by GitHub Actions (`.github/workflows/release.yml`) and signed only after manual approval.

- Committers and reviewers: [fabianhofstetter](https://github.com/fabianhofstetter)
- Approvers: [fabianhofstetter](https://github.com/fabianhofstetter)

**Privacy:** This program does not transfer any information to other networked systems unless the user asks it to, with one exception: When it starts and once a day it asks GitHub for the latest Claude Pet release (GitHub sees your IP address); you can turn this off in the menu under “Nach Updates suchen”. Apart from that, only when you create or join a lobby does it connect to the lobby server you chose or the one named in an invitation you accepted, and it sends your crab's name, colour, position and what you type into the lobby chat. If that server requires a key for creating lobbies, the app stores the key it receives when you join and sends it back only to that server. Whether you are typing is shared only if you turn that on; which keys you press is never sent. The program reads the clipboard only when you click “Link einfügen” in the lobby window, to find an invitation link; the clipboard content is neither stored nor sent anywhere. At startup it reads the download mark (`Zone.Identifier`) that your browser attached to the program's own exe, only to find the invitation link of the page you downloaded it from; it asks before joining. Release builds register the `claudepet:` link type for your Windows user so that invitation links can open the app.
